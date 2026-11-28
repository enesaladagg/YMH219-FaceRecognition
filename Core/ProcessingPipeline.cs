namespace YMH219FaceRecognition.Core;

/// <summary>
/// Etkin modülleri sırayla çalıştırır. Bir modül hata verirse diğerleri
/// çalışmaya devam eder ve hata kullanıcıya mesaj olarak iletilir.
/// </summary>
public sealed class ProcessingPipeline
{
    private readonly List<IFaceProcessorStep> _steps = new();

    public IReadOnlyList<IFaceProcessorStep> Steps => _steps;

    public T Add<T>(T step) where T : IFaceProcessorStep
    {
        _steps.Add(step);
        return step;
    }

    public void Run(FrameContext context)
    {
        foreach (IFaceProcessorStep step in _steps)
        {
            if (!step.IsEnabled) continue;
            try
            {
                step.Process(context);
            }
            catch (Exception ex)
            {
                context.Messages.Add($"{step.StepName} modülü hata verdi: {ex.Message}");
            }
        }
    }

    public void Reset()
    {
        foreach (IResettableStep step in _steps.OfType<IResettableStep>())
            step.Reset();
    }
}
