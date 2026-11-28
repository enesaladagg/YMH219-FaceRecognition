using OpenCvSharp;

namespace YMH219FaceRecognition.Services;

/// <summary>Eğitim ve tanımada birebir aynı ön işlemenin kullanılmasını sağlar.</summary>
public static class FacePreprocessor
{
    public const int SampleSize = 100;

    /// <summary>Yüz bölgesini kırpıp 100x100 boyutuna getirir.</summary>
    public static Mat Crop(Mat source, Rect face)
    {
        Rect safe = face.Intersect(new Rect(0, 0, source.Width, source.Height));
        using var region = new Mat(source, safe);
        var result = new Mat();
        Cv2.Resize(region, result, new OpenCvSharp.Size(SampleSize, SampleSize));
        return result;
    }

    /// <summary>CLAHE: bölgesel kontrast eşitleme, ışık farklarını azaltır.</summary>
    public static Mat ApplyClahe(Mat gray)
    {
        using CLAHE clahe = Cv2.CreateCLAHE(2.0, new OpenCvSharp.Size(8, 8));
        var result = new Mat();
        clahe.Apply(gray, result);
        return result;
    }

    /// <summary>Yerel İkili Örüntü (LBP) haritası: her pikselin 8 komşusu 1 bayta kodlanır.</summary>
    public static Mat ComputeLbp(Mat gray)
    {
        var lbp = new Mat(gray.Rows, gray.Cols, MatType.CV_8UC1, Scalar.All(0));
        int rows = gray.Rows, cols = gray.Cols;
        (int Dy, int Dx)[] neighbours = { (-1, -1), (-1, 0), (-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1) };

        for (int y = 1; y < rows - 1; y++)
        {
            for (int x = 1; x < cols - 1; x++)
            {
                byte center = gray.At<byte>(y, x);
                int code = 0;
                for (int i = 0; i < neighbours.Length; i++)
                {
                    if (gray.At<byte>(y + neighbours[i].Dy, x + neighbours[i].Dx) >= center)
                        code |= 1 << (7 - i);
                }
                lbp.Set(y, x, (byte)code);
            }
        }
        return lbp;
    }
}
