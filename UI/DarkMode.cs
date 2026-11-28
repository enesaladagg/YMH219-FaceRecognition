using System.Runtime.InteropServices;

namespace YMH219FaceRecognition.UI;

/// <summary>Başlık çubuğu, kaydırma çubukları ve liste başlığını koyu temaya uydurur.</summary>
public static class DarkMode
{
    private const int UseImmersiveDarkMode = 20;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string? appName, string? idList);

    public static void ApplyTitleBar(Form form)
    {
        int enabled = 1;
        _ = DwmSetWindowAttribute(form.Handle, UseImmersiveDarkMode, ref enabled, sizeof(int));
    }

    public static void ApplyScrollBars(Control control) =>
        control.HandleCreated += (_, _) => _ = SetWindowTheme(control.Handle, "DarkMode_Explorer", null);

    /// <summary>Liste yenilenirken yanıp sönmeyi engeller (özellik korumalı olduğundan yansıma).</summary>
    public static void EnableDoubleBuffer(Control control) =>
        typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(control, true);

    public static void StyleListHeader(ListView list)
    {
        list.OwnerDraw = true;
        list.DrawColumnHeader += (_, e) =>
        {
            using var brush = new SolidBrush(Theme.Hover);
            e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Header?.Text, list.Font, e.Bounds, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        };
        list.DrawItem += (_, e) => e.DrawDefault = true;
        list.DrawSubItem += (_, e) => e.DrawDefault = true;
    }
}
