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

    private Net? _net;
    private double? _baseCenterY;
    private double _baseHeight;
    private int _calibrationFrames;

    public BodyPostureStep(ICollection<string> warnings)
    {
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
        _baseCenterY = null;
        _baseHeight = 0;
        _calibrationFrames = 0;
    }

    private BodyPostureResult? EstimateWithGeometry(FrameContext context)
    {
        FaceAnalysisResult? face = context.PrimaryFace;
        if (face is null) return null;

        Rect box = face.Box;
        double width = context.Frame.Width, height = context.Frame.Height;
        double centerY = (box.Y + box.Height / 2.0) / height;
        double faceRatio = box.Height / height;
        double roll = Math.Abs(face.RollDegrees);

        // Canlı akışın ilk kareleri dik duruş referansı sayılır.
        if (context.IsLive && _calibrationFrames < 20)
        {
            _calibrationFrames++;
            _baseCenterY = _baseCenterY is null ? centerY : (_baseCenterY * (_calibrationFrames - 1) + centerY) / _calibrationFrames;
            _baseHeight = (_baseHeight * (_calibrationFrames - 1) + faceRatio) / _calibrationFrames;
        }

        bool dropped = _baseCenterY is double baseY && centerY - baseY > _baseHeight * 0.35;
        bool leaning = _baseHeight > 0 && faceRatio > _baseHeight * 1.22;

        string label;
        if (roll > 35 || box.Width > box.Height * 1.4)
            label = BodyPostureResult.Lying;
        else if (centerY > 0.72)
            label = faceRatio < 0.2 ? BodyPostureResult.Crouching : BodyPostureResult.Slouching;
        else if (faceRatio < 0.16)
            label = centerY < 0.38 ? BodyPostureResult.Standing
                  : centerY > 0.55 ? BodyPostureResult.Crouching
                  : BodyPostureResult.Sitting;
        else if (dropped || leaning || roll > 15)
            label = BodyPostureResult.Slouching;
        else
            label = BodyPostureResult.Sitting;

        var result = new BodyPostureResult { Label = label };
        AddEstimatedSkeleton(result, box, context.Frame.Width, context.Frame.Height);
        return result;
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

    public void Dispose() => _net?.Dispose();
}
