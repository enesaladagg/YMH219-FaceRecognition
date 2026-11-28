namespace YMH219FaceRecognition;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Form { Text = "YMH219 Yüz Tanıma" });
    }
}
