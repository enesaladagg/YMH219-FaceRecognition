using OpenCvSharp;

namespace YMH219FaceRecognition.Services;

/// <summary>Kamera açılamadığında veya görüntü kesildiğinde fırlatılır.</summary>
public sealed class CameraException : Exception
{
    public CameraException(string message) : base(message) { }
}

/// <summary>Kamera okuma döngüsünü arka plan Task'ında yürütür.</summary>
public sealed class CameraService
{
    private const int MaxFailedReads = 40;

    /// <summary>
    /// İptal edilene kadar kare okur. Kare yalnızca <paramref name="onFrame"/> süresince geçerlidir.
    /// Kamera her durumda (hata dahil) serbest bırakılır.
    /// </summary>
    public Task RunAsync(int cameraIndex, Action<Mat> onFrame, CancellationToken token) => Task.Run(async () =>
    {
        using VideoCapture capture = Open(cameraIndex);
        using var frame = new Mat();
        using var mirrored = new Mat();
        int failures = 0;

        while (!token.IsCancellationRequested)
        {
            if (!capture.Read(frame) || frame.Empty())
            {
                if (++failures >= MaxFailedReads)
                    throw new CameraException("Kameradan görüntü alınamıyor. Kamera bağlantısı kesilmiş veya başka bir uygulama (Teams, Zoom, tarayıcı) kullanıyor olabilir.");
                await Task.Delay(50, CancellationToken.None);
                continue;
            }
            failures = 0;
            Cv2.Flip(frame, mirrored, FlipMode.Y); // ayna görüntüsü
            onFrame(mirrored);
            await Task.Delay(5, CancellationToken.None);
        }
    }, CancellationToken.None);

    private static VideoCapture Open(int index)
    {
        foreach (VideoCaptureAPIs api in new[] { VideoCaptureAPIs.DSHOW, VideoCaptureAPIs.ANY })
        {
            var capture = new VideoCapture(index, api);
            if (capture.IsOpened())
            {
                capture.Set(VideoCaptureProperties.FrameWidth, 640);
                capture.Set(VideoCaptureProperties.FrameHeight, 480);
                return capture;
            }
            capture.Dispose();
        }
        throw new CameraException($"{index} numaralı kamera açılamadı. Kamera takılı mı, Windows gizlilik ayarlarında kamera izni açık mı ve başka bir uygulama kullanmıyor mu kontrol edin.");
    }
}
