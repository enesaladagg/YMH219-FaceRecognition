using OpenCvSharp;

namespace YMH219FaceRecognition.Core;

/// <summary>Tek bir karenin boru hattı boyunca taşınan tüm verisi.</summary>
public sealed class FrameContext : IDisposable
{
    public FrameContext(Mat frame, bool isLive, bool isMirrored)
    {
        Frame = frame.Clone();
        Gray = new Mat();
        Cv2.CvtColor(Frame, Gray, ColorConversionCodes.BGR2GRAY);
        Display = frame.Clone();
        IsLive = isLive;
        IsMirrored = isMirrored;
        Timestamp = DateTime.Now;
    }

    /// <summary>Ham BGR görüntü (modüller değiştirmez).</summary>
    public Mat Frame { get; }

    /// <summary>Gri tonlamalı görüntü.</summary>
    public Mat Gray { get; }

    /// <summary>Ekrana gidecek kopya (gizlilik bulanıklığı buna uygulanır).</summary>
    public Mat Display { get; }

    public bool IsLive { get; }
    public bool IsMirrored { get; }
    public DateTime Timestamp { get; }

    public List<FaceAnalysisResult> Faces { get; } = new();
    public BodyPostureResult? Posture { get; set; }

    public double Fps { get; set; }
    public double ProcessingMs { get; set; }
    public List<string> Messages { get; } = new();

    /// <summary>Algılanan baş / el jesti (yalnızca algılandığı karelerde dolu).</summary>
    public string? Gesture { get; set; }

    /// <summary>Görüntünün ortasında gösterilecek eğitim yönlendirmesi.</summary>
    public string? Banner { get; set; }

    /// <summary>El sallama jesti anlık kayıt istediğinde true olur.</summary>
    public bool SnapshotRequested { get; set; }

    /// <summary>En büyük (kameraya en yakın) yüz.</summary>
    public FaceAnalysisResult? PrimaryFace => Faces.MaxBy(f => f.Box.Width * f.Box.Height);

    public void Dispose()
    {
        Frame.Dispose();
        Gray.Dispose();
        Display.Dispose();
    }
}
