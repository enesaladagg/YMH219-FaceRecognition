using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 1: Bulanık veya kötü aydınlatılmış örneklerin eğitime girmesini engeller.</summary>
public sealed class QualityGateStep : FaceProcessorStepBase
{
    public const double MinSharpness = 60;
    public const double MinBrightness = 50;
    public const double MaxBrightness = 215;

    public override string StepName => "Veri Kalitesi Denetçisi";

    public override void Process(FrameContext context)
    {
        foreach (FaceAnalysisResult face in context.Faces)
        {
            using Mat crop = FacePreprocessor.Crop(context.Gray, face.Box);
            face.Quality = Evaluate(crop);
        }
    }

    /// <summary>Netlik = Laplacian yanıtının varyansı; parlaklık = piksel ortalaması.</summary>
    public static QualityReport Evaluate(Mat grayFace)
    {
        using var laplacian = new Mat();
        Cv2.Laplacian(grayFace, laplacian, MatType.CV_64F);
        Cv2.MeanStdDev(laplacian, out _, out Scalar stdDev);
        double sharpness = stdDev.Val0 * stdDev.Val0;
        double brightness = Cv2.Mean(grayFace).Val0;

        string reason =
            brightness < MinBrightness ? $"Görüntü çok karanlık (parlaklık {brightness:F0})" :
            brightness > MaxBrightness ? $"Görüntü aşırı parlak (parlaklık {brightness:F0})" :
            sharpness < MinSharpness ? $"Görüntü bulanık (netlik {sharpness:F0} < {MinSharpness:F0})" :
            "Uygun";
        return new QualityReport(reason == "Uygun", sharpness, brightness, reason);
    }
}
