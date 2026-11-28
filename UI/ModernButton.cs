using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace YMH219FaceRecognition.UI;

/// <summary>Yuvarlak köşeli, koyu temada pasifken de okunabilen düğme (Button'dan kalıtım).</summary>
public sealed class ModernButton : Button
{
    private bool _primary;
    private bool _hover;

    /// <summary>Ana eylem düğmeleri vurgu rengiyle doldurulur.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible), DefaultValue(false)]
    public bool Primary
    {
        get => _primary;
        set { _primary = value; Invalidate(); }
    }

    public ModernButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }

    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent?.BackColor ?? Theme.Panel);

        Color fill = !Enabled ? Theme.Panel
            : _primary ? (_hover ? ControlPaint.Light(Theme.Accent, 0.2f) : Theme.Accent)
            : _hover ? Theme.Hover : Theme.Control;

        int radius = Math.Max(6, LogicalToDeviceUnits(8));
        var area = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = new GraphicsPath();
        path.AddArc(area.Left, area.Top, radius, radius, 180, 90);
        path.AddArc(area.Right - radius, area.Top, radius, radius, 270, 90);
        path.AddArc(area.Right - radius, area.Bottom - radius, radius, radius, 0, 90);
        path.AddArc(area.Left, area.Bottom - radius, radius, radius, 90, 90);
        path.CloseFigure();

        using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
        using (var pen = new Pen(Focused && Enabled ? Theme.Accent : Theme.Control)) g.DrawPath(pen, path);

        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? Theme.Text : Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}
