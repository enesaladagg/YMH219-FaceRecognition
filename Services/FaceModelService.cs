using System.Text.Json;
using OpenCvSharp;
using OpenCvSharp.Face;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

/// <summary>LBPH modelinin eğitimi, saklanması ve tahmini. Thread güvenlidir.</summary>
public sealed class FaceModelService : IDisposable
{
    private readonly object _lock = new();
    private LBPHFaceRecognizer? _recognizer;
    private Dictionary<int, string> _labels = new();

    public bool IsReady
    {
        get { lock (_lock) return _recognizer is not null; }
    }

    /// <summary>Kayıtlı modeli yükler. Dosya yoksa veya bozuksa false ve açıklama döner.</summary>
    public bool TryLoad(out string message)
    {
        if (!File.Exists(AppPaths.LbphModel) || !File.Exists(AppPaths.Labels))
        {
            message = "Eğitilmiş model (.yml) bulunamadı. Kişi adı girip örnek toplayın, ardından 'Modeli Eğit' düğmesine basın.";
            return false;
        }
        try
        {
            var labels = JsonSerializer.Deserialize<Dictionary<int, string>>(File.ReadAllText(AppPaths.Labels))
                         ?? throw new InvalidDataException("labels.json boş.");
            LBPHFaceRecognizer recognizer = LBPHFaceRecognizer.Create();
            try
            {
                recognizer.Read(AppPaths.LbphModel);
            }
            catch
            {
                recognizer.Dispose();
                throw;
            }
            Replace(recognizer, labels);
            message = $"Model yüklendi ({labels.Count} kişi).";
            return true;
        }
        catch (Exception ex)
        {
            message = $"Model dosyası okunamadı, yeniden eğitin. Ayrıntı: {ex.Message}";
            return false;
        }
    }

    public string Train(DatasetService dataset)
    {
        List<string> people = dataset.GetPeople();
        if (people.Count == 0)
            throw new InvalidOperationException("Eğitilecek örnek yok. Önce 'Örnek Topla' ile veri toplayın.");

        var images = new List<Mat>();
        var ids = new List<int>();
        var labels = new Dictionary<int, string>();
        try
        {
            for (int id = 0; id < people.Count; id++)
            {
                labels[id] = people[id];
                foreach (string file in dataset.GetSampleFiles(people[id]))
                {
                    using Mat gray = ImageIo.Read(file, ImreadModes.Grayscale);
                    using var resized = new Mat();
                    Cv2.Resize(gray, resized, new OpenCvSharp.Size(FacePreprocessor.SampleSize, FacePreprocessor.SampleSize));
                    foreach (Mat variant in Augment(resized))
                    {
                        using (variant) images.Add(FacePreprocessor.ApplyClahe(variant));
                        ids.Add(id);
                    }
                }
            }

            LBPHFaceRecognizer recognizer = LBPHFaceRecognizer.Create();
            recognizer.Train(images, ids);
            recognizer.Write(AppPaths.LbphModel);
            File.WriteAllText(AppPaths.Labels,
                JsonSerializer.Serialize(labels, new JsonSerializerOptions { WriteIndented = true }));
            Replace(recognizer, labels);

            string note = people.Count < 2 ? " (Ayırt etme gösterimi için en az 2 kişi önerilir.)" : "";
            return $"Model eğitildi: {people.Count} kişi, {images.Count / VariantCount} örnek (çoğaltmayla {images.Count}).{note}";
        }
        finally
        {
            images.ForEach(m => m.Dispose());
        }
    }

    private const int VariantCount = 4;

    /// <summary>Veri çoğaltma: özgün, aynalı ve ±8 derece döndürülmüş kopyalar.</summary>
    private static IEnumerable<Mat> Augment(Mat face)
    {
        yield return face.Clone();

        var mirrored = new Mat();
        Cv2.Flip(face, mirrored, FlipMode.Y);
        yield return mirrored;

        foreach (double angle in new[] { 8.0, -8.0 })
        {
            using Mat rotation = Cv2.GetRotationMatrix2D(new Point2f(face.Width / 2f, face.Height / 2f), angle, 1);
            var rotated = new Mat();
            Cv2.WarpAffine(face, rotated, rotation, face.Size(), InterpolationFlags.Linear, BorderTypes.Replicate);
            yield return rotated;
        }
    }

    /// <summary>CLAHE uygulanmış 100x100 yüz için en yakın kişiyi ve LBPH mesafesini döndürür.</summary>
    public (string Name, double Distance)? Predict(Mat claheFace)
    {
        lock (_lock)
        {
            if (_recognizer is null) return null;
            _recognizer.Predict(claheFace, out int label, out double distance);
            return _labels.TryGetValue(label, out string? name) ? (name, distance) : null;
        }
    }

    /// <summary>Bellekteki ve diskteki modeli kaldırır.</summary>
    public void Clear()
    {
        Replace(null, new Dictionary<int, string>());
        File.Delete(AppPaths.LbphModel);
        File.Delete(AppPaths.Labels);
    }

    private void Replace(LBPHFaceRecognizer? recognizer, Dictionary<int, string> labels)
    {
        lock (_lock)
        {
            _recognizer?.Dispose();
            _recognizer = recognizer;
            _labels = labels;
        }
    }

    public void Dispose() => Replace(null, new Dictionary<int, string>());
}
