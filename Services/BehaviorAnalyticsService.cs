using System.Globalization;
using System.Text;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

public sealed record AttendanceRecord(DateTime Time, string Name, double Confidence, string Source);

/// <summary>
/// Bekleme süreli yoklama defteri ve duygu / duruş süre istatistiği.
/// Veriler bellekte tutulur; yalnızca kullanıcı isteyince CSV'ye yazılır.
/// </summary>
public sealed class BehaviorAnalyticsService
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    private readonly object _lock = new();
    private readonly List<AttendanceRecord> _records = new();
    private readonly Dictionary<string, DateTime> _lastSeen = new();
    private readonly Dictionary<string, double> _emotionSeconds = new();
    private readonly Dictionary<string, double> _postureSeconds = new();
    private DateTime? _previousFrame;

    public bool IsEnabled { get; set; } = true;

    /// <summary>Canlı karedeki sonuçları işler; yeni yoklama kayıtlarını döndürür.</summary>
    public List<AttendanceRecord> Track(FrameContext context)
    {
        var added = new List<AttendanceRecord>();
        if (!IsEnabled || !context.IsLive) return added;

        lock (_lock)
        {
            // Kamera durup yeniden başladığında aradaki boşluk süreye eklenmez.
            double elapsed = _previousFrame is null ? 0 : (context.Timestamp - _previousFrame.Value).TotalSeconds;
            _previousFrame = context.Timestamp;
            if (elapsed > 1) elapsed = 0;

            string? emotion = context.PrimaryFace?.Emotion;
            if (emotion is not null) Add(_emotionSeconds, emotion, elapsed);
            if (context.Posture is not null) Add(_postureSeconds, context.Posture.Label, elapsed);

            foreach (FaceAnalysisResult face in context.Faces.Where(f => f.IsKnown))
            {
                AttendanceRecord? record = TryRecord(face.Name, face.Confidence, "Otomatik", context.Timestamp);
                if (record is not null) added.Add(record);
            }
        }
        return added;
    }

    /// <summary>Aynı kişi 30 saniye içinde ikinci kez yazılmaz.</summary>
    public AttendanceRecord? TryRecord(string name, double confidence, string source, DateTime time)
    {
        lock (_lock)
        {
            if (_lastSeen.TryGetValue(name, out DateTime last) && time - last < Cooldown) return null;
            _lastSeen[name] = time;
            var record = new AttendanceRecord(time, name, confidence, source);
            _records.Add(record);
            return record;
        }
    }

    public string ExportCsv()
    {
        lock (_lock)
        {
            Directory.CreateDirectory(AppPaths.Reports);
            string path = Path.Combine(AppPaths.Reports, $"rapor_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            var csv = new StringBuilder();

            csv.AppendLine("YOKLAMA");
            csv.AppendLine("Zaman;Kişi;Güven (%);Kaynak");
            foreach (AttendanceRecord r in _records)
                csv.AppendLine($"{r.Time:yyyy-MM-dd HH:mm:ss};{Escape(r.Name)};{r.Confidence.ToString("F0", CultureInfo.InvariantCulture)};{r.Source}");

            AppendDurations(csv, "DUYGU SÜRELERİ", _emotionSeconds);
            AppendDurations(csv, "DURUŞ SÜRELERİ", _postureSeconds);

            // BOM: Excel'in Türkçe karakterleri doğru açması için.
            File.WriteAllText(path, csv.ToString(), new UTF8Encoding(true));
            return Path.GetFullPath(path);
        }
    }

    private static void AppendDurations(StringBuilder csv, string title, Dictionary<string, double> values)
    {
        csv.AppendLine();
        csv.AppendLine(title);
        csv.AppendLine("Durum;Süre (sn)");
        foreach ((string key, double seconds) in values.OrderByDescending(p => p.Value))
            csv.AppendLine($"{key};{seconds.ToString("F1", CultureInfo.InvariantCulture)}");
    }

    /// <summary>Ayırıcı karakterine ve Excel formül enjeksiyonuna karşı ad alanını temizler.</summary>
    private static string Escape(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return value.Contains(';') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    private static void Add(Dictionary<string, double> map, string key, double seconds) =>
        map[key] = map.GetValueOrDefault(key) + seconds;
}
