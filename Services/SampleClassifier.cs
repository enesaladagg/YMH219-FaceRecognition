using System.Text.Json;
using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

public sealed record LabeledSample(string Label, float[] Features);

/// <summary>
/// Kullanıcının kendi örnekleriyle eğitilen k-en yakın komşu (k-NN) sınıflandırıcısı.
/// Hem vücut duruşu hem ağız açık / kapalı ayrımı için kullanılır (kodun yeniden kullanımı).
/// Duruş özniteliği = küçültülmüş görüntü + yüz konumu; ağız özniteliği = ağız bölgesi yaması.
/// Yalnızca sayılar saklanır; en az iki farklı duruş kaydedilince devreye girer.
/// </summary>
public sealed class SampleClassifier
{
    private const int GridWidth = 24, GridHeight = 18, Neighbours = 5;

    private readonly object _lock = new();
    private readonly string _path;
    private List<LabeledSample> _samples = new();

    public SampleClassifier(string path) => _path = path;

    public bool IsTrained
    {
        get { lock (_lock) return _samples.Select(s => s.Label).Distinct().Count() >= 2; }
    }

    public int Count(string label)
    {
        lock (_lock) return _samples.Count(s => s.Label == label);
    }

    public static float[] Extract(Mat gray, FaceAnalysisResult? face)
    {
        using var small = new Mat();
        Cv2.Resize(gray, small, new OpenCvSharp.Size(GridWidth, GridHeight), 0, 0, InterpolationFlags.Area);
        Cv2.MeanStdDev(small, out Scalar mean, out Scalar deviation);

        var features = new float[GridWidth * GridHeight + 4];
        // Ortalama / sapma ile ölçekleme ışık değişimlerinin etkisini azaltır.
        double scale = Math.Max(deviation.Val0, 1) * Math.Sqrt(GridWidth * GridHeight);
        for (int y = 0; y < GridHeight; y++)
            for (int x = 0; x < GridWidth; x++)
                features[y * GridWidth + x] = (float)((small.At<byte>(y, x) - mean.Val0) / scale);

        if (face is not null)
        {
            int i = GridWidth * GridHeight;
            features[i] = 0.8f;                                                              // yüz var
            features[i + 1] = (float)((face.Box.Y + face.Box.Height / 2.0) / gray.Height * 3); // dikey konum
            features[i + 2] = (float)((double)face.Box.Height / gray.Height * 3);              // boyut
            features[i + 3] = (float)(face.RollDegrees / 60);                                 // eğim
        }
        return features;
    }

    /// <summary>Alt yüz yaması: parlaklık ve kontrasta göre ölçeklenmiş 24x18 piksel.</summary>
    public static float[] ExtractMouth(Mat gray, Rect face)
    {
        // Esnerken çene aşağı indiği için bölge yüz kutusunun biraz altına taşar.
        var area = new Rect(face.X + face.Width / 5, face.Y + (int)(face.Height * 0.60),
            face.Width * 3 / 5, (int)(face.Height * 0.50)).Intersect(new Rect(0, 0, gray.Width, gray.Height));
        var features = new float[GridWidth * GridHeight];
        if (area.Width < 8 || area.Height < 8) return features;

        using var region = new Mat(gray, area);
        using var small = new Mat();
        Cv2.Resize(region, small, new OpenCvSharp.Size(GridWidth, GridHeight), 0, 0, InterpolationFlags.Area);
        Cv2.MeanStdDev(small, out Scalar mean, out Scalar deviation);
        double scale = Math.Max(deviation.Val0, 1) * Math.Sqrt(GridWidth * GridHeight);
        for (int y = 0; y < GridHeight; y++)
            for (int x = 0; x < GridWidth; x++)
                features[y * GridWidth + x] = (float)((small.At<byte>(y, x) - mean.Val0) / scale);
        return features;
    }

    public void Add(string label, float[] features)
    {
        lock (_lock) _samples.Add(new LabeledSample(label, features));
    }

    /// <summary>En yakın k örneğin mesafe ağırlıklı oylaması.</summary>
    public string? Classify(float[] features)
    {
        lock (_lock)
        {
            if (!IsTrained) return null;
            return _samples
                .Where(s => s.Features.Length == features.Length)
                .Select(s => (s.Label, Distance: Distance(s.Features, features)))
                .OrderBy(p => p.Distance)
                .Take(Neighbours)
                .GroupBy(p => p.Label)
                .OrderByDescending(g => g.Sum(p => 1 / (p.Distance + 0.05)))
                .FirstOrDefault()?.Key;
        }
    }

    /// <summary>Bir duruşun eski örneklerini kaldırır (yeniden kaydetmeden önce).</summary>
    public void Remove(string label)
    {
        lock (_lock) _samples.RemoveAll(s => s.Label == label);
    }

    public void Save()
    {
        lock (_lock) File.WriteAllText(_path, JsonSerializer.Serialize(_samples));
    }

    public void Load(ICollection<string> warnings)
    {
        if (!File.Exists(_path)) return;
        try
        {
            var loaded = JsonSerializer.Deserialize<List<LabeledSample>>(File.ReadAllText(_path));
            lock (_lock) _samples = loaded ?? new List<LabeledSample>();
        }
        catch (Exception ex)
        {
            warnings.Add($"Eğitim örnekleri okunamadı ({_path}), yeniden kaydedin: {ex.Message}");
        }
    }

    public void Clear()
    {
        lock (_lock) _samples.Clear();
        File.Delete(_path);
    }

    private static double Distance(float[] a, float[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++) sum += (a[i] - b[i]) * (a[i] - b[i]);
        return Math.Sqrt(sum);
    }
}
