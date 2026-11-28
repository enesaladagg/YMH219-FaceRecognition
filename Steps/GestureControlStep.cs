using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Steps;

/// <summary>Modül 9: Farneback optik akışıyla el sallama ve kafa onayı / reddi.</summary>
public sealed class GestureControlStep : FaceProcessorStepBase, IResettableStep, IDisposable
{
    private const int FlowWidth = 320;
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(1.6);
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan MessageDuration = TimeSpan.FromSeconds(2);

    /// <summary>Bir eksendeki hareketin yön değişimlerini zaman penceresinde sayar.</summary>
    private sealed class Oscillation
    {
        private readonly Queue<DateTime> _reversals = new();
        private int _direction;

        public int Add(double motion, double minimum, DateTime now)
        {
            if (Math.Abs(motion) >= minimum)
            {
                int direction = Math.Sign(motion);
                if (_direction != 0 && direction != _direction) _reversals.Enqueue(now);
                _direction = direction;
            }
            while (_reversals.Count > 0 && now - _reversals.Peek() > Window) _reversals.Dequeue();
            return _reversals.Count;
        }

        public void Clear()
        {
            _reversals.Clear();
            _direction = 0;
        }
    }

    private readonly Oscillation _wave = new();
    private readonly Oscillation _nod = new();
    private readonly Oscillation _shake = new();
    private Mat? _previous;
    private DateTime _lastGestureTime = DateTime.MinValue;
    private string? _lastGesture;

    public GestureControlStep() => IsEnabled = false;

    public override string StepName => "Hava Hareketi ve Kafa Onayı";

    public override void Process(FrameContext context)
    {
        if (!context.IsLive) return;

        double scale = (double)FlowWidth / context.Gray.Width;
        var current = new Mat();
        Cv2.Resize(context.Gray, current, new OpenCvSharp.Size(FlowWidth, (int)(context.Gray.Height * scale)));

        if (_previous is null || _previous.Size() != current.Size())
        {
            _previous?.Dispose();
            _previous = current;
            return;
        }

        using var flow = new Mat();
        Cv2.CalcOpticalFlowFarneback(_previous, current, flow, 0.5, 3, 15, 3, 5, 1.2, OpticalFlowFlags.None);
        _previous.Dispose();
        _previous = current;

        DateTime now = context.Timestamp;
        if (now - _lastGestureTime < MessageDuration) context.Gesture = _lastGesture;

        FaceAnalysisResult? face = context.PrimaryFace;
        if (face is null || now - _lastGestureTime < Cooldown) return;

        var head = new Rect((int)(face.Box.X * scale), (int)(face.Box.Y * scale),
            (int)(face.Box.Width * scale), (int)(face.Box.Height * scale));
        int sideWidth = (int)(head.Width * 1.4);
        var leftArea = new Rect(head.X - sideWidth - head.Width / 8, head.Y - head.Height / 4, sideWidth, head.Height * 3 / 2);
        var rightArea = new Rect(head.Right + head.Width / 8, head.Y - head.Height / 4, sideWidth, head.Height * 3 / 2);

        var (headX, headY, _) = MeasureMotion(flow, head, 0.8);
        var (leftX, _, leftActive) = MeasureMotion(flow, leftArea, 2.0);
        var (rightX, _, rightActive) = MeasureMotion(flow, rightArea, 2.0);
        double handX = leftActive > rightActive ? leftX : rightX;
        double handActive = Math.Max(leftActive, rightActive);

        bool headStill = Math.Abs(headX) < 1.5 && Math.Abs(headY) < 1.5;
        int waves = headStill && handActive > 0.08 ? _wave.Add(handX, 2.0, now) : _wave.Add(0, 1, now);
        int nods = _nod.Add(Math.Abs(headY) > Math.Abs(headX) * 1.3 ? headY : 0, 1.2, now);
        int shakes = _shake.Add(Math.Abs(headX) > Math.Abs(headY) * 1.3 ? headX : 0, 1.2, now);

        if (waves >= 3)
        {
            context.SnapshotRequested = true;
            Report(context, "El Sallama - Anlık Kayıt", now);
        }
        else if (nods >= 3) Report(context, "Baş Onayı (Evet)", now);
        else if (shakes >= 3) Report(context, "Reddetme (Hayır)", now);
    }

    private void Report(FrameContext context, string gesture, DateTime now)
    {
        context.Gesture = _lastGesture = gesture;
        context.Messages.Add($"Jest algılandı: {gesture}");
        _lastGestureTime = now;
        _wave.Clear();
        _nod.Clear();
        _shake.Clear();
    }

    /// <summary>Bölgedeki hareketli piksellerin ortalama vektörü ve alan oranı.</summary>
    private static (double X, double Y, double Active) MeasureMotion(Mat flow, Rect area, double minimum)
    {
        Rect safe = area.Intersect(new Rect(0, 0, flow.Width, flow.Height));
        if (safe.Width < 8 || safe.Height < 8) return (0, 0, 0);

        double sumX = 0, sumY = 0;
        int moving = 0, total = 0;
        for (int y = safe.Top; y < safe.Bottom; y += 3)
        {
            for (int x = safe.Left; x < safe.Right; x += 3)
            {
                total++;
                Vec2f v = flow.At<Vec2f>(y, x);
                if (v.Item0 * v.Item0 + v.Item1 * v.Item1 < minimum * minimum) continue;
                sumX += v.Item0;
                sumY += v.Item1;
                moving++;
            }
        }
        double active = (double)moving / total;
        return moving == 0 || active < 0.05 ? (0, 0, active) : (sumX / moving, sumY / moving, active);
    }

    public void Reset()
    {
        _previous?.Dispose();
        _previous = null;
        _lastGestureTime = DateTime.MinValue;
        _wave.Clear();
        _nod.Clear();
        _shake.Clear();
    }

    public void Dispose() => Reset();
}
