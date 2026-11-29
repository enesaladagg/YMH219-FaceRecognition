using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 7: Uyuklama (1,5 sn göz kapalı), esneme ve odak skoru.</summary>
public sealed class FatigueAndFocusStep : FaceProcessorStepBase, IResettableStep
{
    private const double MinYawnRatio = 0.42;   // bundan küçük açıklık esneme sayılmaz
    private const double YawnOverClosed = 2.0;  // kapalı ağız değerinin kaç katı
    private const double MaxYawnRatio = 0.65;   // öğrenilen eşiğin üst sınırı
    private static readonly TimeSpan MouthGap = TimeSpan.FromSeconds(0.35);
    private static readonly TimeSpan DrowsyAfter = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan YawnAfter = TimeSpan.FromSeconds(1.5);

    private sealed class State
    {
        public DateTime? EyesClosedSince;
        public DateTime? MouthOpenSince;
        public DateTime MouthLastOpen;
        public double ClosedMouth = double.MaxValue;
        public bool WasYawning;
        public double Focus = 100;
    }

    public const string MouthClosed = "Ağız kapalı";
    public const string MouthOpen = "Ağız açık";

    private readonly TrackStateStore<State> _states = new();
    private readonly SampleClassifier _mouthModel;

    public FatigueAndFocusStep(SampleClassifier mouthModel) => _mouthModel = mouthModel;

    public override string StepName => "Odak ve Yorgunluk";

    public override void Process(FrameContext context)
    {
        if (!context.IsLive) return;

        foreach (FaceAnalysisResult face in context.Faces)
        {
            DateTime now = context.Timestamp;
            State state = _states.Get(face.TrackId, now);

            // Esneme: kısa süre korunan yüzde de ağız bölgesine bakılır (baş geriye gidince yüz kaçabilir).
            if (face.ProfileSide == 0) TrackMouth(context, face, state, now);

            // Bu karede görülmeyen veya profildeki yüzde ölçüm yoktur: sayaçlar ilerletilmez.
            if (face.IsCoasting || face.ProfileSide != 0)
            {
                state.EyesClosedSince = null;
                face.FocusScore = Math.Clamp(state.Focus, 0, 100);
                continue;
            }

            // Belirgin eğik başta göz bulunamaması "göz kapalı" sayılmaz.
            bool closed = face.EyesClosed && Math.Abs(face.RollDegrees) <= 20;
            state.EyesClosedSince = closed ? state.EyesClosedSince ?? now : null;

            double target = 100;
            if (face.GazeDirection is not null && face.GazeDirection != "Düz Bakıyor") target -= 30;
            if (face.EyesClosed) target -= 25;
            if (face.IsYawning) target -= 25;
            if (face.IsDrowsy) target = 10;

            state.Focus = state.Focus * 0.92 + target * 0.08;
            face.FocusScore = Math.Clamp(state.Focus, 0, 100);
        }
    }

    /// <summary>
    /// Kalibrasyon varsa k-NN, yoksa açıklık oranı kullanılır. Ağız 1,5 sn kesintisiz açıksa
    /// esnemedir; konuşma sırasındaki kısa açılmalar sayılmaz.
    /// </summary>
    private void TrackMouth(FrameContext context, FaceAnalysisResult face, State state, DateTime now)
    {
        bool open;
        if (_mouthModel.IsTrained)
        {
            open = _mouthModel.Classify(SampleClassifier.ExtractMouth(context.Gray, face.Box)) == MouthOpen;
            face.IsMouthOpen = open;
        }
        else
        {
            // Kişinin kapalı ağız değeri öğrenilir (küçük değerler hemen, büyükler çok yavaş).
            state.ClosedMouth = face.MouthOpenness < state.ClosedMouth
                ? face.MouthOpenness
                : state.ClosedMouth * 0.995 + face.MouthOpenness * 0.005;
            open = face.MouthOpenness > Math.Clamp(state.ClosedMouth * YawnOverClosed, MinYawnRatio, MaxYawnRatio);
        }

        // Bir iki karelik ölçüm kopması süreyi sıfırlamaz.
        if (open)
        {
            state.MouthOpenSince ??= now;
            state.MouthLastOpen = now;
        }
        else if (now - state.MouthLastOpen > MouthGap)
        {
            state.MouthOpenSince = null;
        }

        face.IsYawning = state.MouthOpenSince is DateTime since && now - since >= YawnAfter;
        if (face.IsYawning && !state.WasYawning) context.Messages.Add("Esneme Algılandı");
        state.WasYawning = face.IsYawning;
    }

    public void Reset() => _states.Clear();
}
