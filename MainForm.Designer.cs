using YMH219FaceRecognition.UI;

namespace YMH219FaceRecognition;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        toolTip = new ToolTip(components);

        toolbar = new FlowLayoutPanel();
        lblCamera = new Label();
        numCamera = new NumericUpDown();
        btnStart = new Button();
        btnStop = new Button();
        btnOpenImage = new Button();
        btnSnapshot = new Button();
        btnSaveFaces = new Button();
        btnExport = new Button();
        btnCalibrate = new Button();

        splitMain = new SplitContainer();
        splitContent = new SplitContainer();

        sidebar = new FlowLayoutPanel();
        grpModules = new GroupBox();
        flowModules = new FlowLayoutPanel();
        chkQuality = new CheckBox();
        chkRecognition = new CheckBox();
        chkLiveness = new CheckBox();
        chkEmotion = new CheckBox();
        chkHeadPose = new CheckBox();
        chkPosture = new CheckBox();
        chkFatigue = new CheckBox();
        chkDistance = new CheckBox();
        chkGesture = new CheckBox();
        chkPrivacy = new CheckBox();
        chkAnalytics = new CheckBox();
        grpThreshold = new GroupBox();
        flowThreshold = new FlowLayoutPanel();
        trkThreshold = new TrackBar();
        lblThreshold = new Label();
        grpTraining = new GroupBox();
        flowTraining = new FlowLayoutPanel();
        lblName = new Label();
        txtName = new TextBox();
        btnCollect = new Button();
        btnTrain = new Button();
        btnDelete = new Button();
        lblCollect = new Label();
        lblPeople = new Label();

        picVideo = new PictureBox();
        rightLayout = new TableLayoutPanel();
        lblFaces = new Label();
        lvFaces = new ListView();
        inspector = new PipelineInspector();
        lblLog = new Label();
        lstLog = new ListBox();

        statusStrip = new StatusStrip();
        lblStatus = new ToolStripStatusLabel();
        lblPerformance = new ToolStripStatusLabel();

        ((System.ComponentModel.ISupportInitialize)numCamera).BeginInit();
        ((System.ComponentModel.ISupportInitialize)splitMain).BeginInit();
        splitMain.Panel1.SuspendLayout();
        splitMain.Panel2.SuspendLayout();
        splitMain.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)splitContent).BeginInit();
        splitContent.Panel1.SuspendLayout();
        splitContent.Panel2.SuspendLayout();
        splitContent.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)trkThreshold).BeginInit();
        ((System.ComponentModel.ISupportInitialize)picVideo).BeginInit();
        SuspendLayout();

        // Üst araç çubuğu
        toolbar.Dock = DockStyle.Top;
        toolbar.AutoSize = true;
        toolbar.Padding = new Padding(6);
        toolbar.BackColor = Theme.Panel;
        toolbar.Controls.AddRange(new Control[]
        {
            lblCamera, numCamera, btnStart, btnStop, btnOpenImage, btnSnapshot, btnSaveFaces, btnExport, btnCalibrate
        });

        lblCamera.Text = "Kamera No:";
        lblCamera.AutoSize = true;
        lblCamera.Margin = new Padding(3, 10, 3, 0);
        numCamera.Maximum = 9;
        numCamera.Width = 50;
        numCamera.Margin = new Padding(3, 7, 10, 3);
        btnStart.Text = "▶ Kamera Başlat";
        btnStop.Text = "■ Durdur";
        btnStop.Enabled = false;
        btnOpenImage.Text = "Görüntü Seç";
        btnSnapshot.Text = "Anlık Kaydet";
        btnSaveFaces.Text = "Yüzleri Kaydet";
        btnExport.Text = "CSV Rapor";
        btnCalibrate.Text = "Duruş Kalibre Et";
        foreach (Button button in new[] { btnStart, btnStop, btnOpenImage, btnSnapshot, btnSaveFaces, btnExport, btnCalibrate })
        {
            button.AutoSize = true;
            button.MinimumSize = new Size(100, 32);
        }

        // Ana bölme: sol ayarlar | içerik
        splitMain.Dock = DockStyle.Fill;
        splitMain.FixedPanel = FixedPanel.Panel1;
        splitMain.Panel1.Controls.Add(sidebar);
        splitMain.Panel2.Controls.Add(splitContent);

        // İçerik bölmesi: video | sonuçlar
        splitContent.Dock = DockStyle.Fill;
        splitContent.FixedPanel = FixedPanel.Panel2;
        splitContent.Panel1.Controls.Add(picVideo);
        splitContent.Panel2.Controls.Add(rightLayout);

        // Sol panel
        sidebar.Dock = DockStyle.Fill;
        sidebar.FlowDirection = FlowDirection.TopDown;
        sidebar.WrapContents = false;
        sidebar.AutoScroll = true;
        sidebar.Padding = new Padding(6);
        sidebar.BackColor = Theme.Panel;
        sidebar.Controls.AddRange(new Control[] { grpModules, grpThreshold, grpTraining });

        grpModules.Text = "Analiz Modülleri";
        grpModules.AutoSize = true;
        grpModules.Controls.Add(flowModules);

        flowModules.Dock = DockStyle.Fill;
        flowModules.FlowDirection = FlowDirection.TopDown;
        flowModules.WrapContents = false;
        flowModules.AutoSize = true;
        flowModules.MinimumSize = new Size(240, 0);
        flowModules.Controls.AddRange(new Control[]
        {
            chkQuality, chkRecognition, chkLiveness, chkEmotion, chkHeadPose, chkPosture,
            chkFatigue, chkDistance, chkGesture, chkPrivacy, chkAnalytics
        });

        chkQuality.Text = "1. Veri Kalitesi Denetçisi";
        chkRecognition.Text = "2. LBPH Kimlik Tanıma";
        chkLiveness.Text = "3. Canlılık Kontrolü";
        chkEmotion.Text = "4. Duygu Analizi";
        chkHeadPose.Text = "5. Bakış Yönü / Baş Açısı";
        chkPosture.Text = "6. Vücut Duruşu";
        chkFatigue.Text = "7. Odak / Uyuklama";
        chkDistance.Text = "8. Mesafe Ölçer";
        chkGesture.Text = "9. El / Kafa Jestleri";
        chkPrivacy.Text = "10. Gizlilik Kalkanı";
        chkAnalytics.Text = "11. Yoklama ve Analitik";
        foreach (CheckBox check in new[]
        {
            chkQuality, chkRecognition, chkLiveness, chkEmotion, chkHeadPose, chkPosture,
            chkFatigue, chkDistance, chkGesture, chkPrivacy, chkAnalytics
        })
        {
            check.AutoSize = true;
        }
        toolTip.SetToolTip(chkGesture, "Açıkken el sallamak görüntüyü CapturedFaces klasörüne kaydeder.");
        toolTip.SetToolTip(chkPrivacy, "Tanınmayan yüzleri bulanıklaştırır.");

        grpThreshold.Text = "Tanıma Eşiği";
        grpThreshold.AutoSize = true;
        grpThreshold.Controls.Add(flowThreshold);

        flowThreshold.Dock = DockStyle.Fill;
        flowThreshold.FlowDirection = FlowDirection.TopDown;
        flowThreshold.WrapContents = false;
        flowThreshold.AutoSize = true;
        flowThreshold.Controls.AddRange(new Control[] { trkThreshold, lblThreshold });

        trkThreshold.Minimum = 40;
        trkThreshold.Maximum = 100;
        trkThreshold.Value = 75;
        trkThreshold.TickFrequency = 10;
        trkThreshold.Width = 240;
        lblThreshold.AutoSize = true;
        lblThreshold.MaximumSize = new Size(240, 0);

        grpTraining.Text = "Eğitim (Veri Ekleme)";
        grpTraining.AutoSize = true;
        grpTraining.Controls.Add(flowTraining);

        flowTraining.Dock = DockStyle.Fill;
        flowTraining.FlowDirection = FlowDirection.TopDown;
        flowTraining.WrapContents = false;
        flowTraining.AutoSize = true;
        flowTraining.Controls.AddRange(new Control[]
        {
            lblName, txtName, btnCollect, btnTrain, btnDelete, lblCollect, lblPeople
        });

        lblName.Text = "Kişi adı:";
        lblName.AutoSize = true;
        txtName.Width = 240;
        txtName.MaxLength = 40;
        btnCollect.Text = "Örnek Topla";
        btnTrain.Text = "Modeli Eğit";
        btnDelete.Text = "Bu Kişiyi Sil";
        foreach (Button button in new[] { btnCollect, btnTrain, btnDelete })
        {
            button.Size = new Size(240, 32);
        }
        lblCollect.AutoSize = true;
        lblCollect.MaximumSize = new Size(240, 0);
        lblPeople.AutoSize = true;
        lblPeople.MaximumSize = new Size(240, 0);

        // Video
        picVideo.Dock = DockStyle.Fill;
        picVideo.SizeMode = PictureBoxSizeMode.Zoom;
        picVideo.BackColor = Color.Black;

        // Sağ panel
        rightLayout.Dock = DockStyle.Fill;
        rightLayout.Padding = new Padding(6);
        rightLayout.BackColor = Theme.Panel;
        rightLayout.ColumnCount = 1;
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rightLayout.RowCount = 5;
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        rightLayout.Controls.Add(lblFaces, 0, 0);
        rightLayout.Controls.Add(lvFaces, 0, 1);
        rightLayout.Controls.Add(inspector, 0, 2);
        rightLayout.Controls.Add(lblLog, 0, 3);
        rightLayout.Controls.Add(lstLog, 0, 4);

        lblFaces.Text = "Algılanan Yüzler (müfettiş için satır seçin)";
        lblFaces.AutoSize = true;

        lvFaces.Dock = DockStyle.Fill;
        lvFaces.View = View.Details;
        lvFaces.FullRowSelect = true;
        lvFaces.MultiSelect = false;
        lvFaces.HideSelection = false;
        lvFaces.ShowItemToolTips = true;
        lvFaces.Columns.Add("#", 35);
        lvFaces.Columns.Add("Kişi", 95);
        lvFaces.Columns.Add("% Güven", 65);
        lvFaces.Columns.Add("Durum", 260);

        inspector.Dock = DockStyle.Fill;

        lblLog.Text = "Olay Günlüğü";
        lblLog.AutoSize = true;
        lstLog.Dock = DockStyle.Fill;
        lstLog.HorizontalScrollbar = true;
        lstLog.IntegralHeight = false;

        // Durum çubuğu
        statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus, lblPerformance });
        statusStrip.BackColor = Theme.Panel;
        lblStatus.Text = "Hazır";
        lblStatus.Spring = true;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;

        // Form
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1360, 800);
        MinimumSize = new Size(1000, 600);
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "YMH219 - Yüz Algılama ve Tanıma (Tamamen Çevrimdışı)";
        Controls.Add(splitMain);
        Controls.Add(toolbar);
        Controls.Add(statusStrip);

        ((System.ComponentModel.ISupportInitialize)numCamera).EndInit();
        splitMain.Panel1.ResumeLayout(false);
        splitMain.Panel2.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)splitMain).EndInit();
        splitMain.ResumeLayout(false);
        splitContent.Panel1.ResumeLayout(false);
        splitContent.Panel2.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)splitContent).EndInit();
        splitContent.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)trkThreshold).EndInit();
        ((System.ComponentModel.ISupportInitialize)picVideo).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }

    private ToolTip toolTip = null!;
    private FlowLayoutPanel toolbar = null!, sidebar = null!, flowModules = null!, flowThreshold = null!, flowTraining = null!;
    private Label lblCamera = null!, lblThreshold = null!, lblName = null!, lblCollect = null!, lblPeople = null!, lblFaces = null!, lblLog = null!;
    private NumericUpDown numCamera = null!;
    private Button btnStart = null!, btnStop = null!, btnOpenImage = null!, btnSnapshot = null!, btnSaveFaces = null!,
        btnExport = null!, btnCalibrate = null!, btnCollect = null!, btnTrain = null!, btnDelete = null!;
    private SplitContainer splitMain = null!, splitContent = null!;
    private GroupBox grpModules = null!, grpThreshold = null!, grpTraining = null!;
    private CheckBox chkQuality = null!, chkRecognition = null!, chkLiveness = null!, chkEmotion = null!, chkHeadPose = null!,
        chkPosture = null!, chkFatigue = null!, chkDistance = null!, chkGesture = null!, chkPrivacy = null!, chkAnalytics = null!;
    private TrackBar trkThreshold = null!;
    private TextBox txtName = null!;
    private PictureBox picVideo = null!;
    private TableLayoutPanel rightLayout = null!;
    private ListView lvFaces = null!;
    private PipelineInspector inspector = null!;
    private ListBox lstLog = null!;
    private StatusStrip statusStrip = null!;
    private ToolStripStatusLabel lblStatus = null!, lblPerformance = null!;
}
