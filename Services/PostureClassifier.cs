using System.Text.Json;
using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

public sealed record PostureSample(string Label, float[] Features);

/// <summary>
/// Kullanıcının kendi örnekleriyle eğitilen k-en yakın komşu (k-NN) duruş sınıflandırıcısı.
/// Öznitelik = küçültülmüş gri görüntü (siluet) + yüzün konumu, boyutu ve eğimi.
/// Yalnızca sayılar saklanır; en az iki farklı duruş kaydedilince devreye girer.
/// </summary>
public sealed class PostureClassifier
{
    private const int GridWidth = 24, GridHeight = 18, Neighbours = 5;

    private readonly object _lock = new();
    private List<PostureSample> _samples = new();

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

    public void Add(string label, float[] features)
    {
        lock (_lock) _samples.Add(new PostureSample(label, features));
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
        lock (_lock) File.WriteAllText(AppPaths.PostureSamples, JsonSerializer.Serialize(_samples));
    }

    public void Load(ICollection<string> warnings)
    {
        if (!File.Exists(AppPaths.PostureSamples)) return;
        try
        {
            var loaded = JsonSerializer.Deserialize<List<PostureSample>>(File.ReadAllText(AppPaths.PostureSamples));
            lock (_lock) _samples = loaded ?? new List<PostureSample>();
        }
        catch (Exception ex)
        {
            warnings.Add($"Duruş örnekleri okunamadı, yeniden kaydedin: {ex.Message}");
        }
    }

    public void Clear()
    {
        lock (_lock) _samples.Clear();
        File.Delete(AppPaths.PostureSamples);
    }

    private static double Distance(float[] a, float[] b)
    {
        double sum = 0;
        for (int i = 0; i < a.Length; i++) sum += (a[i] - b[i]) * (a[i] - b[i]);
        return Math.Sqrt(sum);
    }
}
