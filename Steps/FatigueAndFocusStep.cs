using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 7: Uyuklama (1,5 sn göz kapalı), esneme ve odak skoru.</summary>
public sealed class FatigueAndFocusStep : FaceProcessorStepBase, IResettableStep
{
    private const double YawnMouthRatio = 0.55;
    private static readonly TimeSpan DrowsyAfter = TimeSpan.FromSeconds(1.5);
    private static readonly TimeSpan YawnAfter = TimeSpan.FromSeconds(1.0);

    private sealed class State
    {
        public DateTime? EyesClosedSince;
        public DateTime? MouthOpenSince;
        public double Focus = 100;
    }

    private readonly TrackStateStore<State> _states = new();

    public override string StepName => "Odak ve Yorgunluk";

    public override void Process(FrameContext context)
    {
        if (!context.IsLive) return;

        foreach (FaceAnalysisResult face in context.Faces)
        {
            DateTime now = context.Timestamp;
            State state = _states.Get(face.TrackId, now);

            state.EyesClosedSince = face.EyesClosed ? state.EyesClosedSince ?? now : null;
            state.MouthOpenSince = face.MouthOpenness > YawnMouthRatio ? state.MouthOpenSince ?? now : null;

            face.IsDrowsy = state.EyesClosedSince is DateTime eyes && now - eyes >= DrowsyAfter;
            face.IsYawning = state.MouthOpenSince is DateTime mouth && now - mouth >= YawnAfter;

            double target = 100;
            if (face.GazeDirection is not null && face.GazeDirection != "Düz Bakıyor") target -= 30;
            if (face.EyesClosed) target -= 25;
            if (face.IsYawning) target -= 25;
            if (face.IsDrowsy) target = 10;

            state.Focus = state.Focus * 0.92 + target * 0.08;
            face.FocusScore = Math.Clamp(state.Focus, 0, 100);
        }
    }

    public void Reset() => _states.Clear();
}
