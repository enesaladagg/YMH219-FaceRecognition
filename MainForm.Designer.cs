using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.UI;

namespace YMH219FaceRecognition;

partial class MainForm
{
    private const int SideWidth = 280;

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
        SuspendLayout();

        // ---- Üst araç çubuğu ----
        toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8), BackColor = Theme.Panel };
        lblCamera = new Label { Text = "Kamera", AutoSize = true, Margin = new Padding(4, 11, 4, 0) };
        numCamera = new NumericUpDown { Maximum = 9, Width = 48, Margin = new Padding(0, 8, 10, 0), BorderStyle = BorderStyle.FixedSingle };
        btnStart = ToolButton("▶  Kamera Başlat", 150, primary: true);
        btnStop = ToolButton("■  Durdur", 100);
        btnStop.Enabled = false;
        btnOpenImage = ToolButton("Görüntü Seç", 120);
        btnSnapshot = ToolButton("Anlık Kaydet", 120);
        btnSaveFaces = ToolButton("Yüzleri Kaydet", 130);
        btnExport = ToolButton("CSV Rapor", 110);
        toolbar.Controls.AddRange(new Control[] { lblCamera, numCamera, btnStart, btnStop, btnOpenImage, btnSnapshot, btnSaveFaces, btnExport });

        // ---- Sol panel: sekme düğmeleri + sayfalar ----
        var tabs = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 8, 0, 4), WrapContents = false };
        btnTabTraining = new ModernButton { Text = "Eğitim", Size = new Size(138, 34), Primary = true };
        btnTabModules = new ModernButton { Text = "Modüller", Size = new Size(138, 34) };
        tabs.Controls.AddRange(new Control[] { btnTabTraining, btnTabModules });
        pageTraining = Page();
        pageModules = Page();
        pageModules.Visible = false;

        // ---- Eğitim sayfası: yüz tanıma ----
        lblStep1 = Step("① Kamerayı başlatın veya fotoğraf seçin");
        lblStep2 = Step("② Kişi adını yazıp örnek toplayın");
        txtName = new TextBox { Width = SideWidth, MaxLength = 40, BorderStyle = BorderStyle.FixedSingle, PlaceholderText = "Kişi adı (ör. Enes)" };
        btnCollect = SideButton("Örnek Topla", primary: true);
        prgCollect = new ProgressBar { Visible = false, Width = SideWidth, Height = 8, Maximum = Services.VisionEngine.SamplesPerSession };
        lblCollect = Hint("");
        lblStep3 = Step("③ İkinci kişi için ② adımını tekrarlayın");
        lblPeople = Hint("");
        lblStep4 = Step("④ Modeli eğitin");
        btnTrain = SideButton("Modeli Eğit", primary: true);
        btnDelete = SideButton("Adı yazılan kişiyi sil");
        lblThreshold = Hint("");
        trkThreshold = new TrackBar { Minimum = 40, Maximum = 100, Value = 75, TickFrequency = 10, Width = SideWidth };

        pageTraining.Controls.AddRange(new Control[]
        {
            Header("YÜZ TANIMA"), lblStep1, lblStep2, txtName, btnCollect, prgCollect, lblCollect,
            lblStep3, lblPeople, lblStep4, btnTrain, btnDelete, Header("TANIMA EŞİĞİ"), trkThreshold, lblThreshold
        });

        // ---- Eğitim sayfası: esneme kalibrasyonu ----
        var lblMouthHelp = Hint("Kamera açıkken önce ağzınız kapalıyken (konuşup gülümseyebilirsiniz), sonra esner gibi açıkken kaydedin.");
        btnMouthClosed = SideButton(Steps.FatigueAndFocusStep.MouthClosed);
        btnMouthOpen = SideButton(Steps.FatigueAndFocusStep.MouthOpen);
        btnMouthClosed.Tag = Steps.FatigueAndFocusStep.MouthClosed;
        btnMouthOpen.Tag = Steps.FatigueAndFocusStep.MouthOpen;
        lblMouthState = Hint("");
        btnMouthClear = SideButton("Esneme kalibrasyonunu sil");
        pageTraining.Controls.AddRange(new Control[]
        {
            Header("ESNEME KALİBRASYONU"), lblMouthHelp, btnMouthClosed, btnMouthOpen, lblMouthState, btnMouthClear
        });

        // ---- Eğitim sayfası: duruş ----
        lblPostureHelp = Hint("Kamera açıkken bir duruş seçin; 5 saniye içinde o pozisyonu alıp bekleyin. En az 2 duruş kaydedince uygulama sizin örneklerinizle karar verir.");
        btnStanding = SideButton(BodyPostureResult.Standing);
        btnSitting = SideButton(BodyPostureResult.Sitting);
        btnSlouching = SideButton(BodyPostureResult.Slouching);
        btnCrouching = SideButton(BodyPostureResult.Crouching);
        btnLying = SideButton(BodyPostureResult.Lying);
        btnStanding.Tag = BodyPostureResult.Standing;
        btnSitting.Tag = BodyPostureResult.Sitting;
        btnSlouching.Tag = BodyPostureResult.Slouching;
        btnCrouching.Tag = BodyPostureResult.Crouching;
        btnLying.Tag = BodyPostureResult.Lying;
        lblPostureState = Hint("");
        btnCalibrate = SideButton("Dik oturuşu kalibre et");
        btnPostureClear = SideButton("Duruş örneklerini sil");
        toolTip.SetToolTip(btnCalibrate, "Eğitim yapılmadığında kullanılan referans: dik oturup basın.");

        pageTraining.Controls.AddRange(new Control[]
        {
            Header("DURUŞ EĞİTİMİ"), lblPostureHelp, btnStanding, btnSitting, btnSlouching, btnCrouching,
            btnLying, lblPostureState, btnCalibrate, btnPostureClear
        });

        // ---- Modüller sayfası ----
        chkQuality = Module("1. Veri Kalitesi Denetçisi");
        chkRecognition = Module("2. LBPH Kimlik Tanıma");
        chkLiveness = Module("3. Canlılık Kontrolü");
        chkEmotion = Module("4. Duygu Analizi");
        chkHeadPose = Module("5. Bakış Yönü / Baş Açısı");
        chkPosture = Module("6. Vücut Duruşu");
        chkFatigue = Module("7. Odak / Uyuklama");
        chkDistance = Module("8. Mesafe Ölçer");
        chkGesture = Module("9. El / Kafa Jestleri");
        chkPrivacy = Module("10. Gizlilik Kalkanı");
        chkAnalytics = Module("11. Yoklama ve Analitik");
        toolTip.SetToolTip(chkGesture, "Açıkken el sallamak görüntüyü CapturedFaces klasörüne kaydeder.");
        toolTip.SetToolTip(chkPrivacy, "Tanınmayan yüzleri bulanıklaştırır.");
        pageModules.Controls.AddRange(new Control[]
        {
            Header("ANALİZ MODÜLLERİ"), chkQuality, chkRecognition, chkLiveness, chkEmotion, chkHeadPose,
            chkPosture, chkFatigue, chkDistance, chkGesture, chkPrivacy, chkAnalytics
        });

        // ---- Sağ panel ----
        rightLayout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), BackColor = Theme.Panel, ColumnCount = 1, RowCount = 5 };
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 150F));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        lvFaces = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
            HideSelection = false, ShowItemToolTips = true, BorderStyle = BorderStyle.None
        };
        lvFaces.Columns.Add("#", 35);
        lvFaces.Columns.Add("Kişi", 95);
        lvFaces.Columns.Add("% Güven", 70);
        lvFaces.Columns.Add("Durum", 260);
        inspector = new PipelineInspector { Dock = DockStyle.Fill };
        lstLog = new ListBox { Dock = DockStyle.Fill, HorizontalScrollbar = true, IntegralHeight = false, BorderStyle = BorderStyle.None };
        rightLayout.Controls.Add(Header("ALGILANAN YÜZLER"), 0, 0);
        rightLayout.Controls.Add(lvFaces, 0, 1);
        rightLayout.Controls.Add(inspector, 0, 2);
        rightLayout.Controls.Add(Header("OLAY GÜNLÜĞÜ"), 0, 3);
        rightLayout.Controls.Add(lstLog, 0, 4);

        // ---- Orta alan ve bölmeler ----
        picVideo = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Black };
        splitMain = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
        splitContent = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel2 };
        splitMain.Panel1.BackColor = Theme.Panel;
        splitMain.Panel1.Controls.Add(pageTraining);
        splitMain.Panel1.Controls.Add(pageModules);
        splitMain.Panel1.Controls.Add(tabs);
        splitMain.Panel2.Controls.Add(splitContent);
        splitContent.Panel1.Controls.Add(picVideo);
        splitContent.Panel2.Controls.Add(rightLayout);

        statusStrip = new StatusStrip { BackColor = Theme.Panel };
        lblStatus = new ToolStripStatusLabel { Text = "Hazır", Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        lblPerformance = new ToolStripStatusLabel();
        statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus, lblPerformance });

        // ---- Form ----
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
        ResumeLayout(false);
        PerformLayout();
    }

    // ---- Aynı görünümdeki kontrolleri üreten yardımcılar ----

    private static ModernButton ToolButton(string text, int width, bool primary = false) =>
        new() { Text = text, Size = new Size(width, 34), Primary = primary };

    private static ModernButton SideButton(string text, bool primary = false) =>
        new() { Text = text, Size = new Size(SideWidth, 32), Primary = primary };

    private static FlowLayoutPanel Page() => new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
        AutoScroll = true, Padding = new Padding(8, 0, 0, 8)
    };

    private static Label Header(string text) => new()
    {
        Text = text, AutoSize = true, Margin = new Padding(3, 12, 3, 6),
        ForeColor = Theme.Accent, Font = new Font("Segoe UI Semibold", 9F)
    };

    private static Label Step(string text) => new()
    {
        Text = text, AutoSize = true, MaximumSize = new Size(SideWidth, 0), Margin = new Padding(3, 8, 3, 4)
    };

    private static Label Hint(string text) => new()
    {
        Text = text, AutoSize = true, MaximumSize = new Size(SideWidth, 0), ForeColor = Theme.Muted
    };

    private static CheckBox Module(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 4, 3, 4) };

    private ToolTip toolTip = null!;
    private FlowLayoutPanel toolbar = null!, pageTraining = null!, pageModules = null!;
    private Label lblCamera = null!, lblThreshold = null!, lblCollect = null!, lblPeople = null!, lblStep1 = null!,
        lblStep2 = null!, lblStep3 = null!, lblStep4 = null!, lblPostureHelp = null!, lblPostureState = null!, lblMouthState = null!;
    private NumericUpDown numCamera = null!;
    private ModernButton btnStart = null!, btnStop = null!, btnOpenImage = null!, btnSnapshot = null!, btnSaveFaces = null!,
        btnExport = null!, btnTabTraining = null!, btnTabModules = null!, btnCollect = null!, btnTrain = null!,
        btnDelete = null!, btnStanding = null!, btnSitting = null!, btnSlouching = null!, btnCrouching = null!,
        btnLying = null!, btnCalibrate = null!, btnPostureClear = null!,
        btnMouthClosed = null!, btnMouthOpen = null!, btnMouthClear = null!;
    private CheckBox chkQuality = null!, chkRecognition = null!, chkLiveness = null!, chkEmotion = null!, chkHeadPose = null!,
        chkPosture = null!, chkFatigue = null!, chkDistance = null!, chkGesture = null!, chkPrivacy = null!, chkAnalytics = null!;
    private ProgressBar prgCollect = null!;
    private TrackBar trkThreshold = null!;
    private TextBox txtName = null!;
    private PictureBox picVideo = null!;
    private SplitContainer splitMain = null!, splitContent = null!;
    private TableLayoutPanel rightLayout = null!;
    private ListView lvFaces = null!;
    private PipelineInspector inspector = null!;
    private ListBox lstLog = null!;
    private StatusStrip statusStrip = null!;
    private ToolStripStatusLabel lblStatus = null!, lblPerformance = null!;
}
