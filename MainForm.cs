using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;
using YMH219FaceRecognition.UI;

namespace YMH219FaceRecognition;

/// <summary>Yalnızca arayüz olaylarını yönetir; görüntü işleme VisionEngine içindedir.</summary>
public partial class MainForm : Form
{
    private const int MaxImageSide = 1600;
    private const int MaxLogLines = 300;

    private readonly VisionEngine _engine;
    private readonly CameraService _camera = new();

    private CancellationTokenSource? _cameraCancel;
    private Task? _cameraTask;
    private Mat? _stillImage;
    private int _uiBusy;
    private int _sourceGeneration;
    private bool _updatingList;
    private bool _wasCollecting;
    private bool _wasRecording;
    private long _lastTextUpdate;
    private int _peopleCount;

    public MainForm(VisionEngine engine)
    {
        _engine = engine;
        InitializeComponent();
        ApplyTheme(this);
        BindModules();
        BindPostureButtons();
        DarkMode.StyleListHeader(lvFaces);
        DarkMode.EnableDoubleBuffer(lvFaces);
        foreach (Control control in new Control[] { pageTraining, pageModules, lvFaces, lstLog })
            DarkMode.ApplyScrollBars(control);
        WireEvents();
        UpdateThresholdLabel();
        RefreshPeople();
        UpdatePostureState();
        DrainLog();
    }

    private bool IsCameraRunning => _cameraTask is { IsCompleted: false };

    // ---------------- Kurulum ----------------

    private void BindModules()
    {
        void Bind(CheckBox box, IFaceProcessorStep step)
        {
            box.Checked = step.IsEnabled;
            box.CheckedChanged += async (_, _) =>
            {
                step.IsEnabled = box.Checked;
                await ReprocessStillAsync();
            };
        }

        Bind(chkQuality, _engine.Quality);
        Bind(chkRecognition, _engine.Recognition);
        Bind(chkLiveness, _engine.Liveness);
        Bind(chkEmotion, _engine.Emotion);
        Bind(chkHeadPose, _engine.HeadPose);
        Bind(chkPosture, _engine.Posture);
        Bind(chkFatigue, _engine.Fatigue);
        Bind(chkDistance, _engine.Distance);
        Bind(chkGesture, _engine.Gesture);
        Bind(chkPrivacy, _engine.Privacy);

        chkAnalytics.Checked = _engine.Analytics.IsEnabled;
        chkAnalytics.CheckedChanged += (_, _) => _engine.Analytics.IsEnabled = chkAnalytics.Checked;
    }

    private void WireEvents()
    {
        HandleCreated += (_, _) => DarkMode.ApplyTitleBar(this);
        Load += (_, _) => ArrangeSplitters();
        btnTabTraining.Click += (_, _) => ShowPage(training: true);
        btnTabModules.Click += (_, _) => ShowPage(training: false);
        btnPostureClear.Click += (_, _) => RunSafely("Duruş örneklerini silme", ClearPostureSamples);
        btnMouthClear.Click += (_, _) => RunSafely("Esneme kalibrasyonunu silme", ClearMouthSamples);
        Shown += (_, _) => ShowStartupWarnings();
        FormClosing += OnFormClosing;

        btnStart.Click += async (_, _) => await StartCameraAsync();
        btnStop.Click += (_, _) => _cameraCancel?.Cancel();
        btnOpenImage.Click += async (_, _) => await OpenImageAsync();
        btnSnapshot.Click += (_, _) => RunSafely("Anlık kayıt", SaveSnapshot);
        btnSaveFaces.Click += (_, _) => RunSafely("Yüz kaydetme", SaveFaces);
        btnExport.Click += (_, _) => RunSafely("Rapor", ExportReport);
        btnCalibrate.Click += (_, _) =>
        {
            _engine.CalibratePosture();
            _engine.Log("Duruş kalibrasyonu: birkaç saniye dik oturun.");
            DrainLog();
        };
        btnCollect.Click += async (_, _) => await CollectSamplesAsync();
        btnTrain.Click += async (_, _) => await TrainAsync();
        btnDelete.Click += async (_, _) => await DeletePersonAsync();

        trkThreshold.ValueChanged += async (_, _) =>
        {
            _engine.Recognition.Threshold = trkThreshold.Value;
            UpdateThresholdLabel();
            await ReprocessStillAsync();
        };

        lvFaces.SelectedIndexChanged += async (_, _) =>
        {
            if (_updatingList || lvFaces.SelectedItems.Count == 0) return;
            int trackId = (int)lvFaces.SelectedItems[0].Tag!;
            if (_engine.SelectedTrackId == trackId) return;
            _engine.SelectedTrackId = trackId;
            await ReprocessStillAsync();
        };
    }

    private void ArrangeSplitters()
    {
        float scale = DeviceDpi / 96f;
        splitMain.SplitterDistance = (int)(318 * scale);
        splitContent.SplitterDistance = Math.Max(300, splitContent.Width - (int)(390 * scale));
        foreach (ColumnHeader column in lvFaces.Columns) column.Width = (int)(column.Width * scale);
    }

    private void BindPostureButtons()
    {
        foreach (ModernButton button in PostureButtons().Concat(MouthButtons()))
        {
            button.Click += (_, _) =>
            {
                string label = (string)button.Tag!;
                if (_engine.RecordingLabel is not null)
                {
                    _engine.StopRecording();
                }
                else if (!IsCameraRunning)
                {
                    Warn("Eğitim için önce kamerayı başlatın.");
                }
                else
                {
                    if (MouthButtons().Contains(button)) _engine.StartMouthRecording(label);
                    else _engine.StartPostureRecording(label);
                    _wasRecording = true;
                }
                UpdatePostureState();
                DrainLog();
            };
        }
    }

    private ModernButton[] PostureButtons() => new[] { btnStanding, btnSitting, btnSlouching, btnCrouching, btnLying };

    private ModernButton[] MouthButtons() => new[] { btnMouthClosed, btnMouthOpen };

    private void ClearMouthSamples()
    {
        _engine.ClearMouthModel();
        _engine.Log("Esneme kalibrasyonu silindi.");
        UpdatePostureState();
    }

    private void ClearPostureSamples()
    {
        if (MessageBox.Show(this, "Kaydedilen tüm duruş örnekleri silinsin mi?", "Duruş Örnekleri",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        _engine.ClearPostureModel();
        _engine.Log("Duruş örnekleri silindi.");
        UpdatePostureState();
    }

    /// <summary>Duruş düğmelerinde örnek sayısını ve sınıflandırıcının durumunu gösterir.</summary>
    private void UpdatePostureState()
    {
        string? recording = _engine.RecordingLabel;
        foreach (ModernButton button in PostureButtons().Concat(MouthButtons()))
        {
            string label = (string)button.Tag!;
            int count = (MouthButtons().Contains(button) ? _engine.MouthModel : _engine.PostureModel).Count(label);
            string text = recording == label ? $"{label}: durdur" : count > 0 ? $"✓ {label} ({count})" : label;
            if (button.Text != text) button.Text = text;
            button.Primary = recording == label;
        }
        lblMouthState.Text = _engine.MouthModel.IsTrained
            ? "✓ Esneme kalibre edildi."
            : "Kalibre edilmedi; genel eşik kullanılıyor.";
        lblMouthState.ForeColor = _engine.MouthModel.IsTrained ? Theme.Success : Theme.Muted;

        lblPostureState.Text = _engine.PostureModel.IsTrained
            ? "✓ Duruş modeli eğitildi; kararlar sizin örneklerinizden."
            : "Henüz eğitilmedi; geometrik kurallar kullanılıyor.";
        lblPostureState.ForeColor = _engine.PostureModel.IsTrained ? Theme.Success : Theme.Muted;

        if (_wasRecording && recording is null)
        {
            _wasRecording = false;
            System.Media.SystemSounds.Asterisk.Play(); // uzaktayken kaydın bittiği duyulsun
        }
    }

    /// <summary>Tamamlanan eğitim adımlarını yeşil işaretler.</summary>
    private void UpdateGuide()
    {
        void Mark(Label label, bool done) => label.ForeColor = done ? Theme.Success : Theme.Text;

        int people = _peopleCount;
        Mark(lblStep1, IsCameraRunning || _stillImage is not null);
        Mark(lblStep2, people >= 1);
        Mark(lblStep3, people >= 2);
        Mark(lblStep4, _engine.Model.IsReady);
    }

    private void ShowPage(bool training)
    {
        pageTraining.Visible = training;
        pageModules.Visible = !training;
        btnTabTraining.Primary = training;
        btnTabModules.Primary = !training;
    }

    private static void ApplyTheme(Control root)
    {
        switch (root)
        {
            case TextBox or ListBox or ListView or NumericUpDown:
                root.BackColor = Theme.Control;
                root.ForeColor = Theme.Text;
                break;
            case Form:
                root.BackColor = Theme.Background;
                root.ForeColor = Theme.Text;
                break;
            case Label or CheckBox:
                if (root.ForeColor != Theme.Muted && root.ForeColor != Theme.Accent) root.ForeColor = Theme.Text;
                break;
        }
        foreach (Control child in root.Controls) ApplyTheme(child);
    }

    private void ShowStartupWarnings()
    {
        if (_engine.StartupWarnings.Count > 0)
            Warn("Bazı dosyalar yüklenemedi; ilgili özellikler devre dışı:\n\n• " +
                 string.Join("\n• ", _engine.StartupWarnings));
    }

    // ---------------- Kamera ve görüntü ----------------

    private async Task StartCameraAsync()
    {
        if (IsCameraRunning) return;

        ClearStillImage();
        _engine.ResetTemporalState();
        int generation = ++_sourceGeneration;
        _cameraCancel = new CancellationTokenSource();
        SetCameraButtons(running: true);
        lblStatus.Text = "Kamera açılıyor...";

        try
        {
            _cameraTask = _camera.RunAsync((int)numCamera.Value,
                frame => PostSnapshot(_engine.Process(frame, isLive: true, isMirrored: true), generation),
                _cameraCancel.Token);
            await _cameraTask;
            lblStatus.Text = "Kamera durduruldu.";
        }
        catch (CameraException ex)
        {
            ReportCameraProblem(ex.Message);
        }
        catch (Exception ex)
        {
            ReportCameraProblem("Görüntü işlenirken beklenmeyen bir hata oluştu: " + ex.Message);
        }
        finally
        {
            _engine.StopCollection();
            _engine.StopRecording();
            _cameraCancel.Dispose();
            _cameraCancel = null;
            if (!IsDisposed)
            {
                SetCameraButtons(running: false);
                UpdateCollectionState();
                UpdatePostureState();
                DrainLog();
            }
        }
    }

    private void ReportCameraProblem(string message)
    {
        lblStatus.Text = "Kamera hatası.";
        _engine.Log(message);
        Warn(message);
    }

    /// <summary>Arka plan thread'inden çağrılır. Arayüz meşgulse kare atlanır (kuyruk birikmez).</summary>
    private void PostSnapshot(FrameSnapshot snapshot, int generation)
    {
        if (!IsHandleCreated || Interlocked.Exchange(ref _uiBusy, 1) == 1)
        {
            snapshot.Dispose();
            return;
        }
        BeginInvoke(() =>
        {
            try
            {
                if (generation == _sourceGeneration && !IsDisposed) ShowSnapshot(snapshot);
                else snapshot.Dispose();
            }
            finally
            {
                Interlocked.Exchange(ref _uiBusy, 0);
            }
        });
    }

    private async Task OpenImageAsync()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Görüntü Seç",
            Filter = "Görüntü dosyaları|*.jpg;*.jpeg;*.png;*.bmp;*.webp|Tüm dosyalar|*.*",
            RestoreDirectory = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        await StopCameraAsync();
        try
        {
            Mat image = ImageIo.Read(dialog.FileName);
            ShrinkIfLarge(image);
            ClearStillImage();
            _stillImage = image;
            _engine.SelectedTrackId = 0;
            await ReprocessStillAsync();
            lblStatus.Text = "Fotoğraf: " + Path.GetFileName(dialog.FileName);
            UpdateGuide();
        }
        catch (Exception ex)
        {
            Warn("Görüntü açılamadı: " + ex.Message);
        }
    }

    private static void ShrinkIfLarge(Mat image)
    {
        double scale = (double)MaxImageSide / Math.Max(image.Width, image.Height);
        if (scale < 1) Cv2.Resize(image, image, new OpenCvSharp.Size(), scale, scale, InterpolationFlags.Area);
    }

    /// <summary>Fotoğraf modunda ayar değişince sonucu yeniler.</summary>
    private async Task ReprocessStillAsync()
    {
        if (_stillImage is null || IsCameraRunning) return;

        int generation = ++_sourceGeneration;
        using Mat copy = _stillImage.Clone();
        try
        {
            FrameSnapshot snapshot = await Task.Run(() => _engine.Process(copy, isLive: false, isMirrored: false));
            if (generation == _sourceGeneration && !IsDisposed) ShowSnapshot(snapshot);
            else snapshot.Dispose();
        }
        catch (Exception ex)
        {
            Warn("Görüntü işlenemedi: " + ex.Message);
        }
    }

    private async Task StopCameraAsync()
    {
        _cameraCancel?.Cancel();
        if (_cameraTask is null) return;
        try
        {
            await _cameraTask;
        }
        catch (Exception)
        {
            // Hata StartCameraAsync içinde kullanıcıya bildirilir.
        }
    }

    private void ClearStillImage()
    {
        _stillImage?.Dispose();
        _stillImage = null;
    }

    private void SetCameraButtons(bool running)
    {
        btnStart.Enabled = !running;
        numCamera.Enabled = !running;
        btnStop.Enabled = running;
        UpdateGuide();
    }

    // ---------------- Sonuçları gösterme ----------------

    private void ShowSnapshot(FrameSnapshot snapshot)
    {
        Image? previous = picVideo.Image;
        picVideo.Image = snapshot.Image;
        previous?.Dispose();
        inspector.SetPreviews(snapshot.RawFace, snapshot.ClaheFace, snapshot.LbpFace);

        // Metinler her karede değil saniyede birkaç kez yenilenir (titreme olmaz).
        if (IsCameraRunning && Environment.TickCount64 - _lastTextUpdate < 300)
        {
            DrainLog();
            UpdateCollectionState();
            UpdatePostureState();
            return;
        }
        _lastTextUpdate = Environment.TickCount64;

        UpdateFaceList(snapshot);
        UpdateGuide();
        UpdatePostureState();

        lblPerformance.Text = snapshot.Fps > 0
            ? $"FPS: {snapshot.Fps:F1} | İşlem: {snapshot.ProcessingMs:F0} ms"
            : $"İşlem: {snapshot.ProcessingMs:F0} ms";
        if (IsCameraRunning)
            lblStatus.Text = $"Canlı yayın | Yüz: {snapshot.Faces.Count} | Duruş: {snapshot.Posture?.Label ?? "-"} | Jest: {snapshot.Gesture ?? "-"}";

        UpdateCollectionState();
        DrainLog();
    }

    private void UpdateFaceList(FrameSnapshot snapshot)
    {
        _updatingList = true;
        lvFaces.BeginUpdate();
        while (lvFaces.Items.Count > snapshot.Faces.Count) lvFaces.Items.RemoveAt(lvFaces.Items.Count - 1);
        while (lvFaces.Items.Count < snapshot.Faces.Count)
            lvFaces.Items.Add(new ListViewItem(new[] { "", "", "", "" }));

        for (int i = 0; i < snapshot.Faces.Count; i++)
        {
            FaceAnalysisResult face = snapshot.Faces[i];
            ListViewItem item = lvFaces.Items[i];
            item.Tag = face.TrackId;
            SetCell(item, 0, face.TrackId.ToString());
            SetCell(item, 1, face.Name);
            SetCell(item, 2, face.Distance is null ? "-" : $"%{face.Confidence:F0}");
            SetCell(item, 3, Describe(face));
            item.ToolTipText = Describe(face);
            item.ForeColor = face.IsKnown ? Color.LightGreen : Color.Salmon;
            item.Selected = face.TrackId == snapshot.SelectedTrackId;
        }
        lvFaces.EndUpdate();
        _updatingList = false;
    }

    private static void SetCell(ListViewItem item, int column, string text)
    {
        if (item.SubItems[column].Text != text) item.SubItems[column].Text = text;
    }

    private static string Describe(FaceAnalysisResult face)
    {
        var parts = new List<string>();
        if (face.Emotion is not null) parts.Add(string.Join(" ", face.EmotionScores.OrderByDescending(p => p.Value)
            .Take(2).Select(p => $"{p.Key} %{p.Value:F0}")));
        if (face.Liveness == LivenessState.Verified) parts.Add("Canlı");
        if (face.Liveness == LivenessState.NotVerified) parts.Add("Canlılık yok");
        if (face.GazeDirection is not null) parts.Add(face.GazeDirection);
        if (face.DistanceCm is double cm) parts.Add($"{cm:F0} cm");
        if (face.FocusScore is double focus) parts.Add($"Odak %{focus:F0}");
        if (face.IsDrowsy) parts.Add("UYUKLAMA");
        if (face.IsYawning) parts.Add("ESNEME");
        return string.Join(" · ", parts);
    }

    private void DrainLog()
    {
        while (_engine.Messages.TryDequeue(out string? message))
        {
            lstLog.Items.Insert(0, message);
            if (lstLog.Items.Count > MaxLogLines) lstLog.Items.RemoveAt(lstLog.Items.Count - 1);
        }
    }

    private void UpdateThresholdLabel()
    {
        double minimum = Steps.LbphRecognitionStep.ToConfidence(trkThreshold.Value);
        lblThreshold.Text = $"LBPH mesafe ≤ {trkThreshold.Value} (en az %{minimum:F0} güven). Sola çekmek tanımayı sıkılaştırır.";
    }

    // ---------------- Eğitim ----------------

    private async Task CollectSamplesAsync()
    {
        if (_engine.IsCollecting)
        {
            _engine.StopCollection();
            UpdateCollectionState();
            return;
        }

        string name = txtName.Text.Trim();
        if (!DatasetService.IsValidName(name, out string error))
        {
            Warn(error);
            return;
        }
        if (!IsCameraRunning && _stillImage is null)
        {
            Warn("Örnek toplamak için önce kamerayı başlatın veya bir fotoğraf seçin.");
            return;
        }

        _engine.StartCollection(name);
        _wasCollecting = true;
        UpdateCollectionState();
        await ReprocessStillAsync();
        UpdateCollectionState();
    }

    private void UpdateCollectionState()
    {
        btnCollect.Text = _engine.IsCollecting ? "Toplamayı Durdur" : "Örnek Topla";
        prgCollect.Value = _engine.IsCollecting ? Math.Min(_engine.CollectedCount, prgCollect.Maximum) : 0;
        prgCollect.Visible = _engine.IsCollecting;
        lblCollect.Text = _engine.CollectionStatus;
        if (_wasCollecting && !_engine.IsCollecting)
        {
            _wasCollecting = false;
            RefreshPeople();
        }
    }

    private async Task TrainAsync()
    {
        _engine.StopCollection();
        UpdateCollectionState();
        btnTrain.Enabled = btnDelete.Enabled = false;
        lblStatus.Text = "Model eğitiliyor...";
        try
        {
            string result = await Task.Run(() => _engine.Model.Train(_engine.Dataset));
            _engine.Log(result);
            UpdateGuide();
            lblStatus.Text = result;
            await ReprocessStillAsync();
        }
        catch (Exception ex)
        {
            lblStatus.Text = "Eğitim başarısız.";
            Warn("Model eğitilemedi: " + ex.Message);
        }
        finally
        {
            btnTrain.Enabled = btnDelete.Enabled = true;
            DrainLog();
        }
    }

    private async Task DeletePersonAsync()
    {
        string name = txtName.Text.Trim();
        if (!DatasetService.IsValidName(name, out string error))
        {
            Warn(error);
            return;
        }
        if (_engine.Dataset.CountSamples(name) == 0)
        {
            Warn($"'{name}' adında kayıtlı örnek yok.");
            return;
        }
        if (MessageBox.Show(this, $"'{name}' kişisinin tüm örnekleri kalıcı olarak silinsin mi?", "Kişiyi Sil",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        try
        {
            _engine.StopCollection();
            _engine.Dataset.DeletePerson(name);
            _engine.Log($"'{name}' silindi.");
            RefreshPeople();

            // Silinen kişi modelde kalmasın.
            if (_engine.Dataset.GetPeople().Count > 0) await TrainAsync();
            else
            {
                _engine.Model.Clear();
                UpdateGuide();
                await ReprocessStillAsync();
            }
        }
        catch (Exception ex)
        {
            Warn("Kişi silinemedi: " + ex.Message);
        }
        DrainLog();
    }

    private void RefreshPeople()
    {
        List<string> people = _engine.Dataset.GetPeople();
        _peopleCount = people.Count;
        lblPeople.Text = people.Count == 0
            ? "Kayıtlı örnek yok."
            : "Kayıtlı kişiler:\n" + string.Join("\n", people.Select(p => $"• {p} ({_engine.Dataset.CountSamples(p)} örnek)"));
    }

    // ---------------- Kayıt ve rapor ----------------

    private void SaveSnapshot()
    {
        string? path = _engine.SaveSnapshot();
        if (path is null) Warn("Kaydedilecek görüntü yok.");
        else _engine.Log("Kare kaydedildi: " + path);
    }

    private void SaveFaces()
    {
        int count = _engine.SaveFaces();
        if (count == 0) Warn("Kaydedilecek yüz yok.");
        else _engine.Log($"{count} yüz CapturedFaces klasörüne kaydedildi.");
    }

    private void ExportReport()
    {
        string path = _engine.Analytics.ExportCsv();
        _engine.Log("Rapor oluşturuldu: " + path);
        MessageBox.Show(this, "Rapor oluşturuldu:\n" + path, "CSV Rapor", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RunSafely(string operation, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Warn($"{operation} başarısız: {ex.Message}");
        }
        DrainLog();
    }

    private void Warn(string message)
    {
        if (!IsDisposed)
            MessageBox.Show(this, message, "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private async void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (IsCameraRunning)
        {
            // Kamera döngüsü bitmeden formu ve motoru yok etme.
            e.Cancel = true;
            await StopCameraAsync();
            BeginInvoke(Close);
            return;
        }
        _sourceGeneration++;
        ClearStillImage();
        picVideo.Image?.Dispose();
        picVideo.Image = null;
    }
}
