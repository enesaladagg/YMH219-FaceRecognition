using OpenCvSharp;

namespace YMH219FaceRecognition.Services;

/// <summary>Cascade dosyasını güvenli yükler; sorun varsa uyarı listesine yazar.</summary>
public static class CascadeLoader
{
    public static CascadeClassifier? TryLoad(string path, ICollection<string> warnings)
    {
        if (!File.Exists(path))
        {
            warnings.Add($"Cascade dosyası bulunamadı: {path}");
            return null;
        }
        try
        {
            var cascade = new CascadeClassifier(path);
            if (!cascade.Empty()) return cascade;

            cascade.Dispose();
            warnings.Add($"Cascade dosyası bozuk veya okunamıyor: {path}");
        }
        catch (Exception ex)
        {
            warnings.Add($"Cascade yüklenemedi ({path}): {ex.Message}");
        }
        return null;
    }
}
