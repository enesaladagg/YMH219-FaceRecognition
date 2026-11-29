using System.Collections.Concurrent;
using System.Diagnostics;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Steps;

namespace YMH219FaceRecognition.Services;

/// <summary>
/// Uygulamanın beyni: modülleri kurar, kareleri boru hattından geçirir, örnek toplar
/// ve kayıtları yönetir. Form yalnızca bu sınıfla konuşur.
/// </summary>
public sealed class VisionEngine : IDisposable
{
    public const int SamplesPerSession = 50;
    private const int SamplesPerPrompt = 10;
    private static readonly TimeSpan PromptPause = TimeSpan.FromSeconds(1.5);

    /// <summary>Farklı poz ve ifadeler toplanırsa tanıma daha kararlı olur.</summary>
    private static readonly string[] Prompts =
    {
        "Düz bakın", "Başınızı hafif SAĞA çevirin", "Başınızı hafif SOLA çevirin",
        "Hafif yukarı ve aşağı bakın", "Gülümseyin, ağzınızı açın"
    };
    private static readonly TimeSpan SampleInterval = TimeSpan.FromMilliseconds(250);

    private readonly object _lock = new();
    private readonly ProcessingPipeline _pipeline = new();
    private readonly Dictionary<string, DateTime> _recentMessages = new();
    private readonly Stopwatch _frameClock = new();

    private Mat? _lastDisplay;
    private Bitmap? _lastImage;
    private List<FaceAnalysisResult> _lastFaces = new();
    private double _fps;

    private string? _collectName;
    private int _collected;
    private DateTime _lastSampleTime;

    public VisionEngine()
    {
        var warnings = new List<string>();

        // Sıra önemlidir: algılama → kalite → kimlik → analizler → gizlilik.
        Detection = _pipeline.Add(new FaceDetectionStep(warnings));
        Quality = _pipeline.Add(new QualityGateStep());
        Recognition = _pipeline.Add(new LbphRecognitionStep(Model));
        Liveness = _pipeline.Add(new LivenessCheckStep());
        Emotion = _pipeline.Add(new EmotionAnalysisStep(warnings));
        HeadPose = _pipeline.Add(new HeadPoseStep());
        PostureModel.Load(warnings);
        Posture = _pipeline.Add(new BodyPostureStep(PostureModel, warnings));
        MouthModel.Load(warnings);
        Fatigue = _pipeline.Add(new FatigueAndFocusStep(MouthModel));
        Distance = _pipeline.Add(new DistanceEstimatorStep());
        Gesture = _pipeline.Add(new GestureControlStep());
        Privacy = _pipeline.Add(new PrivacyBlurStep());

        warnings.ForEach(Log);
        Model.TryLoad(out string modelMessage);
        Log(modelMessage);
        Log($"Duygu modu: {Emotion.Mode} | Duruş modu: {Posture.Mode}");
        StartupWarnings = warnings;
    }

    public FaceModelService Model { get; } = new();
    public DatasetService Dataset { get; } = new();
    public SampleClassifier PostureModel { get; } = new(AppPaths.PostureSamples);
    public SampleClassifier MouthModel { get; } = new(AppPaths.MouthSamples);
    public BehaviorAnalyticsService Analytics { get; } = new();

    public FaceDetectionStep Detection { get; }
    public QualityGateStep Quality { get; }
    public LbphRecognitionStep Recognition { get; }
    public LivenessCheckStep Liveness { get; }
    public EmotionAnalysisStep Emotion { get; }
    public HeadPoseStep HeadPose { get; }
    public BodyPostureStep Posture { get; }
    public FatigueAndFocusStep Fatigue { get; }
    public DistanceEstimatorStep Distance { get; }
    public GestureControlStep Gesture { get; }
    public PrivacyBlurStep Privacy { get; }

    /// <summary>Eksik / bozuk dosya uyarıları (açılışta kullanıcıya gösterilir).</summary>
    public IReadOnlyList<string> StartupWarnings { get; }

    /// <summary>Arayüzün okuyacağı olay günlüğü (thread güvenli).</summary>
    public ConcurrentQueue<string> Messages { get; } = new();

    /// <summary>Müfettiş panelinde gösterilecek yüz (0 = en büyük yüz).</summary>
    public int SelectedTrackId { get; set; }

    public bool IsCollecting => _collectName is not null;
    public string CollectionStatus { get; private set; } = "";

    private const int SamplesPerLabel = 40;
    private string? _recordLabel;
    private SampleClassifier? _recordTarget;
    private int _recorded;
    private DateTime _recordFrom;

    /// <summary>Şu anda kaydedilen duruş / ağız etiketi (yoksa null).</summary>
    public string? RecordingLabel => _recordLabel;

    /// <summary>Geri sayımdan sonra duruş örneği kaydeder.</summary>
    public void StartPostureRecording(string label) => StartRecording(PostureModel, label, countdownSeconds: 5);

    /// <summary>Geri sayımdan sonra ağız (açık / kapalı) örneği kaydeder.</summary>
    public void StartMouthRecording(string label) => StartRecording(MouthModel, label, countdownSeconds: 3);

    private void StartRecording(SampleClassifier target, string label, int countdownSeconds)
    {
        lock (_lock)
        {
            target.Remove(label);
            _recordTarget = target;
            _recordLabel = label;
            _recorded = 0;
            _recordFrom = DateTime.Now.AddSeconds(countdownSeconds);
        }
    }

    public void StopRecording()
    {
        lock (_lock)
        {
            if (_recordLabel is null) return;
            try
            {
                _recordTarget!.Save();
                Log($"Eğitim kaydedildi: {_recordLabel} ({_recorded} örnek).");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log($"Eğitim örnekleri kaydedilemedi: {ex.Message}");
            }
            _recordLabel = null;
        }
    }

    public void ClearPostureModel()
    {
        lock (_lock)
        {
            _recordLabel = null;
            PostureModel.Clear();
            Posture.Reset();
        }
    }

    public void ClearMouthModel()
    {
        lock (_lock)
        {
            _recordLabel = null;
            MouthModel.Clear();
        }
    }

    private void Record(FrameContext context)
    {
        if (!context.IsLive) return;

        double wait = (_recordFrom - context.Timestamp).TotalSeconds;
        if (wait > 0)
        {
            context.Banner = $"{_recordLabel}: hazırlanın... {Math.Ceiling(wait):F0}";
            return;
        }

        float[] features;
        if (_recordTarget == MouthModel)
        {
            if (context.PrimaryFace is not FaceAnalysisResult face || face.ProfileSide != 0)
            {
                context.Banner = "Yüzünüzü kameraya çevirin";
                return;
            }
            features = SampleClassifier.ExtractMouth(context.Gray, face.Box);
        }
        else
        {
            features = SampleClassifier.Extract(context.Gray, context.PrimaryFace);
        }

        _recordTarget!.Add(_recordLabel!, features);
        _recorded++;
        _recordFrom = context.Timestamp + TimeSpan.FromMilliseconds(150);
        context.Banner = $"{_recordLabel} kaydediliyor: {_recorded}/{SamplesPerLabel}";
        if (_recorded >= SamplesPerLabel) StopRecording();
    }

    public int CollectedCount => _collected;

    public void StartCollection(string name)
    {
        lock (_lock)
        {
            _collectName = name;
            _collected = 0;
            _lastSampleTime = DateTime.MinValue;
            CollectionStatus = $"'{name}' için örnek toplanıyor...";
        }
    }

    private string CurrentPrompt => Prompts[Math.Min(_collected / SamplesPerPrompt, Prompts.Length - 1)];

    public void StopCollection()
    {
        lock (_lock)
        {
            if (_collectName is null) return;
            CollectionStatus = $"'{_collectName}': bu oturumda {_collected} örnek, toplam {Dataset.CountSamples(_collectName)}.";
            Log(CollectionStatus);
            _collectName = null;
        }
    }

    /// <summary>Kaynak değiştiğinde zamana bağlı modül hafızasını temizler.</summary>
    public void ResetTemporalState()
    {
        lock (_lock)
        {
            _pipeline.Reset();
            _frameClock.Reset();
            _fps = 0;
        }
    }

    public FrameSnapshot Process(Mat frame, bool isLive, bool isMirrored)
    {
        lock (_lock)
        {
            if (!isLive) _pipeline.Reset();

            var stopwatch = Stopwatch.StartNew();
            using var context = new FrameContext(frame, isLive, isMirrored);
            context.Fps = isLive ? UpdateFps() : 0;
            _pipeline.Run(context);
            context.ProcessingMs = stopwatch.Elapsed.TotalMilliseconds;

            if (_collectName is not null) CollectSample(context);
            if (_collectName is not null) context.Banner = isLive ? $"{CurrentPrompt}  ({_collected}/{SamplesPerSession})" : CollectionStatus;
            if (_recordLabel is not null) Record(context);

            FaceAnalysisResult? selected =
                context.Faces.FirstOrDefault(f => f.TrackId == SelectedTrackId) ?? context.PrimaryFace;
            Bitmap image = OverlayRenderer.Render(context, selected?.TrackId ?? 0);
            Remember(context, image);

            foreach (AttendanceRecord record in Analytics.Track(context))
                Log($"Yoklama: {record.Name} (%{record.Confidence:F0})");
            if (context.SnapshotRequested) HandleGestureSnapshot(context, image);
            foreach (string message in context.Messages) Log(message);

            var snapshot = new FrameSnapshot
            {
                Image = image,
                Faces = context.Faces.ToList(),
                Posture = context.Posture,
                Gesture = context.Gesture,
                SelectedTrackId = selected?.TrackId ?? 0,
                Fps = context.Fps,
                ProcessingMs = context.ProcessingMs
            };
            if (selected is not null) AddInspectorPreviews(snapshot, context, selected);
            return snapshot;
        }
    }

    /// <summary>İşaretlenmiş son görüntüyü CapturedFaces/ klasörüne kaydeder.</summary>
    public string? SaveSnapshot()
    {
        lock (_lock) return _lastImage is null ? null : SaveImage(_lastImage);
    }

    /// <summary>Son karedeki yüzleri tek tek kaydeder (gizlilik açıksa bulanık hâliyle).</summary>
    public int SaveFaces()
    {
        lock (_lock)
        {
            if (_lastDisplay is null || _lastFaces.Count == 0) return 0;
            Directory.CreateDirectory(AppPaths.Captured);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            for (int i = 0; i < _lastFaces.Count; i++)
            {
                using var crop = new Mat(_lastDisplay, _lastFaces[i].Box);
                ImageIo.Write(Path.Combine(AppPaths.Captured, $"yuz_{stamp}_{i + 1}.png"), crop);
            }
            return _lastFaces.Count;
        }
    }

    /// <summary>Şu anki oturuşu "dik" referansı olarak yeniden öğretir.</summary>
    public void CalibratePosture()
    {
        lock (_lock) Posture.Reset();
    }

    public void Log(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        lock (_recentMessages)
        {
            // Her karede tekrarlayan uyarılar günlüğü doldurmasın.
            DateTime now = DateTime.Now;
            if (_recentMessages.TryGetValue(message, out DateTime last) && now - last < TimeSpan.FromSeconds(5)) return;
            if (_recentMessages.Count > 200) _recentMessages.Clear();
            _recentMessages[message] = now;
            Messages.Enqueue($"{now:HH:mm:ss}  {message}");
        }
    }

    private void CollectSample(FrameContext context)
    {
        if (context.IsLive && context.Timestamp - _lastSampleTime < SampleInterval) return;

        FaceAnalysisResult? face =
            context.Faces.Count == 1 && !context.Faces[0].IsCoasting && context.Faces[0].ProfileSide == 0 ? context.Faces[0] :
            context.IsLive ? null : context.Faces.FirstOrDefault(f => f.TrackId == SelectedTrackId);

        if (face is null)
        {
            CollectionStatus = context.Faces.Count == 0
                ? "Reddedildi: yüz bulunamadı."
                : context.Faces.Count == 1 ? "Bekleniyor: yüzünüzü biraz daha kameraya çevirin."
                : "Reddedildi: karede birden fazla yüz var. Tek kişi olmalı (fotoğrafta listeden yüz seçin).";
        }
        else if (Quality.IsEnabled && face.Quality is { IsAcceptable: false } report)
        {
            CollectionStatus = $"Reddedildi: {report.Reason}.";
        }
        else
        {
            try
            {
                using Mat crop = FacePreprocessor.Crop(context.Gray, face.Box);
                int total = Dataset.SaveSample(_collectName!, crop);
                _collected++;
                // Yeni yönergeye geçerken pozisyon almak için kısa bir ara verilir.
                _lastSampleTime = _collected % SamplesPerPrompt == 0 ? context.Timestamp + PromptPause : context.Timestamp;
                CollectionStatus = $"'{_collectName}': {_collected}/{SamplesPerSession} örnek (toplam {total}).";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log($"Örnek kaydedilemedi: {ex.Message}");
                _collectName = null;
                return;
            }
        }

        // Fotoğraf modunda tek deneme yapılır.
        if (!context.IsLive)
        {
            Log(CollectionStatus);
            _collectName = null;
        }
        else if (_collected >= SamplesPerSession)
        {
            Log($"Örnek toplama tamamlandı: {CollectionStatus} Şimdi 'Modeli Eğit' düğmesine basın.");
            _collectName = null;
        }
    }

    private void HandleGestureSnapshot(FrameContext context, Bitmap image)
    {
        try
        {
            Log($"Jestle anlık görüntü kaydedildi: {SaveImage(image)}");
            foreach (FaceAnalysisResult face in context.Faces.Where(f => f.IsKnown))
                Analytics.TryRecord(face.Name, face.Confidence, "El sallama", context.Timestamp);
        }
        catch (Exception ex)
        {
            Log($"Anlık görüntü kaydedilemedi: {ex.Message}");
        }
    }

    private static string SaveImage(Bitmap image)
    {
        Directory.CreateDirectory(AppPaths.Captured);
        string path = Path.Combine(AppPaths.Captured, $"kare_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
        image.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return Path.GetFullPath(path);
    }

    private void AddInspectorPreviews(FrameSnapshot snapshot, FrameContext context, FaceAnalysisResult face)
    {
        // Gizlilik açıkken tanınmayan yüz müfettişte de bulanık görünür.
        Mat source = Privacy.IsEnabled && !face.IsKnown ? context.Display : context.Frame;

        using Mat color = FacePreprocessor.Crop(source, face.Box);
        using var gray = new Mat();
        Cv2.CvtColor(color, gray, ColorConversionCodes.BGR2GRAY);
        using Mat clahe = FacePreprocessor.ApplyClahe(gray);
        using Mat lbp = FacePreprocessor.ComputeLbp(clahe);

        snapshot.RawFace = BitmapConverter.ToBitmap(color);
        snapshot.ClaheFace = BitmapConverter.ToBitmap(clahe);
        snapshot.LbpFace = BitmapConverter.ToBitmap(lbp);
    }

    private void Remember(FrameContext context, Bitmap image)
    {
        _lastDisplay?.Dispose();
        _lastDisplay = context.Display.Clone();
        _lastImage?.Dispose();
        _lastImage = (Bitmap)image.Clone();
        _lastFaces = context.Faces.ToList();
    }

    private double UpdateFps()
    {
        double seconds = _frameClock.Elapsed.TotalSeconds;
        _frameClock.Restart();
        if (seconds > 0 && seconds < 1) _fps = _fps == 0 ? 1 / seconds : _fps * 0.9 + 0.1 / seconds;
        return _fps;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            Detection.Dispose();
            Emotion.Dispose();
            Posture.Dispose();
            Gesture.Dispose();
            Model.Dispose();
            _lastDisplay?.Dispose();
            _lastImage?.Dispose();
        }
    }
}
