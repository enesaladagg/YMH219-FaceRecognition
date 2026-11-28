using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 2: CLAHE + LBPH ile kimlik tanıma ve canlı eşik kalibrasyonu.</summary>
public sealed class LbphRecognitionStep : FaceProcessorStepBase
{
    private const double ZeroConfidenceDistance = 150;
    private readonly FaceModelService _model;

    public LbphRecognitionStep(FaceModelService model) => _model = model;

    public override string StepName => "LBPH Kimlik Tanıma";

    /// <summary>Kabul edilen en büyük LBPH mesafesi (küçük değer = daha katı).</summary>
    public double Threshold { get; set; } = 75;

    /// <summary>LBPH mesafesini (0 = birebir aynı) yüzde güvene çevirir.</summary>
    public static double ToConfidence(double distance) =>
        Math.Clamp((1 - distance / ZeroConfidenceDistance) * 100, 0, 100);

    public override void Process(FrameContext context)
    {
        if (!_model.IsReady) return;

        foreach (FaceAnalysisResult face in context.Faces)
        {
            using Mat crop = FacePreprocessor.Crop(context.Gray, face.Box);
            using Mat normalized = FacePreprocessor.ApplyClahe(crop);

            var prediction = _model.Predict(normalized);
            if (prediction is null) continue;

            face.Distance = prediction.Value.Distance;
            face.Confidence = ToConfidence(prediction.Value.Distance);
            face.IsKnown = prediction.Value.Distance <= Threshold;
            face.Name = face.IsKnown ? prediction.Value.Name : "Bilinmeyen";
        }
    }
}
