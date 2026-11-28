using OpenCvSharp;
using OpenCvSharp.Dnn;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;
using Point = OpenCvSharp.Point;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 6: Vücut duruşu. MoveNet ONNX varsa 17 eklem, yoksa baş-omuz geometrisi.</summary>
public sealed class BodyPostureStep : FaceProcessorStepBase, IResettableStep, IDisposable
{
    private const int InputSize = 192;

    // MoveNet eklem sırası: 0 burun, 5-6 omuz, 11-12 kalça, 13-14 diz, 15-16 ayak bileği.
    private static readonly (int A, int B)[] Skeleton =
    {
        (0, 1), (0, 2), (1, 3), (2, 4), (5, 6), (5, 7), (7, 9), (6, 8), (8, 10),
        (5, 11), (6, 12), (11, 12), (11, 13), (13, 15), (12, 14), (14, 16)
    };

    private const int CalibrationLength = 30;

    // Dik oturuş referansından sapma eşikleri (yüz boyu / yüz genişliği cinsinden).
    private const double DropLimit = 0.25;   // başın alçalması
    private const double CloserLimit = 1.12; // kameraya yaklaşma (yüz büyümesi)
    private const double SideLimit = 0.7;    // yana kayma
    private const double RollLimit = 12;     // baş yatıklığı (derece)

    private double _baseCenterX;
    private string _detail = "";

    private readonly PostureClassifier _classifier;
    private readonly Queue<string> _history = new();
    private Net? _net;
    private readonly CascadeClassifier? _upperBody;
    private double _baseCenterY;
    private double _lastCenterY = 0.5;
    private double _lastShift;
    private DateTime _lastSeen;
    private double _baseHeight;
    private int _calibrationFrames;

    public BodyPostureStep(PostureClassifier classifier, ICollection<string> warnings)
    {
        _classifier = classifier;
        _upperBody = CascadeLoader.TryLoad(AppPaths.UpperBodyCascade, warnings);
        _net = OnnxModelLoader.TryLoad(AppPaths.PoseOnnx, warnings);
    }

    public override string StepName => "Vücut Duruşu";

    public string Mode => _net is null ? "Geometrik" : "MoveNet (ONNX)";

    public override void Process(FrameContext context)
    {
        if (_net is not null)
        {
            try
            {
                context.Posture = EstimateWithNetwork(context.Frame);
                return;
            }
            catch (Exception ex)
            {
                context.Messages.Add($"MoveNet modeli çalıştırılamadı, geometrik moda geçildi: {ex.Message}");
                _net.Dispose();
                _net = null;
            }
        }
        context.Posture = EstimateWithGeometry(context);
    }

    /// <summary>Kullanıcının şu anki oturuşunu "dik" referansı olarak yeniden öğrenir.</summary>
    public void Reset()
    {
        _baseCenterY = 0;
        _baseCenterX = 0;
        _lastSeen = default;
        _history.Clear();
        _baseHeight = 0;
        _calibrationFrames = 0;
    }

    private BodyPostureResult? EstimateWithGeometry(FrameContext context)
    {
        FaceAnalysisResult? face = context.PrimaryFace;
        if (face is not null) Calibrate(context, face);

        // 1) Kullanıcı kendi örnekleriyle eğittiyse karar sınıflandırıcınındır.
        string? label = null;
        string source = "Eğitilmiş";
        if (context.IsLive && _classifier.IsTrained)
            label = _classifier.Classify(PostureClassifier.Extract(context.Gray, face));

        // 2) Aksi hâlde dik oturuş referansına göre kurallar.
        if (label is null)
        {
            source = "Geometrik";
            label = face is null ? ClassifyByUpperBody(context) ?? ClassifyLostFace(context) : ClassifyByRules(context, face);
        }
        if (label is null) return null;
        if (context.IsLive) label = Smooth(label);

        var result = new BodyPostureResult { Label = label, Source = source, Detail = source == "Geometrik" && face is not null ? _detail : "" };
        if (face is not null) AddEstimatedSkeleton(result, face.Box, context.Frame.Width, context.Frame.Height);
        return result;
    }

    /// <summary>Canlı akışın ilk kareleri dik oturuş referansı sayılır.</summary>
    private void Calibrate(FrameContext context, FaceAnalysisResult face)
    {
        if (!context.IsLive || _calibrationFrames >= CalibrationLength) return;

        double centerY = (face.Box.Y + face.Box.Height / 2.0) / context.Frame.Height;
        double faceRatio = (double)face.Box.Height / context.Frame.Height;
        _calibrationFrames++;
        double centerX = (face.Box.X + face.Box.Width / 2.0) / context.Frame.Width;
        _baseCenterX += (centerX - _baseCenterX) / _calibrationFrames;
        _baseCenterY += (centerY - _baseCenterY) / _calibrationFrames;
        context.Banner ??= "Duruş referansı alınıyor: dik oturun";
        _baseHeight += (faceRatio - _baseHeight) / _calibrationFrames;
    }

    private string ClassifyByRules(FrameContext context, FaceAnalysisResult face)
    {
        Rect box = face.Box;
        double centerY = (box.Y + box.Height / 2.0) / context.Frame.Height;
        double faceRatio = (double)box.Height / context.Frame.Height;
        double roll = Math.Abs(face.RollDegrees);

        // Referansa göre kaç "yüz boyu" aşağı (+) veya yukarı (-) gidildiği.
        bool calibrated = context.IsLive && _calibrationFrames >= CalibrationLength;
        double shift = calibrated ? (centerY - _baseCenterY) / _baseHeight : 0;
        _lastCenterY = centerY;
        _lastShift = shift;
        _lastSeen = context.Timestamp;

        // Yana kayma, yüz genişliği cinsinden.
        double side = calibrated
            ? Math.Abs((box.X + box.Width / 2.0) / context.Frame.Width - _baseCenterX) * context.Frame.Width / box.Width
            : 0;
        _detail = calibrated
            ? $"alçalma {shift:+0.0;-0.0;0.0} · yaklaşma x{faceRatio / _baseHeight:F2} · yatıklık {roll:F0}°"
            : "";

        if (roll > 35) return BodyPostureResult.Lying;
        if (calibrated)
        {
            if (shift < -0.55) return BodyPostureResult.Standing;
            if (shift > 1.4) return BodyPostureResult.Crouching;
            if (shift > DropLimit || faceRatio > _baseHeight * CloserLimit || side > SideLimit || roll > RollLimit)
                return BodyPostureResult.Slouching;
            return BodyPostureResult.Sitting;
        }

        // Referans yoksa (fotoğraf veya ilk saniyeler) görüntüdeki konuma bakılır.
        if (centerY > 0.72) return BodyPostureResult.Crouching;
        if (faceRatio < 0.16 && centerY < 0.38) return BodyPostureResult.Standing;
        return roll > 15 ? BodyPostureResult.Slouching : BodyPostureResult.Sitting;
    }

    /// <summary>Yüz görünmezken üst vücut cascade'i ile baş yüksekliği tahmin edilir.</summary>
    private string? ClassifyByUpperBody(FrameContext context)
    {
        if (_upperBody is null || !context.IsLive || _calibrationFrames < CalibrationLength) return null;

        using var small = new Mat();
        Cv2.Resize(context.Gray, small, new OpenCvSharp.Size(), 0.5, 0.5);
        Rect[] bodies = _upperBody.DetectMultiScale(small, 1.1, 4, HaarDetectionTypes.ScaleImage,
            new OpenCvSharp.Size(60, 60));
        if (bodies.Length == 0) return null;

        Rect body = bodies.MaxBy(b => b.Width * b.Height);
        // Üst vücut kutusunda baş, kutunun üst üçte birindedir.
        double headY = (body.Y + body.Height * 0.3) / small.Height;
        double shift = (headY - _baseCenterY) / _baseHeight;
        return shift < -0.7 ? BodyPostureResult.Standing
             : shift > 1.4 ? BodyPostureResult.Crouching
             : shift > 0.5 ? BodyPostureResult.Slouching
             : BodyPostureResult.Sitting;
    }

    /// <summary>Yüz kadrajdan çıktıysa en son nereye gittiğine bakılır.</summary>
    private string? ClassifyLostFace(FrameContext context)
    {
        if (!context.IsLive || context.Timestamp - _lastSeen > TimeSpan.FromSeconds(8)) return null;
        if (_lastShift < -0.25 || _lastCenterY < 0.25) return BodyPostureResult.Standing;
        if (_lastShift > 0.25 || _lastCenterY > 0.65) return BodyPostureResult.Slouching;
        return null;
    }

    /// <summary>Son karelerin çoğunluğu alınarak etiket titremesi önlenir.</summary>
    private string Smooth(string label)
    {
        _history.Enqueue(label);
        while (_history.Count > 8) _history.Dequeue();
        return _history.GroupBy(l => l).OrderByDescending(g => g.Count()).First().Key;
    }

    /// <summary>Yüz kutusundan insan vücut oranlarıyla yaklaşık üst vücut iskeleti üretir.</summary>
    private static void AddEstimatedSkeleton(BodyPostureResult result, Rect box, int width, int height)
    {
        Point Clamp(double x, double y) => new((int)Math.Clamp(x, 0, width - 1), (int)Math.Clamp(y, 0, height - 1));

        double cx = box.X + box.Width / 2.0;
        Point head = Clamp(cx, box.Y + box.Height / 2.0);
        Point neck = Clamp(cx, box.Bottom + box.Height * 0.2);
        Point leftShoulder = Clamp(cx - box.Width * 1.1, box.Bottom + box.Height * 0.45);
        Point rightShoulder = Clamp(cx + box.Width * 1.1, box.Bottom + box.Height * 0.45);
        Point hip = Clamp(cx, box.Bottom + box.Height * 2.2);

        result.Joints.AddRange(new[] { head, neck, leftShoulder, rightShoulder, hip });
        result.Bones.AddRange(new[] { (head, neck), (neck, leftShoulder), (neck, rightShoulder), (neck, hip) });
    }

    private BodyPostureResult EstimateWithNetwork(Mat frame)
    {
        // MoveNet girişi NHWC [1,192,192,3] RGB biçimindedir.
        using var rgb = new Mat();
        Cv2.CvtColor(frame, rgb, ColorConversionCodes.BGR2RGB);
        using var small = new Mat();
        Cv2.Resize(rgb, small, new OpenCvSharp.Size(InputSize, InputSize));
        using var floats = new Mat();
        small.ConvertTo(floats, MatType.CV_32FC3);
        using Mat input = floats.Reshape(1, new[] { 1, InputSize, InputSize, 3 });

        _net!.SetInput(input);
        using Mat output = _net.Forward();
        using Mat table = output.Reshape(1, 17); // her satır: y, x, güven

        var points = new Point?[17];
        for (int i = 0; i < 17; i++)
        {
            if (table.At<float>(i, 2) < 0.25f) continue;
            points[i] = new Point((int)(table.At<float>(i, 1) * frame.Width), (int)(table.At<float>(i, 0) * frame.Height));
        }

        var result = new BodyPostureResult { Source = "MoveNet (ONNX)", Label = Classify(points) };
        result.Joints.AddRange(points.Where(p => p.HasValue).Select(p => p!.Value));
        foreach ((int a, int b) in Skeleton)
        {
            if (points[a] is Point from && points[b] is Point to) result.Bones.Add((from, to));
        }
        return result;
    }

    private static string Classify(Point?[] p)
    {
        static Point? Mid(Point? a, Point? b) =>
            a is Point x && b is Point y ? new Point((x.X + y.X) / 2, (x.Y + y.Y) / 2) : a ?? b;

        Point? shoulder = Mid(p[5], p[6]), hip = Mid(p[11], p[12]), knee = Mid(p[13], p[14]);
        if (shoulder is not Point s) return BodyPostureResult.Unknown;
        if (hip is not Point h)
        {
            // Yalnız üst vücut görünüyor: burun omuzlara yaklaştıysa kambur.
            if (p[0] is Point nose && p[5] is Point l && p[6] is Point r)
                return s.Y - nose.Y < Math.Abs(l.X - r.X) * 0.35 ? BodyPostureResult.Slouching : BodyPostureResult.Sitting;
            return BodyPostureResult.Sitting;
        }

        double torsoAngle = Math.Atan2(Math.Abs(s.X - h.X), h.Y - s.Y) * 180 / Math.PI;
        if (torsoAngle > 60) return BodyPostureResult.Lying;
        if (torsoAngle > 22) return BodyPostureResult.Slouching;
        if (knee is not Point k) return BodyPostureResult.Sitting;

        double thigh = k.Y - h.Y, torso = h.Y - s.Y;
        if (thigh > torso * 0.6) return BodyPostureResult.Standing;

        Point? ankle = Mid(p[15], p[16]);
        return ankle is Point a && a.Y - h.Y < torso * 0.5 ? BodyPostureResult.Crouching : BodyPostureResult.Sitting;
    }

    public void Dispose()
    {
        _net?.Dispose();
        _upperBody?.Dispose();
    }
}
