namespace YMH219FaceRecognition.Core;

/// <summary>
/// Tak-çıkar boru hattının tek sözleşmesi. Her analiz modülü bu arayüzü uygular;
/// arayüzdeki onay kutusu yalnızca <see cref="IsEnabled"/> değerini değiştirir.
/// </summary>
public interface IFaceProcessorStep
{
    string StepName { get; }
    bool IsEnabled { get; set; }
    void Process(FrameContext context);
}

/// <summary>Kareler arasında hafıza tutan modüller kaynak değişince sıfırlanır.</summary>
public interface IResettableStep
{
    void Reset();
}
