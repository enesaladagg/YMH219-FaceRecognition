using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 10 (Gizlilik Kalkanı): Tanınmayan yüzleri Gaussian Blur ile gizler.</summary>
public sealed class PrivacyBlurStep : FaceProcessorStepBase
{
    public PrivacyBlurStep() => IsEnabled = false;

    public override string StepName => "Gizlilik Kalkanı";

    public override void Process(FrameContext context)
    {
        foreach (FaceAnalysisResult face in context.Faces.Where(f => !f.IsKnown))
        {
            Rect safe = face.Box.Intersect(new Rect(0, 0, context.Display.Width, context.Display.Height));
            using var region = new Mat(context.Display, safe);
            // Çekirdek boyutu yüzle orantılı ve tek sayı olmalıdır.
            int kernel = Math.Max(31, safe.Width / 2) | 1;
            Cv2.GaussianBlur(region, region, new OpenCvSharp.Size(kernel, kernel), 0);
        }
    }
}
