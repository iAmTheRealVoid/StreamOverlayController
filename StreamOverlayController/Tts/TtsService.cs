namespace StreamOverlayController;

internal sealed class TtsService : IDisposable
{
    private sealed record TtsQueueItem(string User, string UserId, string Text, string SpokenText, bool IsTest);

    private readonly EdgeNeuralTtsProvider _provider = new();
    private readonly ConcurrentQueue<TtsQueueItem> _queue = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _workerTask;

    private readonly string _appDataDir;
    private readonly Action<string> _log;
    private readonly Func<DateTime> _getLastOnlineAtUtc;
    private readonly Func<bool> _hasConnectedOverlayClients;
    private readonly Action<object> _broadcastJson;

    private bool _enabled = true;
    private string _voice = "hu-HU-TamasNeural";
    private double _volume = 0.90;
    private double _rate = 1.0;
    private int _pitchHz = 0;

    private string _lastSpeakerKey = "";
    private DateTime _lastSpokenAtUtc = DateTime.MinValue;
    private bool _disposed;

    public TtsService(
        string appDataDir,
        Action<string> log,
        Func<DateTime> getLastOnlineAtUtc,
        Func<bool> hasConnectedOverlayClients,
        Action<object> broadcastJson)
    {
        _appDataDir = appDataDir;
        _log = log;
        _getLastOnlineAtUtc = getLastOnlineAtUtc;
        _hasConnectedOverlayClients = hasConnectedOverlayClients;
        _broadcastJson = broadcastJson;

        _workerTask = Task.Run(() => WorkerLoopAsync(_cts.Token));
    }

    public void UpdateSettings(bool enabled, string voice, double volume, double? rate = null, int? pitchHz = null)
    {
        _enabled = enabled;
        if (!string.IsNullOrWhiteSpace(voice))
            _voice = voice.Trim();
        _volume = Math.Clamp(volume, 0.0, 1.0);
        if (rate.HasValue)
            _rate = Math.Clamp(rate.Value, 0.5, 2.0);
        if (pitchHz.HasValue)
            _pitchHz = Math.Clamp(pitchHz.Value, -20, 20);
    }

    public void EnqueueChat(string username, string message, string userId = "", bool isTest = false)
    {
        var result = TtsTextProcessor.BuildSpeech(
            username,
            message,
            userId,
            _lastSpeakerKey,
            _lastSpokenAtUtc,
            out bool updateSpeakerState);

        if (result is null)
            return;

        if (updateSpeakerState)
        {
            _lastSpeakerKey = result.Value.SpeakerKey;
            _lastSpokenAtUtc = DateTime.UtcNow;
        }

        // Reconnect burst védelem: online után 3 másodpercig max. 2 üzenet marad a sorban
        bool isReconnectBurst = (DateTime.UtcNow - _getLastOnlineAtUtc()) < TimeSpan.FromSeconds(3);
        int maxQueue = isReconnectBurst ? 2 : 25;

        while (_queue.Count >= maxQueue)
        {
            _queue.TryDequeue(out _);
        }

        _queue.Enqueue(new TtsQueueItem(
            result.Value.CleanUser,
            userId?.Trim() ?? "",
            result.Value.CleanText,
            result.Value.FinalSpeech,
            isTest));

        _signal.Release();
    }

    private async Task WorkerLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await _signal.WaitAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            while (_queue.TryDequeue(out var item))
            {
                if (ct.IsCancellationRequested || !_enabled)
                    continue;

                try
                {
                    byte[] mp3Bytes = await _provider.SynthesizeMp3Async(
                        item.SpokenText,
                        _voice,
                        _rate,
                        _pitchHz,
                        ct);

                    if (mp3Bytes is null || mp3Bytes.Length == 0)
                    {
                        _log(AppLocalization.Format("log_tts_synth_fail", item.User));
                        continue;
                    }

                    string fileName = $"tts_{Guid.NewGuid():N}.mp3";
                    string filePath = Path.Combine(_appDataDir, fileName);
                    await File.WriteAllBytesAsync(filePath, mp3Bytes, ct);

                    if (!item.IsTest)
                    {
                        _log(AppLocalization.Format("log_tts_spoken", item.User, item.Text));
                    }

                    _broadcastJson(new
                    {
                        type = "tts",
                        user = item.User,
                        text = item.Text,
                        audioUrl = "/" + fileName,
                        volume = _volume
                    });

                    if (!_hasConnectedOverlayClients() && _volume > 0.001)
                    {
                        try
                        {
                            await LocalSoundPlayer.PlayMp3BytesAsync(mp3Bytes, _volume, ct).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            if (ct.IsCancellationRequested)
                                break;
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _log(AppLocalization.Format("log_tts_error", ex.Message));
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        try
        {
            _cts.Cancel();
            _signal.Release();
            _workerTask.Wait(TimeSpan.FromSeconds(1));
            _cts.Dispose();
            _signal.Dispose();
        }
        catch
        {
        }
    }
}