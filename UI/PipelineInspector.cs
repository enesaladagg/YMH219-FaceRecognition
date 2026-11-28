namespace YMH219FaceRecognition.UI;

/// <summary>Modül 10 (Müfettiş): seçili yüzün Ham RGB, CLAHE Gri ve LBP haritası önizlemeleri.</summary>
public sealed class PipelineInspector : UserControl
{
    private readonly PictureBox[] _boxes = new PictureBox[3];

    public PipelineInspector()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        string[] titles = { "1) Ham RGB", "2) CLAHE Gri", "3) LBP Doku" };
        for (int i = 0; i < titles.Length; i++)
        {
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / titles.Length));
            _boxes[i] = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Background };
            layout.Controls.Add(_boxes[i], i, 0);
            layout.Controls.Add(new Label
            {
                Text = titles[i], Dock = DockStyle.Fill, AutoSize = true,
                TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted
            }, i, 1);
        }
        Controls.Add(layout);
    }

    /// <summary>Bitmap'lerin sahipliğini alır; eskileri serbest bırakır.</summary>
    public void SetPreviews(Bitmap? raw, Bitmap? clahe, Bitmap? lbp)
    {
        Bitmap?[] images = { raw, clahe, lbp };
        for (int i = 0; i < _boxes.Length; i++)
        {
            Image? old = _boxes[i].Image;
            _boxes[i].Image = images[i];
            old?.Dispose();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) SetPreviews(null, null, null);
        base.Dispose(disposing);
    }
}
