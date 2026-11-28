using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 3: Göz kırpma (açık → kapalı → açık) görülmeden yüzü canlı saymaz.</summary>
public sealed class LivenessCheckStep : FaceProcessorStepBase, IResettableStep
{
    private sealed class State
    {
        public DateTime? FirstSeen;
        public DateTime? ClosedSince;
        public DateTime? LastBlink;
        public bool SawOpenEyes;
    }

    private static readonly TimeSpan GracePeriod = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan ValidFor = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan MaxBlink = TimeSpan.FromSeconds(0.8);

    private readonly TrackStateStore<State> _states = new();

    public override string StepName => "Canlılık Kontrolü";

    public override void Process(FrameContext context)
    {
        foreach (FaceAnalysisResult face in context.Faces)
        {
            // Tek fotoğrafta zamana bağlı hareket ölçülemez.
            if (!context.IsLive)
            {
                face.Liveness = LivenessState.NotVerified;
                continue;
            }

            DateTime now = context.Timestamp;
            State state = _states.Get(face.TrackId, now);
            state.FirstSeen ??= now;

            // Görülmeyen / profildeki yüzün ölçümü sahte göz kırpma üretmesin.
            if (face.IsCoasting || face.ProfileSide != 0)
            {
                state.ClosedSince = null;
                state.SawOpenEyes = false;
            }
            else if (face.EyesClosed)
            {
                if (state.SawOpenEyes) state.ClosedSince ??= now;
            }
            else
            {
                if (state.ClosedSince is DateTime closed && now - closed <= MaxBlink)
                    state.LastBlink = now;
                state.ClosedSince = null;
                state.SawOpenEyes = true;
            }

            if (state.LastBlink is DateTime blink && now - blink <= ValidFor)
                face.Liveness = LivenessState.Verified;
            else
                face.Liveness = now - state.FirstSeen < GracePeriod ? LivenessState.Checking : LivenessState.NotVerified;
        }
    }

    public void Reset() => _states.Clear();
}
