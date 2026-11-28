using OpenCvSharp;

namespace YMH219FaceRecognition.Services;

/// <summary>
/// Türkçe karakterli yollarda da çalışan görüntü okuma / yazma.
/// Cv2.ImRead yerine baytlar .NET ile okunup bellekte çözülür.
/// </summary>
public static class ImageIo
{
    public static Mat Read(string path, ImreadModes mode = ImreadModes.Color)
    {
        byte[] bytes = File.ReadAllBytes(path);
        Mat image = Cv2.ImDecode(bytes, mode);
        if (image.Empty())
        {
            image.Dispose();
            throw new InvalidDataException("Dosya geçerli bir görüntü değil: " + Path.GetFileName(path));
        }
        return image;
    }

    public static void Write(string path, Mat image)
    {
        Cv2.ImEncode(Path.GetExtension(path), image, out byte[] bytes);
        File.WriteAllBytes(path, bytes);
    }
}
