namespace YMH219FaceRecognition.Core;

/// <summary>Modüllerin ortak özelliklerini toplayan soyut temel sınıf (kalıtım).</summary>
public abstract class FaceProcessorStepBase : IFaceProcessorStep
{
    public abstract string StepName { get; }

    public bool IsEnabled { get; set; } = true;

    public abstract void Process(FrameContext context);
}
