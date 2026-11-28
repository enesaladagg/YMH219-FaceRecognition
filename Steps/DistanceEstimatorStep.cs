using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 8: İğne deliği kamera modeli D = (W × f) / P ile uzaklık tahmini.</summary>
public sealed class DistanceEstimatorStep : FaceProcessorStepBase
{
    private const double InterPupilCm = 6.3;
    private const double HorizontalFovDegrees = 60;
    private const double EyeSpanToFaceWidth = 0.42;

    public override string StepName => "Mesafe Ölçer";

    public override void Process(FrameContext context)
    {
        // Odak uzaklığı (piksel) kameranın yatay görüş açısından hesaplanır.
        double focal = context.Frame.Width / (2 * Math.Tan(HorizontalFovDegrees * Math.PI / 360));

        foreach (FaceAnalysisResult face in context.Faces)
        {
            double pixels = face.Box.Width * EyeSpanToFaceWidth;
            if (face.LeftEye is Point2f l && face.RightEye is Point2f r)
            {
                double measured = Math.Sqrt(Math.Pow(r.X - l.X, 2) + Math.Pow(r.Y - l.Y, 2));
                // Yanlış göz tespitlerine karşı akla yatkınlık kontrolü.
                if (measured > face.Box.Width * 0.3 && measured < face.Box.Width * 0.6) pixels = measured;
            }
            if (pixels < 1) continue;

            double cm = InterPupilCm * focal / pixels;
            face.DistanceCm = cm;
            face.DistanceNote = cm < 40 ? "Çok Yakın!" : cm > 90 ? "Uzak" : "İdeal";
        }
    }
}
