using NAudio.Wave;

namespace StreamOverlayController.Audio;

internal static class LocalSoundPlayer
{
    private static readonly SemaphoreSlim PlaybackLock = new(1, 1);

    internal static async Task PlayMp3BytesAsync(byte[] mp3Bytes, double volume, CancellationToken ct)
    {
        if (mp3Bytes is null || mp3Bytes.Length == 0 || ct.IsCancellationRequested)
            return;

        double clampedVol = Math.Clamp(volume, 0.0, 1.0);
        if (clampedVol <= 0.001)
            return;

        bool locked = false;
        try
        {
            await PlaybackLock.WaitAsync(ct);
            locked = true;

            if (ct.IsCancellationRequested)
                return;

            await Task.Run(() =>
            {
                using var ms = new MemoryStream(mp3Bytes);
                using var reader = new Mp3FileReader(ms);
                using var waveOut = new WaveOutEvent { Volume = (float)clampedVol };
                using var doneEvent = new ManualResetEventSlim(false);

                waveOut.PlaybackStopped += (_, _) => doneEvent.Set();
                waveOut.Init(reader);
                waveOut.Play();

                while (!doneEvent.IsSet && !ct.IsCancellationRequested)
                {
                    doneEvent.Wait(50);
                }

                if (ct.IsCancellationRequested)
                {
                    waveOut.Stop();
                }
            }, ct);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
        finally
        {
            if (locked)
                PlaybackLock.Release();
        }
    }

    internal static async Task PlayAudioFileAsync(string filePath, double volume, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || ct.IsCancellationRequested)
            return;

        double clampedVol = Math.Clamp(volume, 0.0, 1.0);
        if (clampedVol <= 0.001)
            return;

        bool locked = false;
        try
        {
            await PlaybackLock.WaitAsync(ct);
            locked = true;

            if (ct.IsCancellationRequested)
                return;

            await Task.Run(() =>
            {
                using var reader = new AudioFileReader(filePath) { Volume = (float)clampedVol };
                using var waveOut = new WaveOutEvent();
                using var doneEvent = new ManualResetEventSlim(false);

                waveOut.PlaybackStopped += (_, _) => doneEvent.Set();
                waveOut.Init(reader);
                waveOut.Play();

                while (!doneEvent.IsSet && !ct.IsCancellationRequested)
                {
                    doneEvent.Wait(50);
                }

                if (ct.IsCancellationRequested)
                {
                    waveOut.Stop();
                }
            }, ct);
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
        }
        finally
        {
            if (locked)
                PlaybackLock.Release();
        }
    }
}