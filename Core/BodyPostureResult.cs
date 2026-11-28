using OpenCvSharp;
using Point = OpenCvSharp.Point;

namespace YMH219FaceRecognition.Core;

/// <summary>Vücut duruşu sınıfı ve çizilecek iskelet.</summary>
public sealed class BodyPostureResult
{
    public const string Standing = "Ayakta";
    public const string Sitting = "Oturur (Dik)";
    public const string Slouching = "Öne Eğik / Kambur";
    public const string Crouching = "Çömelmiş";
    public const string Lying = "Yatar Pozisyon";
    public const string Unknown = "Belirsiz";

    public string Label { get; set; } = Unknown;

    /// <summary>"MoveNet (ONNX)" veya "Geometrik".</summary>
    public string Source { get; set; } = "Geometrik";

    /// <summary>Kararın dayandığı ölçümler (eşikleri anlamak için ekranda gösterilir).</summary>
    public string Detail { get; set; } = "";

    public List<Point> Joints { get; } = new();
    public List<(Point From, Point To)> Bones { get; } = new();
}
