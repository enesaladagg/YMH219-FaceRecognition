using OpenCvSharp;
using OpenCvSharp.Dnn;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 4: Duygu analizi. ONNX modeli varsa derin öğrenme, yoksa Haar + oranlar.</summary>
public sealed class EmotionAnalysisStep : FaceProcessorStepBase, IResettableStep, IDisposable
{
    private const string Happy = "Mutlu";
    private const string Neutral = "Nötr";
    private const string Surprised = "Şaşkın";
    private const string Serious = "Ciddi/Odaklı";
    private const string Sad = "Üzgün";
    private const string Angry = "Sinirli";

    // FER+ "nötr"e yatkındır; zayıf kalan üzgün / sinirli ifadeler görünsün diye ağırlıklandırılır.
    private const double SubtleGain = 1.6;
    private static readonly string[] Labels = { Happy, Neutral, Surprised, Serious, Sad, Angry };
    private const double SwitchMargin = 12;
    private static readonly TimeSpan SwitchDelay = TimeSpan.FromSeconds(0.6);

    private sealed class State
    {
        public double[]? Smoothed;
        public string? Shown;
        public string? Candidate;
        public DateTime CandidateSince;
    }

    private readonly CascadeClassifier? _smileCascade;
    private readonly TrackStateStore<State> _states = new();
    private Net? _net;

    public EmotionAnalysisStep(ICollection<string> warnings)
    {
        _smileCascade = CascadeLoader.TryLoad(AppPaths.SmileCascade, warnings);
        _net = OnnxModelLoader.TryLoad(AppPaths.EmotionOnnx, warnings);
    }

    public override string StepName => "Duygu Analizi";

    public string Mode => _net is null ? "Geometrik/Haar" : "ONNX (FER+)";

    public override void Process(FrameContext context)
    {
        foreach (FaceAnalysisResult face in context.Faces.Where(f => f.ProfileSide == 0))
        {
            double[]? scores = null;
            if (_net is not null)
            {
                try
                {
                    scores = PredictWithNetwork(context.Gray, face.Box);
                }
                catch (Exception ex)
                {
                    // Uyumsuz model: bir kez uyar, geometrik moda dön.
                    context.Messages.Add($"Duygu ONNX modeli çalıştırılamadı, geometrik moda geçildi: {ex.Message}");
                    _net.Dispose();
                    _net = null;
                }
            }
            scores ??= PredictWithGeometry(context.Gray, face);
            State state = _states.Get(face.TrackId, context.Timestamp);
            if (state.Smoothed is not null && state.Smoothed.Length != scores.Length) state.Smoothed = null;

            // Titremeyi azaltmak için üstel yumuşatma.
            state.Smoothed = state.Smoothed is null
                ? scores
                : face.IsCoasting ? state.Smoothed
                : state.Smoothed.Zip(scores, (old, now) => old * 0.85 + now * 0.15).ToArray();

            double total = state.Smoothed.Sum();
            for (int i = 0; i < state.Smoothed.Length; i++)
                face.EmotionScores[Labels[i]] = state.Smoothed[i] / total * 100;
            face.Emotion = Stabilize(state, face.EmotionScores, context.Timestamp);
        }
    }

    /// <summary>
    /// Gösterilen duygu, yenisi belirgin biçimde öne geçip bir süre öyle kalmadan değişmez.
    /// </summary>
    public static string Stabilize(ref string? shown, ref string? candidate, ref DateTime since,
        IReadOnlyDictionary<string, double> scores, DateTime now)
    {
        string leader = scores.MaxBy(p => p.Value).Key;
        if (shown is null) return shown = leader;

        if (leader == shown || scores[leader] - scores[shown] < SwitchMargin)
        {
            candidate = null;
            return shown;
        }
        if (candidate != leader)
        {
            candidate = leader;
            since = now;
        }
        if (now - since >= SwitchDelay) shown = leader;
        return shown;
    }

    private static string Stabilize(State state, IReadOnlyDictionary<string, double> scores, DateTime now) =>
        Stabilize(ref state.Shown, ref state.Candidate, ref state.CandidateSince, scores, now);

    private double[] PredictWithNetwork(Mat gray, Rect box)
    {
        using var region = new Mat(gray, box);
        using Mat blob = CvDnn.BlobFromImage(region, 1.0, new OpenCvSharp.Size(64, 64));
        _net!.SetInput(blob);
        using Mat output = _net.Forward();

        // FER+ sırası: nötr, mutlu, şaşkın, üzgün, kızgın, tiksinti, korku, küçümseme
        var p = new double[8];
        for (int i = 0; i < 8; i++) p[i] = Math.Exp(output.At<float>(0, i));
        double sum = p.Sum();
        return new[]
        {
            p[1] / sum, p[0] / sum, p[2] / sum, (p[5] + p[6] + p[7]) / sum,
            p[3] / sum * SubtleGain, p[4] / sum * SubtleGain
        };
    }

    private double[] PredictWithGeometry(Mat gray, FaceAnalysisResult face)
    {
        double smile = MeasureSmile(gray, face.Box);
        double surprised = Math.Clamp((face.MouthOpenness - 0.35) / 0.35, 0, 1) * (1 - smile);
        double serious = (face.EyesClosed ? 0.2 : 0.35) * (1 - smile) * (1 - surprised);
        if (face.MouthOpenness < 0.15) serious += 0.15 * (1 - smile);
        double neutral = Math.Max(0.05, 0.6 * (1 - smile) * (1 - surprised));
        // Üzüntü, yüz noktaları olmadan güvenilir ölçülemez; yalnız ONNX modeliyle verilir.
        return new[] { smile + 0.02, neutral, surprised + 0.02, serious + 0.02 };
    }

    /// <summary>Alt yüzde gülümseme arar; daha yüksek komşu sayısında da bulunuyorsa güçlüdür.</summary>
    private double MeasureSmile(Mat gray, Rect box)
    {
        if (_smileCascade is null) return 0;

        using var lower = new Mat(gray, new Rect(box.X, box.Y + box.Height / 2, box.Width, box.Height / 2));
        using var resized = new Mat();
        Cv2.Resize(lower, resized, new OpenCvSharp.Size(200, 100));
        Cv2.EqualizeHist(resized, resized);

        foreach ((int neighbours, double score) in new[] { (35, 0.95), (22, 0.7), (14, 0.4) })
        {
            if (_smileCascade.DetectMultiScale(resized, 1.2, neighbours, HaarDetectionTypes.ScaleImage,
                    new OpenCvSharp.Size(50, 25)).Length > 0)
                return score;
        }
        return 0;
    }

    public void Reset() => _states.Clear();

    public void Dispose()
    {
        _smileCascade?.Dispose();
        _net?.Dispose();
    }
}
