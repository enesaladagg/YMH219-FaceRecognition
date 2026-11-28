using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>
/// Modül 2: CLAHE + LBPH ile kimlik tanıma ve canlı eşik kalibrasyonu. Canlı akışta
/// karar son karelerin oylamasıdır; ağız açmak gibi anlık değişimler kimliği değiştirmez.
/// </summary>
public sealed class LbphRecognitionStep : FaceProcessorStepBase, IResettableStep
{
    private const double ZeroConfidenceDistance = 150;
    private const int WindowSize = 15;

    private sealed class State
    {
        public readonly Queue<(string Name, double Distance)> Recent = new();
        public string? Current;
    }

    private readonly FaceModelService _model;
    private readonly TrackStateStore<State> _states = new();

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
            State state = _states.Get(face.TrackId, context.Timestamp);

            // Korunan veya profilden görülen yüz için yeni tahmin yapılmaz (model önden eğitilir).
            if (!face.IsCoasting && face.ProfileSide == 0)
            {
                using Mat crop = FacePreprocessor.Crop(context.Gray, face.Box);
                using Mat normalized = FacePreprocessor.ApplyClahe(crop);
                var prediction = _model.Predict(normalized);
                if (prediction is not null) state.Recent.Enqueue(prediction.Value);
                while (state.Recent.Count > (context.IsLive ? WindowSize : 1)) state.Recent.Dequeue();
            }
            if (state.Recent.Count > 0) Decide(face, state);
        }
    }

    private void Decide(FaceAnalysisResult face, State state)
    {
        // Eşik her karede yeniden uygulanır; kaydırıcı anında etkili olur.
        var best = state.Recent
            .Where(p => p.Distance <= Threshold)
            .GroupBy(p => p.Name)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();

        double share = best is null ? 0 : (double)best.Count() / state.Recent.Count;

        // Histerezis: tanımak için %50, tanınan kişiyi bırakmak için %20'nin altı gerekir.
        if (share >= 0.5)
            state.Current = best!.Key;
        else if (state.Current is not null &&
                 state.Recent.Count(p => p.Name == state.Current && p.Distance <= Threshold) < state.Recent.Count * 0.2)
            state.Current = null;

        var own = state.Recent.Where(p => p.Name == state.Current && p.Distance <= Threshold).ToList();
        double distance = own.Count > 0 ? own.Average(p => p.Distance) : state.Recent.Average(p => p.Distance);

        face.IsKnown = state.Current is not null && own.Count > 0;
        face.Name = face.IsKnown ? state.Current! : "Bilinmeyen";
        face.Distance = distance;
        face.Confidence = ToConfidence(distance);
    }

    public void Reset() => _states.Clear();
}
