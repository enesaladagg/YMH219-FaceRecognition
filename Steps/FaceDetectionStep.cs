using OpenCvSharp;
using YMH219FaceRecognition.Core;
using YMH219FaceRecognition.Services;

namespace YMH219FaceRecognition.Steps;

/// <summary>Haar Cascade ile çoklu yüz algılar, takip numarası verir ve öznitelik çıkarır.</summary>
public sealed class FaceDetectionStep : FaceProcessorStepBase, IResettableStep, IDisposable
{
    private readonly CascadeClassifier? _cascade;
    private readonly FaceTracker _tracker = new();
    private readonly FacialFeatureExtractor _features;

    public FaceDetectionStep(ICollection<string> warnings)
    {
        _cascade = CascadeLoader.TryLoad(AppPaths.FaceCascade, warnings);
        _features = new FacialFeatureExtractor(warnings);
    }

    public override string StepName => "Çoklu Yüz Algılama";

    public override void Process(FrameContext context)
    {
        if (_cascade is null)
        {
            context.Messages.Add("Yüz cascade dosyası eksik; yüz algılama yapılamıyor.");
            return;
        }

        using var equalized = new Mat();
        Cv2.EqualizeHist(context.Gray, equalized);

        // Canlı akışta küçük yüzleri atlamak hız kazandırır; fotoğrafta daha hassas aranır.
        int minSize = context.IsLive ? 70 : 40;
        Rect[] boxes = _cascade.DetectMultiScale(equalized, 1.1, 5, HaarDetectionTypes.ScaleImage,
            new OpenCvSharp.Size(minSize, minSize));
        boxes = boxes.OrderBy(b => b.X).ToArray();
        int[] ids = _tracker.Assign(boxes, context.Timestamp);

        for (int i = 0; i < boxes.Length; i++)
        {
            var face = new FaceAnalysisResult { TrackId = ids[i], Box = boxes[i] };
            _features.Extract(context.Gray, face, context.Timestamp);
            context.Faces.Add(face);
        }
    }

    public void Reset()
    {
        _tracker.Clear();
        _features.Reset();
    }

    public void Dispose()
    {
        _cascade?.Dispose();
        _features.Dispose();
    }
}
