using OpenCvSharp.Dnn;

namespace YMH219FaceRecognition.Services;

/// <summary>İsteğe bağlı ONNX modellerini yükler; yoksa null döner (geometrik mod).</summary>
public static class OnnxModelLoader
{
    public static Net? TryLoad(string path, ICollection<string> warnings)
    {
        if (!File.Exists(path)) return null;
        try
        {
            Net? net = CvDnn.ReadNetFromOnnx(path);
            if (net is not null && !net.Empty()) return net;

            net?.Dispose();
            warnings.Add($"ONNX modeli boş: {path}. Geometrik mod kullanılacak.");
        }
        catch (Exception ex)
        {
            warnings.Add($"ONNX modeli açılamadı ({path}): {ex.Message}. Geometrik mod kullanılacak.");
        }
        return null;
    }
}
