using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Haar Cascade ile çoklu yüz algılar, takip numarası verir ve öznitelik çıkarır.</summary>
public sealed class FaceDetectionStep : FaceProcessorStepBase, IResettableStep, IDisposable
{
    private readonly CascadeClassifier? _cascade;
    private readonly CascadeClassifier? _profileCascade;
    private readonly Dictionary<Rect, int> _profileSides = new();
    private double _tiltAngle;
    private double _lastTiltAngle = 25;
    private DateTime _nextTiltSearch;
    private static readonly double[] TiltAngles = { 25, -25, 50, -50, 90, -90 };
    private readonly FaceTracker _tracker = new();
    private readonly FacialFeatureExtractor _features;
    private readonly Dictionary<int, (Rect Box, DateTime Seen)> _recent = new();
    private static readonly TimeSpan HoldTime = TimeSpan.FromSeconds(0.6);

    public FaceDetectionStep(ICollection<string> warnings)
    {
        _cascade = CascadeLoader.TryLoad(AppPaths.FaceCascade, warnings);
        _profileCascade = CascadeLoader.TryLoad(AppPaths.ProfileCascade, warnings);
        _features = new FacialFeatureExtractor(warnings);
    }

    public override string StepName => "Çoklu Yüz Algılama";

    public override void Process(FrameContext context)
    {
        if (_cascade is null)
        {
            context.Messages.Add("Yüz cascade dosyası eksik; yüz algılama yapılamıyor.");
            return;
        }

        using var equalized = new Mat();
        Cv2.EqualizeHist(context.Gray, equalized);

        // Canlı akışta küçük yüzleri atlamak hız kazandırır; fotoğrafta daha hassas aranır.
        int minSize = context.IsLive ? 70 : 40;
        Rect[] boxes = _cascade.DetectMultiScale(equalized, 1.1, 5, HaarDetectionTypes.ScaleImage,
            new OpenCvSharp.Size(minSize, minSize));
        _tiltAngle = 0;

        // Eğik baş: düz taramada bulunamadıysa görüntü döndürülerek tekrar aranır.
        if (boxes.Length == 0 && context.IsLive && context.Timestamp >= _nextTiltSearch)
        {
            boxes = DetectTilted(equalized, minSize);
            // Bulunamadıysa pahalı döndürmeli arama saniyede en fazla üç kez denenir.
            _nextTiltSearch = boxes.Length > 0 ? context.Timestamp : context.Timestamp + TimeSpan.FromMilliseconds(330);
        }

        boxes = AddProfiles(equalized, RemoveNested(boxes), minSize, context.IsLive);
        int[] ids = _tracker.Assign(boxes, context.Timestamp);

        for (int i = 0; i < boxes.Length; i++)
        {
            if (context.IsLive && !_profileSides.ContainsKey(boxes[i]) && _recent.TryGetValue(ids[i], out var previous))
                boxes[i] = Blend(previous.Box, boxes[i]);
            _recent[ids[i]] = (boxes[i], context.Timestamp);
            AddFace(context, ids[i], boxes[i], coasting: false);
        }
        if (context.IsLive) AddCoastingFaces(context, ids);
    }

    private void AddFace(FrameContext context, int trackId, Rect box, bool coasting)
    {
        var face = new FaceAnalysisResult { TrackId = trackId, Box = box, IsCoasting = coasting };
        face.ProfileSide = _profileSides.GetValueOrDefault(box);
        if (!coasting) face.RollDegrees = _tiltAngle; // gözler bulunursa HeadPose günceller
        // Profilde göz / ağız ölçümü güvenilir değildir.
        if (face.ProfileSide == 0) _features.Extract(context.Gray, face, context.Timestamp);
        context.Faces.Add(face);
    }

    /// <summary>Bir iki karelik kaçırmalarda yüz kaybolup yeni biri gibi geri gelmesin.</summary>
    private void AddCoastingFaces(FrameContext context, int[] detected)
    {
        foreach (var (id, (box, seen)) in _recent.ToList())
        {
            if (context.Timestamp - seen > HoldTime)
                _recent.Remove(id);
            else if (!detected.Contains(id) && !context.Faces.Any(f => f.Box.Contains(Center(box))))
                AddFace(context, id, box, coasting: true);
        }
    }

    /// <summary>Merkezi daha büyük bir yüzün içinde kalan kutular (ör. ağız) sahte algılamadır.</summary>
    public static Rect[] RemoveNested(Rect[] boxes)
    {
        var kept = new List<Rect>();
        foreach (Rect box in boxes.OrderByDescending(b => b.Width * b.Height))
        {
            if (!kept.Any(k => k.Contains(Center(box)))) kept.Add(box);
        }
        return kept.OrderBy(b => b.X).ToArray();
    }

    /// <summary>
    /// Yana dönen yüzler. Cascade yalnızca bir yöne bakan profili tanıdığından
    /// diğer yön için görüntü aynalanıp tekrar taranır.
    /// </summary>
    private Rect[] AddProfiles(Mat gray, Rect[] frontal, int minSize, bool isLive)
    {
        _profileSides.Keys.Where(k => !_recent.Values.Any(v => v.Box == k)).ToList().ForEach(k => _profileSides.Remove(k));

        // Canlı akışta hız için yalnızca bir yüz kaybolduğunda (veya hiç yokken) aranır.
        if (_profileCascade is null || (isLive && frontal.Length > 0 && frontal.Length >= _recent.Count))
            return frontal;

        var result = frontal.ToList();
        using var mirrored = new Mat();
        Cv2.Flip(gray, mirrored, FlipMode.Y);

        foreach ((Mat image, int side) in new[] { (gray, -1), (mirrored, 1) })
        {
            foreach (Rect found in _profileCascade.DetectMultiScale(image, 1.1, 5, HaarDetectionTypes.ScaleImage,
                         new OpenCvSharp.Size(minSize, minSize)))
            {
                Rect box = side < 0 ? found : new Rect(gray.Width - found.Right, found.Y, found.Width, found.Height);
                if (result.Any(r => r.Contains(Center(box)) || box.Contains(Center(r)))) continue;
                result.Add(box);
                _profileSides[box] = side;
            }
        }
        return result.OrderBy(b => b.X).ToArray();
    }

    private Rect[] DetectTilted(Mat gray, int minSize)
    {
        var center = new Point2f(gray.Width / 2f, gray.Height / 2f);
        // Son başarılı açı önce denenir (yatan veya başını eğen kişi takipte kalır).
        foreach (double angle in TiltAngles.OrderByDescending(a => a == _lastTiltAngle))
        {
            using Mat rotation = Cv2.GetRotationMatrix2D(center, angle, 1);
            using var rotated = new Mat();
            Cv2.WarpAffine(gray, rotated, rotation, gray.Size());
            Rect[] found = _cascade!.DetectMultiScale(rotated, 1.1, 5, HaarDetectionTypes.ScaleImage,
                new OpenCvSharp.Size(minSize, minSize));
            if (found.Length == 0) continue;
            _tiltAngle = angle;
            _lastTiltAngle = angle;

            // Bulunan kutunun merkezi özgün görüntü koordinatına geri döndürülür.
            using var inverse = new Mat();
            Cv2.InvertAffineTransform(rotation, inverse);
            var frame = new Rect(0, 0, gray.Width, gray.Height);
            return found.Select(r =>
            {
                double cx = r.X + r.Width / 2.0, cy = r.Y + r.Height / 2.0;
                double x = inverse.At<double>(0, 0) * cx + inverse.At<double>(0, 1) * cy + inverse.At<double>(0, 2);
                double y = inverse.At<double>(1, 0) * cx + inverse.At<double>(1, 1) * cy + inverse.At<double>(1, 2);
                return new Rect((int)(x - r.Width / 2.0), (int)(y - r.Height / 2.0), r.Width, r.Height).Intersect(frame);
            }).Where(r => r.Width >= minSize / 2 && r.Height >= minSize / 2).ToArray();
        }
        return Array.Empty<Rect>();
    }

    /// <summary>Kutu her karede birkaç piksel oynamasın diye önceki konumla harmanlanır.</summary>
    private static Rect Blend(Rect old, Rect now)
    {
        static int Mix(int a, int b) => (int)Math.Round(a * 0.4 + b * 0.6);
        return new Rect(Mix(old.X, now.X), Mix(old.Y, now.Y), Mix(old.Width, now.Width), Mix(old.Height, now.Height));
    }

    private static OpenCvSharp.Point Center(Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    public void Reset()
    {
        _tracker.Clear();
        _features.Reset();
        _recent.Clear();
        _profileSides.Clear();
        _nextTiltSearch = default;
    }

    public void Dispose()
    {
        _cascade?.Dispose();
        _profileCascade?.Dispose();
        _features.Dispose();
    }
}
