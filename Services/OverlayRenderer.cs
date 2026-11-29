using System.Drawing.Drawing2D;
using System.Drawing.Text;
using OpenCvSharp.Extensions;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

/// <summary>
/// Analiz sonuçlarını görüntüye çizer. OpenCV'nin PutText'i Türkçe karakter
/// basamadığı için GDI+ kullanılır.
/// </summary>
public static class OverlayRenderer
{
    private static readonly Color Known = Color.FromArgb(46, 204, 113);
    private static readonly Color Unknown = Color.FromArgb(231, 76, 60);
    private static readonly Color Warning = Color.FromArgb(241, 196, 15);
    private static readonly Color Info = Color.FromArgb(52, 200, 235);

    public static Bitmap Render(FrameContext context, int selectedTrackId)
    {
        Bitmap bitmap = BitmapConverter.ToBitmap(context.Display);
        using Graphics g = Graphics.FromImage(bitmap);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

        float unit = Math.Max(1f, bitmap.Width / 640f);
        using var font = new Font("Segoe UI", 12 * unit, FontStyle.Bold, GraphicsUnit.Pixel);

        if (context.Posture is not null) DrawSkeleton(g, context.Posture, unit);
        foreach (FaceAnalysisResult face in context.Faces)
            DrawFace(g, font, face, unit, face.TrackId == selectedTrackId);
        FaceAnalysisResult? selected = context.Faces.FirstOrDefault(f => f.TrackId == selectedTrackId);
        if (selected is not null)
        {
            using var small = new Font("Segoe UI", 11 * unit, FontStyle.Regular, GraphicsUnit.Pixel);
            DrawDetailPanel(g, small, selected, bitmap.Width, unit);
        }
        DrawHeader(g, font, context, unit);
        if (context.Banner is not null) DrawBanner(g, context.Banner, bitmap.Width, bitmap.Height, unit);
        return bitmap;
    }

    private static void DrawFace(Graphics g, Font font, FaceAnalysisResult face, float unit, bool selected)
    {
        Color color = face.IsKnown ? Known : Unknown;
        var box = new Rectangle(face.Box.X, face.Box.Y, face.Box.Width, face.Box.Height);
        using (var pen = new Pen(color, (selected ? 4 : 2) * unit))
            g.DrawRectangle(pen, box);

        string title = face.IsKnown
            ? $"{face.Name}  %{face.Confidence:F0} Güven{(face.IsIdentityHeld ? " (takip)" : "")}"
            : face.Distance is null ? "Bilinmeyen" : $"Bilinmeyen  %{face.Confidence:F0} Güven";
        DrawLabel(g, font, title, box.Left, box.Top - font.Height - 2, color);

        using (var eyePen = new Pen(Info, unit))
        {
            foreach (var eye in new[] { face.LeftEye, face.RightEye })
            {
                if (eye is { } p) g.DrawEllipse(eyePen, p.X - 4 * unit, p.Y - 4 * unit, 8 * unit, 8 * unit);
            }
        }

        if (face.GazeDirection is not null) DrawGazeArrow(g, face, unit);

        // Kutunun altında yalnızca kısa duygu etiketi; ayrıntılar sabit paneldedir.
        if (face.Emotion is not null) DrawLabel(g, font, face.Emotion, box.Left, box.Bottom + 2, Info);
        if (face.Liveness == LivenessState.NotVerified)
            DrawLabel(g, font, "Canlılık Doğrulanmadı (Statik Görüntü?)", box.Left, box.Bottom + font.Height + 4, Warning);
    }

    /// <summary>
    /// Seçili yüzün ayrıntıları sağ üstte, satır sayısı ve konumu hiç değişmeyen bir panelde
    /// gösterilir; değerler yenilenirken yazılar yer değiştirmez.
    /// </summary>
    private static void DrawDetailPanel(Graphics g, Font font, FaceAnalysisResult face, int width, float unit)
    {
        var rows = new List<(string Title, string Value, Color Color)>
        {
            ("Kişi", face.Name, face.IsKnown ? Known : Unknown),
            ("Canlılık", face.Liveness switch
            {
                LivenessState.Verified => "Doğrulandı",
                LivenessState.Checking => "Göz kırpın",
                LivenessState.NotVerified => "Doğrulanmadı",
                _ => "-"
            }, face.Liveness == LivenessState.Verified ? Known : Warning)
        };

        foreach (string emotion in new[] { "Mutlu", "Nötr", "Şaşkın", "Üzgün", "Sinirli", "Ciddi/Odaklı" })
        {
            // Yüzdeler 5'lik adımlarla yazılır; son hane sürekli oynamaz.
            string value = face.EmotionScores.TryGetValue(emotion, out double score)
                ? $"%{Math.Round(score / 5) * 5:F0}" : "-";
            rows.Add((emotion, value, emotion == face.Emotion ? Known : Color.White));
        }

        rows.Add(("Bakış", face.GazeDirection?.Replace(" Bakıyor", "") ?? "-", Info));
        rows.Add(("Mesafe", face.DistanceCm is double cm ? $"{Math.Round(cm / 5) * 5:F0} cm {face.DistanceNote}" : "-",
            face.DistanceNote == "İdeal" ? Known : Warning));
        rows.Add(("Odak", face.FocusScore is double focus ? $"%{Math.Round(focus / 5) * 5:F0}" : "-",
            face.FocusScore >= 60 ? Known : Warning));
        string mouth = face.IsMouthOpen is bool open ? (open ? "Açık" : "Kapalı") : $"{Math.Round(face.MouthOpenness * 20) / 20:F2}";
        rows.Add(("Ağız", mouth, face.IsYawning ? Warning : Color.White));
        rows.Add(("Uyarı", face.IsDrowsy ? "Uyuklama Uyarısı" : face.IsYawning ? "Esneme Algılandı" : "-",
            face.IsDrowsy ? Unknown : Warning));

        float line = font.Height + 2 * unit;
        float panelWidth = 215 * unit, left = width - panelWidth - 4 * unit, top = 4 * unit;
        using var background = new SolidBrush(Color.FromArgb(175, 15, 15, 20));
        g.FillRectangle(background, left, top, panelWidth, rows.Count * line + 8 * unit);

        using var muted = new SolidBrush(Color.FromArgb(180, 185, 200));
        float y = top + 4 * unit;
        foreach (var (title, value, color) in rows)
        {
            g.DrawString(title, font, muted, left + 6 * unit, y);
            using var brush = new SolidBrush(color);
            g.DrawString(value, font, brush, left + 82 * unit, y);
            y += line;
        }
    }

    private static void DrawGazeArrow(Graphics g, FaceAnalysisResult face, float unit)
    {
        var center = new PointF(face.Box.X + face.Box.Width / 2f, face.Box.Y + face.Box.Height / 2f);
        float length = face.Box.Width * 0.7f;
        var tip = new PointF(center.X + face.GazeVector.X * length, center.Y + face.GazeVector.Y * length);

        using var pen = new Pen(Warning, 3 * unit) { CustomEndCap = new AdjustableArrowCap(4, 5) };
        if (Math.Abs(tip.X - center.X) + Math.Abs(tip.Y - center.Y) > 6) g.DrawLine(pen, center, tip);
        using var brush = new SolidBrush(Warning);
        g.FillEllipse(brush, center.X - 3 * unit, center.Y - 3 * unit, 6 * unit, 6 * unit);
    }

    private static void DrawSkeleton(Graphics g, BodyPostureResult posture, float unit)
    {
        using var pen = new Pen(Color.FromArgb(180, 155, 89, 182), 3 * unit);
        foreach (var (from, to) in posture.Bones)
            g.DrawLine(pen, from.X, from.Y, to.X, to.Y);
        using var brush = new SolidBrush(Color.White);
        foreach (var joint in posture.Joints)
            g.FillEllipse(brush, joint.X - 3 * unit, joint.Y - 3 * unit, 6 * unit, 6 * unit);
    }

    private static void DrawHeader(Graphics g, Font font, FrameContext context, float unit)
    {
        float y = 4 * unit;
        void Line(string text, Color color)
        {
            DrawLabel(g, font, text, 4 * unit, y, color);
            y += font.Height + 2;
        }

        Line($"Yüz sayısı: {context.Faces.Count}", Color.White);
        if (context.Faces.Any(f => f.IsYawning)) Line("Esneme Algılandı", Warning);
        if (context.Faces.Any(f => f.IsDrowsy)) Line("Uyuklama Uyarısı", Unknown);
        if (context.Posture is not null) Line($"Duruş: {context.Posture.Label} ({context.Posture.Source})", Info);
        if (!string.IsNullOrEmpty(context.Posture?.Detail)) Line(context.Posture.Detail, Color.Silver);
        if (context.Gesture is not null) Line(context.Gesture, Warning);
    }

    private static void DrawBanner(Graphics g, string text, int width, int height, float unit)
    {
        using var font = new Font("Segoe UI", 20 * unit, FontStyle.Bold, GraphicsUnit.Pixel);
        SizeF size = g.MeasureString(text, font, width);
        var area = new RectangleF((width - size.Width) / 2, height - size.Height - 14 * unit, size.Width, size.Height);
        using var background = new SolidBrush(Color.FromArgb(215, 41, 98, 255));
        g.FillRectangle(background, RectangleF.Inflate(area, 8 * unit, 6 * unit));
        g.DrawString(text, font, Brushes.White, area);
    }

    private static void DrawLabel(Graphics g, Font font, string text, float x, float y, Color color)
    {
        SizeF size = g.MeasureString(text, font);
        x = Math.Max(0, Math.Min(x, g.VisibleClipBounds.Width - size.Width));
        y = Math.Max(0, y);
        using var background = new SolidBrush(Color.FromArgb(170, 15, 15, 20));
        g.FillRectangle(background, x, y, size.Width, size.Height);
        using var brush = new SolidBrush(color);
        g.DrawString(text, font, brush, x, y);
    }
}
