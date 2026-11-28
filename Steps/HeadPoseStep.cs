using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 5: Göz merkezlerinin yüz kutusuna göre sapmasından bakış yönü ve baş yatıklığı.</summary>
public sealed class HeadPoseStep : FaceProcessorStepBase
{
    private const double NeutralEyeHeight = 0.39;

    public override string StepName => "Bakış Yönü ve Baş Açısı";

    public override void Process(FrameContext context)
    {
        foreach (FaceAnalysisResult face in context.Faces)
        {
            if (face.LeftEye is not Point2f left || face.RightEye is not Point2f right)
            {
                face.GazeDirection = null;
                continue;
            }

            face.RollDegrees = Math.Atan2(right.Y - left.Y, right.X - left.X) * 180 / Math.PI;

            Rect box = face.Box;
            double yaw = ((left.X + right.X) / 2 - (box.X + box.Width / 2.0)) / box.Width;
            double pitch = ((left.Y + right.Y) / 2 - box.Y) / box.Height - NeutralEyeHeight;

            // Aynalanmamış fotoğrafta kişinin sağı görüntünün solundadır.
            double subjectYaw = context.IsMirrored ? yaw : -yaw;

            face.GazeDirection =
                subjectYaw > 0.045 ? "Sağa Bakıyor" :
                subjectYaw < -0.045 ? "Sola Bakıyor" :
                pitch < -0.045 ? "Yukarı Bakıyor" :
                pitch > 0.05 ? "Aşağı Bakıyor" :
                "Düz Bakıyor";

            face.GazeVector = new Point2f(
                (float)Math.Clamp(yaw * 8, -1, 1),
                (float)Math.Clamp(pitch * 8, -1, 1));
        }
    }
}
