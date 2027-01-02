using System.Windows.Navigation;

namespace StreamOverlayController.UI;

public partial class OverlaysView
{
    private async void OpenAudioPickerModal_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _activeAudioSlot = (sender as FrameworkElement)?.Tag as string ?? "gift";

            if (AudioPickerModalTitle is not null)
                AudioPickerModalTitle.Text = _activeAudioSlot switch
                {
                    "follow" => AppLocalization.Get("audio_modal_follow"),
                    "like" => AppLocalization.Get("audio_modal_like"),
                    _ => AppLocalization.Get("audio_modal_gift")
                };

            if (AudioPickerModalOverlay is not null)
                AudioPickerModalOverlay.Visibility = Visibility.Visible;

            MyInstantsSearchTextBox?.Focus();

            if (MyInstantsResultsControl?.ItemsSource is null)
                await LoadMyInstantsSoundsAsync(MyInstantsSearchTextBox?.Text ?? "");
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[Audio] {ex.Message}");
        }
    }

    private void CloseAudioPickerModal_Click(object sender, RoutedEventArgs e)
    {
        if (AudioPickerModalOverlay is not null)
            AudioPickerModalOverlay.Visibility = Visibility.Collapsed;
    }

    private void AudioPickerBackdrop_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (AudioPickerModalOverlay is not null)
            AudioPickerModalOverlay.Visibility = Visibility.Collapsed;
    }

    private void AudioPickerCard_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void MyInstantsLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            if (e.Uri is { IsAbsoluteUri: true } && e.Uri.Scheme == Uri.UriSchemeHttps)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Uri.AbsoluteUri,
                    UseShellExecute = true
                });
            }
        }
        catch
        {
        }
        e.Handled = true;
    }

    private void ApplySelectedAudioSlot(string slot, string displayName, string assetUrl)
    {
        switch (slot)
        {
            case "follow":
                if (ActiveFollowSoundNameText is not null)
                    ActiveFollowSoundNameText.Text = displayName;
                CustomFollowSoundChanged?.Invoke(assetUrl);
                break;

            case "like":
                if (ActiveLikeSoundNameText is not null)
                    ActiveLikeSoundNameText.Text = displayName;
                CustomLikeSoundChanged?.Invoke(assetUrl);
                break;

            default:
                if (ActiveAlertSoundNameText is not null)
                    ActiveAlertSoundNameText.Text = displayName;
                CustomAlertSoundChanged?.Invoke(assetUrl);
                break;
        }
    }

    private void InspectorUploadAlertSound_Click(object sender, RoutedEventArgs e)
    {
        string? pickedFile = CustomFilePickerDialog.ShowPicker(
            Window.GetWindow(this),
            AppLocalization.Get("picker_title_audio"),
            [".mp3", ".wav", ".ogg"]);

        if (string.IsNullOrWhiteSpace(pickedFile))
            return;

        try
        {
            string ext = Path.GetExtension(pickedFile).ToLowerInvariant();
            if (ext is not (".mp3" or ".wav" or ".ogg"))
            {
                LogRequested?.Invoke("[Alert] Nem támogatott hangformátum.");
                return;
            }
            if (new FileInfo(pickedFile).Length > 25L * 1024 * 1024)
            {
                LogRequested?.Invoke("[Alert] A kiválasztott hangfájl túl nagy (max. 25 MB).");
                return;
            }

            string destDir = Path.Combine(_appDataDir, "assets");
            Directory.CreateDirectory(destDir);
            string fileName = Path.GetFileName(pickedFile);
            string destFile = Path.Combine(destDir, fileName);
            File.Copy(pickedFile, destFile, overwrite: true);

            if (AudioPickerModalOverlay is not null)
                AudioPickerModalOverlay.Visibility = Visibility.Collapsed;

            ApplySelectedAudioSlot(_activeAudioSlot, fileName, "/assets/" + Uri.EscapeDataString(fileName));
            LogRequested?.Invoke(AppLocalization.Format("log_alert_sound_set", fileName));
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[Alert] {ex.Message}");
        }
    }

    private void InspectorResetAlertSound_Click(object sender, RoutedEventArgs e)
    {
        string slot = (sender as FrameworkElement)?.Tag as string ?? "gift";
        ApplySelectedAudioSlot(slot, AppLocalization.Get("sound_default"), "");
        LogRequested?.Invoke(AppLocalization.Get("log_alert_sound_reset"));
    }

    private async void MyInstantsSearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _myInstantsDebounceCts?.Cancel();
        _myInstantsDebounceCts = new CancellationTokenSource();
        var token = _myInstantsDebounceCts.Token;

        string query = MyInstantsSearchTextBox?.Text ?? "";

        try
        {
            await Task.Delay(350, token);
            await LoadMyInstantsSoundsAsync(query, token);
        }
        catch (TaskCanceledException)
        {
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[MyInstants] {ex.Message}");
        }
    }

    private async Task LoadMyInstantsSoundsAsync(string query, CancellationToken cancellationToken = default)
    {
        if (MyInstantsStatusText is not null)
        {
            MyInstantsStatusText.Text = AppLocalization.Get("myinstants_searching");
            MyInstantsStatusText.Visibility = Visibility.Visible;
        }

        try
        {
            var list = await _myInstants.SearchAsync(query, cancellationToken);

            if (MyInstantsResultsControl is not null)
                MyInstantsResultsControl.ItemsSource = list;

            if (MyInstantsStatusText is not null)
            {
                if (list.Count == 0)
                {
                    MyInstantsStatusText.Text = AppLocalization.Get("myinstants_no_results");
                    MyInstantsStatusText.Visibility = Visibility.Visible;
                }
                else
                {
                    MyInstantsStatusText.Visibility = Visibility.Collapsed;
                }
            }
        }
        catch (TaskCanceledException)
        {
        }
        catch (Exception ex)
        {
            if (MyInstantsStatusText is not null)
            {
                MyInstantsStatusText.Text = AppLocalization.Format("myinstants_error", ex.Message);
                MyInstantsStatusText.Visibility = Visibility.Visible;
            }
        }
    }

    private async void MyInstantsPreview_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is FrameworkElement fe && fe.Tag is string mp3Url && !string.IsNullOrWhiteSpace(mp3Url))
                await _myInstants.PreviewAsync(mp3Url, 0.8);
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[MyInstants] {ex.Message}");
        }
    }

    private async void MyInstantsSelect_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.Tag is not MyInstantSearchResult item)
            return;

        try
        {
            string destDir = Path.Combine(_appDataDir, "assets");
            string fileName = await _myInstants.DownloadToAssetsAsync(item, destDir);

            if (AudioPickerModalOverlay is not null)
                AudioPickerModalOverlay.Visibility = Visibility.Collapsed;

            ApplySelectedAudioSlot(_activeAudioSlot, item.Title, "/assets/" + Uri.EscapeDataString(fileName));
            LogRequested?.Invoke(AppLocalization.Format("log_alert_myinstants_set", item.Title));
        }
        catch (Exception ex)
        {
            LogRequested?.Invoke($"[Alert] {ex.Message}");
        }
    }

}
