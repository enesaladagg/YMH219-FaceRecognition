using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 5: Göz merkezlerinin yüz kutusuna göre sapmasından bakış yönü ve baş yatıklığı.</summary>
public sealed class HeadPoseStep : FaceProcessorStepBase
{
    private const double NeutralEyeHeight = 0.39;
    private const double NeutralEyeX = 0.31;

    public override string StepName => "Bakış Yönü ve Baş Açısı";

    public override void Process(FrameContext context)
    {
        foreach (FaceAnalysisResult face in context.Faces)
        {
            if (face.ProfileSide != 0)
            {
                // Aynalı görüntüde sol = kişinin solu; fotoğrafta tersidir.
                int side = context.IsMirrored ? face.ProfileSide : -face.ProfileSide;
                face.GazeDirection = side > 0 ? "Sağa Bakıyor" : "Sola Bakıyor";
                face.GazeVector = new Point2f(face.ProfileSide, 0);
                continue;
            }

            Rect box = face.Box;
            double yaw, pitch;
            if (face.LeftEye is Point2f left && face.RightEye is Point2f right)
            {
                face.RollDegrees = Math.Atan2(right.Y - left.Y, right.X - left.X) * 180 / Math.PI;
                yaw = ((left.X + right.X) / 2 - (box.X + box.Width / 2.0)) / box.Width;
                pitch = ((left.Y + right.Y) / 2 - box.Y) / box.Height - NeutralEyeHeight;
            }
            else if ((face.LeftEye ?? face.RightEye) is Point2f eye)
            {
                // Baş yana dönünce çoğu zaman tek göz bulunur: beklenen yerinden sapmasına bakılır.
                double expected = face.LeftEye is not null ? NeutralEyeX : 1 - NeutralEyeX;
                yaw = (eye.X - box.X) / box.Width - expected;
                pitch = (eye.Y - box.Y) / box.Height - NeutralEyeHeight;
            }
            else
            {
                face.GazeDirection = null;
                continue;
            }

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
