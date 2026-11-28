using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Beklenmeyen hatalarda uygulama kapanmak yerine kullanıcıyı bilgilendirir.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => MessageBox.Show(
            "Beklenmeyen hata: " + e.Exception.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);

        VisionEngine engine;
        try
        {
            AppPaths.Initialize();
            engine = new VisionEngine();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Görüntü işleme motoru başlatılamadı. OpenCvSharp paketlerinin yüklendiğinden emin olun " +
                "(dotnet restore).\n\nAyrıntı: " + ex.Message,
                "Başlatma Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        using (engine)
        {
            Application.Run(new MainForm(engine));
        }
    }
}
