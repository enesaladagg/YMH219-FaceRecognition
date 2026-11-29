using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>
/// Modül 2: CLAHE + LBPH ile kimlik tanıma ve canlı eşik kalibrasyonu. Canlı akışta
/// karar son karelerin oylamasıdır; ağız açmak veya başı çevirmek kimliği hemen değiştirmez.
/// </summary>
public sealed class LbphRecognitionStep : FaceProcessorStepBase, IResettableStep
{
    private const double ZeroConfidenceDistance = 150;
    private const int WindowSize = 15;

    // Tanımak için eşik aynen, tanınmış kişiyi takip ederken korumak için biraz gevşek uygulanır.
    private const double KeepFactor = 1.3;
    private static readonly TimeSpan HoldWhileTurned = TimeSpan.FromSeconds(8);

    private sealed class State
    {
        public readonly Queue<(string Name, double Distance)> Recent = new();
        public string? Current;
        public double Threshold;
        public double LastDistance;
        public DateTime LastConfirmed;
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

    /// <summary>Baş yana dönük veya eğik mi? LBPH modeli önden örneklerle iyi çalışır.</summary>
    public static bool IsTurned(FaceAnalysisResult face)
    {
        if (face.ProfileSide != 0 || face.LeftEye is not Point2f left || face.RightEye is not Point2f right)
            return true;

        double yaw = ((left.X + right.X) / 2 - (face.Box.X + face.Box.Width / 2.0)) / face.Box.Width;
        double roll = Math.Atan2(right.Y - left.Y, right.X - left.X) * 180 / Math.PI;
        return Math.Abs(yaw) > 0.045 || Math.Abs(roll) > 10;
    }

    public override void Process(FrameContext context)
    {
        if (!_model.IsReady) return;

        foreach (FaceAnalysisResult face in context.Faces)
        {
            State state = _states.Get(face.TrackId, context.Timestamp);

            // Eşik değiştirildiyse karar baştan, yeni değerle verilir.
            if (state.Threshold != Threshold)
            {
                state.Threshold = Threshold;
                state.Current = null;
            }

            // Takip kesilmeden baş döndüyse, az önce önden doğrulanan kimlik korunur.
            if (context.IsLive && state.Current is not null && IsTurned(face) &&
                context.Timestamp - state.LastConfirmed <= HoldWhileTurned)
            {
                Show(face, state.Current, state.LastDistance);
                face.IsIdentityHeld = true;
                continue;
            }

            // Korunan veya profilden görülen yüz için yeni tahmin yapılmaz (model önden eğitilir).
            if (!face.IsCoasting && face.ProfileSide == 0)
            {
                using Mat crop = FacePreprocessor.Crop(context.Gray, face.Box);
                using Mat normalized = FacePreprocessor.ApplyClahe(crop);
                var prediction = _model.Predict(normalized);
                if (prediction is not null)
                {
                    state.Recent.Enqueue(prediction.Value);
                    Decide(state, prediction.Value, context);
                }
            }
            if (state.Recent.Count == 0) continue;

            if (state.Current is not null)
                Show(face, state.Current, state.LastDistance);
            else
                Show(face, null, state.Recent.Average(p => p.Distance));
        }
    }

    private void Decide(State state, (string Name, double Distance) latest, FrameContext context)
    {
        while (state.Recent.Count > (context.IsLive ? WindowSize : 1)) state.Recent.Dequeue();

        // Tanımak için pencerenin en az yarısı eşiğin altında olmalı.
        var best = state.Recent
            .Where(p => p.Distance <= Threshold)
            .GroupBy(p => p.Name)
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();
        if (best is not null && best.Count() >= state.Recent.Count * 0.5 && best.Key != state.Current)
        {
            state.Current = best.Key;
            state.LastConfirmed = context.Timestamp;
            state.LastDistance = best.Average(p => p.Distance);
        }
        if (state.Current is null) return;

        // Histerezis: kişi ancak gevşek eşiği tutan kareler %20'nin altına inince bırakılır.
        int support = state.Recent.Count(p => p.Name == state.Current && p.Distance <= Threshold * KeepFactor);
        if (support < state.Recent.Count * 0.2)
        {
            state.Current = null;
        }
        else if (latest.Name == state.Current && latest.Distance <= Threshold * KeepFactor)
        {
            state.LastDistance = state.LastDistance * 0.8 + latest.Distance * 0.2;
            if (latest.Distance <= Threshold) state.LastConfirmed = context.Timestamp;
        }
    }

    private static void Show(FaceAnalysisResult face, string? name, double distance)
    {
        face.IsKnown = name is not null;
        face.Name = name ?? "Bilinmeyen";
        face.Distance = distance;
        face.Confidence = ToConfidence(distance);
    }

    public void Reset() => _states.Clear();
}
