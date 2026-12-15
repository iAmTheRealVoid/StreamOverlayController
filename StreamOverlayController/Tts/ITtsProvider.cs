namespace StreamOverlayController.Tts;

internal interface ITtsProvider
{
    string ProviderId { get; }
    string DisplayName { get; }
    Task<byte[]> SynthesizeMp3Async(string text, string voiceId, CancellationToken ct);
}