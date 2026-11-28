using OpenCvSharp;
using YMH219FaceRecognition.Core;

namespace YMH219FaceRecognition.Services;

/// <summary>Dataset/{KisiAdi}/ klasörlerindeki yerel eğitim örneklerini yönetir.</summary>
public sealed class DatasetService
{
    /// <summary>Klasör adı olarak kullanılamayacak adları reddeder.</summary>
    public static bool IsValidName(string name, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(name))
            error = "Lütfen önce kişi adını yazın.";
        else if (name.Length > 40)
            error = "Kişi adı en fazla 40 karakter olabilir.";
        else if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.StartsWith('.') || name.EndsWith('.'))
            error = "Kişi adında \\ / : * ? \" < > | karakterleri ve baş/son nokta kullanılamaz.";
        return error.Length == 0;
    }

    public int SaveSample(string name, Mat grayFace)
    {
        string folder = Path.Combine(AppPaths.Dataset, name);
        Directory.CreateDirectory(folder);
        ImageIo.Write(Path.Combine(folder, $"{DateTime.Now:yyyyMMdd_HHmmss_fff}.png"), grayFace);
        return CountSamples(name);
    }

    public int CountSamples(string name)
    {
        string folder = Path.Combine(AppPaths.Dataset, name);
        return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.png").Length : 0;
    }

    public List<string> GetPeople() =>
        Directory.Exists(AppPaths.Dataset)
            ? Directory.GetDirectories(AppPaths.Dataset)
                .Select(d => Path.GetFileName(d)!)
                .Where(n => CountSamples(n) > 0)
                .OrderBy(n => n)
                .ToList()
            : new List<string>();

    public IEnumerable<string> GetSampleFiles(string name) =>
        Directory.GetFiles(Path.Combine(AppPaths.Dataset, name), "*.png");

    public void DeletePerson(string name)
    {
        if (!IsValidName(name, out _)) return;
        string folder = Path.Combine(AppPaths.Dataset, name);
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
