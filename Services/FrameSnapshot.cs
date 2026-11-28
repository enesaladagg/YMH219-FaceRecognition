using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

/// <summary>Motorun arayüze gönderdiği, kendi Bitmap'lerine sahip kare sonucu.</summary>
public sealed class FrameSnapshot : IDisposable
{
    public required Bitmap Image { get; init; }
    public required IReadOnlyList<FaceAnalysisResult> Faces { get; init; }
    public BodyPostureResult? Posture { get; init; }
    public string? Gesture { get; init; }
    public int SelectedTrackId { get; init; }
    public double Fps { get; init; }
    public double ProcessingMs { get; init; }

    // Boru hattı müfettişi önizlemeleri
    public Bitmap? RawFace { get; set; }
    public Bitmap? ClaheFace { get; set; }
    public Bitmap? LbpFace { get; set; }

    public void Dispose()
    {
        Image.Dispose();
        RawFace?.Dispose();
        ClaheFace?.Dispose();
        LbpFace?.Dispose();
    }
}
