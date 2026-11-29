using OpenCvSharp;

namespace YMH219FaceRecognition.Core;

public enum LivenessState
{
    NotChecked,
    Checking,
    Verified,
    NotVerified
}

/// <summary>Kırpılmış yüz örneğinin kalite ölçümü.</summary>
public sealed record QualityReport(bool IsAcceptable, double Sharpness, double Brightness, string Reason);

/// <summary>Bir yüz için tüm modüllerin ürettiği sonuçlar (Mat tutmaz, UI'a güvenle gider).</summary>
public sealed class FaceAnalysisResult
{
    public int TrackId { get; set; }
    public Rect Box { get; set; }
    /// <summary>Bu karede algılanamadı; son konumu kısa süre korunuyor.</summary>
    public bool IsCoasting { get; set; }
    /// <summary>Yan profilden bulunduysa burnun görüntüdeki yönü: -1 sol, +1 sağ; önden ise 0.</summary>
    public int ProfileSide { get; set; }

    // Yüz öznitelikleri
    /// <summary>Görüntünün solunda kalan gözün merkezi.</summary>
    public Point2f? LeftEye { get; set; }
    public Point2f? RightEye { get; set; }
    /// <summary>Göz açıklık oranı (EAR benzeri, piksel tabanlı tahmin).</summary>
    public double EyeOpenness { get; set; }
    public bool EyesClosed { get; set; }
    /// <summary>Ağız açıklık oranı (MAR benzeri).</summary>
    public double MouthOpenness { get; set; }

    // Kimlik
    public string Name { get; set; } = "Bilinmeyen";
    public bool IsKnown { get; set; }
    /// <summary>Baş döndüğü için kimlik önceki doğrulamadan korunuyor.</summary>
    public bool IsIdentityHeld { get; set; }
    public double Confidence { get; set; }
    public double? Distance { get; set; }

    public QualityReport? Quality { get; set; }
    public LivenessState Liveness { get; set; } = LivenessState.NotChecked;

    // Duygu
    public string? Emotion { get; set; }
    public Dictionary<string, double> EmotionScores { get; } = new();

    // Baş açısı
    public string? GazeDirection { get; set; }
    public double RollDegrees { get; set; }
    /// <summary>Bakış okunun yatay / dikey sapması (-1..1).</summary>
    public Point2f GazeVector { get; set; }

    // Yorgunluk
    public bool IsDrowsy { get; set; }
    public bool IsYawning { get; set; }
    /// <summary>Kalibrasyon yapıldıysa ağzın açık / kapalı kararı.</summary>
    public bool? IsMouthOpen { get; set; }
    public double? FocusScore { get; set; }

    // Mesafe
    public double? DistanceCm { get; set; }
    public string? DistanceNote { get; set; }
}
