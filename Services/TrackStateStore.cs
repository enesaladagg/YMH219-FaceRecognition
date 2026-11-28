namespace YMH219FaceRecognition.Services;

/// <summary>Takip numarasına bağlı modül hafızası (generic). Eski kayıtları siler.</summary>
public sealed class TrackStateStore<TState> where TState : new()
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(3);
    private readonly Dictionary<int, (TState State, DateTime LastSeen)> _items = new();

    public TState Get(int trackId, DateTime now)
    {
        foreach (int stale in _items.Where(p => now - p.Value.LastSeen > Lifetime).Select(p => p.Key).ToList())
            _items.Remove(stale);

        TState state = _items.TryGetValue(trackId, out var entry) ? entry.State : new TState();
        _items[trackId] = (state, now);
        return state;
    }

    public void Clear() => _items.Clear();
}
