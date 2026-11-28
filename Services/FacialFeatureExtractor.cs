using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

/// <summary>
/// Göz merkezleri ile göz / ağız açıklık oranlarını çıkarır. Canlılık, duygu,
/// yorgunluk, baş açısı ve mesafe modülleri bu ortak ölçümleri kullanır.
/// </summary>
public sealed class FacialFeatureExtractor : IDisposable
{
    private sealed class EyeBaseline
    {
        public double OpenValue;
    }

    private readonly CascadeClassifier? _eyeCascade;
    private readonly TrackStateStore<EyeBaseline> _baselines = new();

    public FacialFeatureExtractor(ICollection<string> warnings)
    {
        _eyeCascade = CascadeLoader.TryLoad(AppPaths.EyeCascade, warnings);
    }

    public void Extract(Mat gray, FaceAnalysisResult face, DateTime now)
    {
        ExtractEyes(gray, face, now);
        face.MouthOpenness = MeasureMouth(gray, face.Box);
    }

    public void Reset() => _baselines.Clear();

    private void ExtractEyes(Mat gray, FaceAnalysisResult face, DateTime now)
    {
        if (_eyeCascade is null) return;

        // Göz araması yüzün üst %55'lik bölgesinde yapılır.
        Rect box = face.Box;
        using var upper = new Mat(gray, new Rect(box.X, box.Y, box.Width, (int)(box.Height * 0.55)));
        int minSize = Math.Max(8, box.Width / 9);
        Rect[] eyes = _eyeCascade.DetectMultiScale(upper, 1.1, 5, HaarDetectionTypes.ScaleImage,
            new OpenCvSharp.Size(minSize, minSize), new OpenCvSharp.Size(box.Width / 2, box.Width / 2));

        // Her yarıdaki en büyük aday göz kabul edilir.
        Rect[] left = eyes.Where(e => e.X + e.Width / 2 < box.Width / 2).OrderByDescending(e => e.Width).ToArray();
        Rect[] right = eyes.Where(e => e.X + e.Width / 2 >= box.Width / 2).OrderByDescending(e => e.Width).ToArray();

        var openness = new List<double>();
        if (left.Length > 0)
        {
            face.LeftEye = Center(left[0], box);
            openness.Add(MeasureEye(upper, left[0]));
        }
        if (right.Length > 0)
        {
            face.RightEye = Center(right[0], box);
            openness.Add(MeasureEye(upper, right[0]));
        }

        if (openness.Count == 0)
        {
            face.EyeOpenness = 0;
            face.EyesClosed = true;
            return;
        }

        // Kişiye göre uyarlanan eşik: açık göz değeri yavaşça öğrenilir.
        EyeBaseline baseline = _baselines.Get(face.TrackId, now);
        face.EyeOpenness = openness.Average();
        baseline.OpenValue = face.EyeOpenness > baseline.OpenValue
            ? face.EyeOpenness
            : baseline.OpenValue * 0.995 + face.EyeOpenness * 0.005;
        face.EyesClosed = face.EyeOpenness < baseline.OpenValue * 0.55;
    }

    private static Point2f Center(Rect eye, Rect face) =>
        new(face.X + eye.X + eye.Width / 2f, face.Y + eye.Y + eye.Height / 2f);

    /// <summary>Göz bölgesindeki koyu lekenin (iris) yükseklik / genişlik oranı.</summary>
    private static double MeasureEye(Mat upperFace, Rect eye)
    {
        // Kaş etkisini azaltmak için kutunun orta şeridi alınır.
        var core = new Rect(eye.X + eye.Width / 6, eye.Y + eye.Height * 3 / 10,
            eye.Width * 2 / 3, eye.Height / 2);
        return DarkBlobRatio(upperFace, core, 0.35);
    }

    /// <summary>
    /// Ağız açıklık oranı (boşluğun yüksekliği / genişliği). Yalnızca ten rengine göre belirgin
    /// koyu, ortada, yeterince büyük ve derli toplu bir leke "açık ağız" sayılır; kapalı dudak
    /// çizgisi, çene gölgesi veya hafif gölgeler 0 döndürür.
    /// </summary>
    public static double MeasureMouth(Mat gray, Rect face)
    {
        var bounds = new Rect(0, 0, gray.Width, gray.Height);
        Rect mouth = new Rect(face.X + (int)(face.Width * 0.25), face.Y + (int)(face.Height * 0.63),
            face.Width / 2, (int)(face.Height * 0.33)).Intersect(bounds);
        Rect skin = new Rect(face.X + face.Width / 4, face.Y + (int)(face.Height * 0.45),
            face.Width / 2, (int)(face.Height * 0.17)).Intersect(bounds);
        if (mouth.Width < 8 || mouth.Height < 8 || skin.Width < 4 || skin.Height < 4) return 0;

        using var skinRegion = new Mat(gray, skin);
        double skinLevel = Cv2.Mean(skinRegion).Val0;

        using var roi = new Mat(gray, mouth);
        using var blurred = new Mat();
        Cv2.GaussianBlur(roi, blurred, new OpenCvSharp.Size(5, 5), 0);
        using var mask = new Mat();
        Cv2.Threshold(blurred, mask, skinLevel * 0.55, 255, ThresholdTypes.BinaryInv);
        Cv2.FindContours(mask, out OpenCvSharp.Point[][] contours, out _,
            RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        if (contours.Length == 0) return 0;

        OpenCvSharp.Point[] largest = contours.OrderByDescending(c => Cv2.ContourArea(c)).First();
        Rect blob = Cv2.BoundingRect(largest);

        double centerX = (blob.X + blob.Width / 2.0) / mouth.Width;
        bool plausible =
            blob.Width >= mouth.Width * 0.25 &&
            blob.Height >= face.Height * 0.07 &&
            centerX is > 0.3 and < 0.7 &&
            blob.Bottom < mouth.Height - 1 &&                       // alt kenara değen: çene gölgesi / sakal
            Cv2.ContourArea(largest) >= blob.Width * blob.Height * 0.55; // dağınık leke değil
        return plausible ? (double)blob.Height / blob.Width : 0;
    }

    private static double DarkBlobRatio(Mat image, Rect region, double level)
    {
        Rect safe = region.Intersect(new Rect(0, 0, image.Width, image.Height));
        if (safe.Width < 4 || safe.Height < 4) return 0;

        using var roi = new Mat(image, safe);
        using var blurred = new Mat();
        Cv2.GaussianBlur(roi, blurred, new OpenCvSharp.Size(3, 3), 0);
        Cv2.MinMaxLoc(blurred, out double min, out _);
        double mean = Cv2.Mean(blurred).Val0;

        using var mask = new Mat();
        Cv2.Threshold(blurred, mask, min + (mean - min) * level, 255, ThresholdTypes.BinaryInv);
        Cv2.FindContours(mask, out OpenCvSharp.Point[][] contours, out _,
            RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        if (contours.Length == 0) return 0;

        Rect blob = Cv2.BoundingRect(contours.OrderByDescending(c => Cv2.ContourArea(c)).First());
        return blob.Width == 0 ? 0 : (double)blob.Height / blob.Width;
    }

    public void Dispose() => _eyeCascade?.Dispose();
}
