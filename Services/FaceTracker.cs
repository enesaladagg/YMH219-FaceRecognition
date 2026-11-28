using OpenCvSharp;

namespace YMH219FaceRecognition.Services;

/// <summary>Ardışık karelerdeki yüzleri merkez yakınlığına göre eşleştirip kalıcı numara verir.</summary>
public sealed class FaceTracker
{
    private sealed record Track(int Id, Rect Box, DateTime LastSeen);

    private readonly List<Track> _tracks = new();
    private int _nextId = 1;

    public int[] Assign(IReadOnlyList<Rect> boxes, DateTime now)
    {
        _tracks.RemoveAll(t => now - t.LastSeen > TimeSpan.FromSeconds(1.5));

        var ids = new int[boxes.Count];
        var used = new HashSet<int>();

        for (int i = 0; i < boxes.Count; i++)
        {
            Rect box = boxes[i];
            Track? best = _tracks
                .Where(t => !used.Contains(t.Id))
                .OrderBy(t => CenterDistance(t.Box, box))
                .FirstOrDefault();

            int id = best is not null && CenterDistance(best.Box, box) < box.Width * 0.7 ? best.Id : _nextId++;
            ids[i] = id;
            used.Add(id);
            _tracks.RemoveAll(t => t.Id == id);
            _tracks.Add(new Track(id, box, now));
        }
        return ids;
    }

    public void Clear()
    {
        _tracks.Clear();
        _nextId = 1;
    }

    private static double CenterDistance(Rect a, Rect b)
    {
        double dx = a.X + a.Width / 2.0 - (b.X + b.Width / 2.0);
        double dy = a.Y + a.Height / 2.0 - (b.Y + b.Height / 2.0);
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
