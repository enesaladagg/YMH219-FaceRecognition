namespace YMH219FaceRecognition.Core;

/// <summary>
/// Tüm dosya yolları. OpenCV'nin yerel (C++) okuyucuları Türkçe karakter içeren
/// mutlak yollarda başarısız olabildiğinden, çalışma klasörü uygulama klasörüne
/// sabitlenir ve OpenCV'ye yalnızca ASCII göreli yol verilir.
/// </summary>
public static class AppPaths
{
    public const string FaceCascade = "Cascades/haarcascade_frontalface_default.xml";
    public const string EyeCascade = "Cascades/haarcascade_eye.xml";
    public const string SmileCascade = "Cascades/haarcascade_smile.xml";
    public const string ProfileCascade = "Cascades/haarcascade_profileface.xml";
    public const string UpperBodyCascade = "Cascades/haarcascade_upperbody.xml";

    public const string LbphModel = "Models/trained_lbph_model.yml";
    public const string Labels = "Models/labels.json";
    public const string PostureSamples = "Models/posture_samples.json";
    public const string MouthSamples = "Models/mouth_samples.json";
    public const string EmotionOnnx = "Models/emotion-ferplus-8.onnx";
    public const string PoseOnnx = "Models/movenet_singlepose_lightning.onnx";

    public const string Dataset = "Dataset";
    public const string Captured = "CapturedFaces";
    public const string Reports = "Reports";

    public static void Initialize()
    {
        Environment.CurrentDirectory = AppContext.BaseDirectory;
        Directory.CreateDirectory("Models");
    }
}
