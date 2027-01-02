namespace StreamOverlayController;

public partial class MainWindow
{
    private void ApplyUiLanguage(string lang)
    {
        AppLocalization.SetLanguage(lang);

        if (NavHomeLabel is not null) NavHomeLabel.Text = AppLocalization.Get("nav_home");
        if (NavOverlaysLabel is not null) NavOverlaysLabel.Text = AppLocalization.Get("nav_overlays");
        if (NavCanvasLabel is not null) NavCanvasLabel.Text = AppLocalization.Get("nav_canvas");
        if (NavTtsLabel is not null) NavTtsLabel.Text = AppLocalization.Get("nav_tts");
        if (TtsMenuButton is not null) TtsMenuButton.ToolTip = AppLocalization.Get("nav_tts_tip");
        TtsViewControl?.ApplyLanguage();
        if (NavGameLabel is not null) NavGameLabel.Text = AppLocalization.Get("nav_game");
        if (GameControlMenuButton is not null) GameControlMenuButton.ToolTip = AppLocalization.Get("nav_game_tip");
        GameControlViewControl?.ApplyLanguage();
        if (NavSettingsLabel is not null) NavSettingsLabel.Text = AppLocalization.Get("nav_settings");
        if (NavLogsLabel is not null) NavLogsLabel.Text = AppLocalization.Get("nav_logs");
        if (NavExitLabel is not null) NavExitLabel.Text = AppLocalization.Get("nav_exit");

        if (ActiveChannelTitleLabel is not null) ActiveChannelTitleLabel.Text = AppLocalization.Get("home_active_channel");
        if (ConnectButton is not null) ConnectButton.Content = AppLocalization.Get("home_connect");
        if (ReconnectButton is not null) ReconnectButton.Content = AppLocalization.Get("home_reconnect");
        if (StopButton is not null) StopButton.Content = AppLocalization.Get("home_disconnect");
        if (HomeLiveEventsTitleLabel is not null) HomeLiveEventsTitleLabel.Text = AppLocalization.Get("home_live_events");

        if (StudioViewHeaderLabel is not null) StudioViewHeaderLabel.Text = AppLocalization.Get("canvas_studio_view");
        if (SourcesListHeaderLabel is not null) SourcesListHeaderLabel.Text = AppLocalization.Get("canvas_sources");
        if (AddSourceMenuBtn is not null) AddSourceMenuBtn.Content = AppLocalization.Get("canvas_add_source");
        if (ResetDesignerBtn is not null) ResetDesignerBtn.Content = AppLocalization.Get("canvas_reset");
        if (SaveDesignerBtn is not null) SaveDesignerBtn.Content = AppLocalization.Get("canvas_save");

        if (AddSourceCoinsMenuItem is not null) AddSourceCoinsMenuItem.Header = AppLocalization.Get("mod_coins_title");
        if (AddSourceLikesMenuItem is not null) AddSourceLikesMenuItem.Header = AppLocalization.Get("mod_likes_title");
        if (AddSourceAlertMenuItem is not null) AddSourceAlertMenuItem.Header = AppLocalization.Get("mod_alert_title");
        if (AddSourceFrameMenuItem is not null) AddSourceFrameMenuItem.Header = AppLocalization.Get("canvas_menu_upload_frame");

        if (InspectorRotLeftBtn is not null) InspectorRotLeftBtn.ToolTip = AppLocalization.Get("inspector_rot_left_tip");
        if (InspectorRotResetBtn is not null) InspectorRotResetBtn.ToolTip = AppLocalization.Get("inspector_rot_reset_tip");
        if (InspectorRotRightBtn is not null) InspectorRotRightBtn.ToolTip = AppLocalization.Get("inspector_rot_right_tip");
        if (InspectorLockBtn is not null) InspectorLockBtn.ToolTip = AppLocalization.Get("inspector_lock_tip");
        if (InspectorHideBtn is not null) InspectorHideBtn.ToolTip = AppLocalization.Get("inspector_hide_tip");
        if (InspectorSettingsBtnText is not null) InspectorSettingsBtnText.Text = AppLocalization.Get("inspector_settings_btn");

        if (CanvasTestLabelText is not null) CanvasTestLabelText.Text = AppLocalization.Get("canvas_test_label");
        if (CanvasTestGiftBtnText is not null) CanvasTestGiftBtnText.Text = AppLocalization.Get("canvas_test_gift");
        if (CanvasTestFollowBtnText is not null) CanvasTestFollowBtnText.Text = AppLocalization.Get("canvas_test_follow");
        if (CanvasTestLikeBtnText is not null) CanvasTestLikeBtnText.Text = AppLocalization.Get("canvas_test_like");
        if (CanvasResetTestBtn is not null) CanvasResetTestBtn.ToolTip = AppLocalization.Get("canvas_test_reset_tip");

        if (SettingsTitleText is not null) SettingsTitleText.Text = AppLocalization.Get("settings_title");
        if (TikTokAuthTitleText is not null)
            TikTokAuthTitleText.Text = AppLocalization.Get("tiktok_auth_title");

        UpdateTikTokAuthUi(!string.IsNullOrWhiteSpace(_engine.TikTokSessionId));
        if (SettingsChannelLabel is not null) SettingsChannelLabel.Text = AppLocalization.Get("settings_channel");
        if (SettingsApiKeyLabel is not null)
            SettingsApiKeyLabel.Text = AppLocalization.Get("settings_api_key");
        if (SettingsLanguageLabel is not null) SettingsLanguageLabel.Text = AppLocalization.Get("settings_lang");
        if (SettingsOverlayUrlLabel is not null) SettingsOverlayUrlLabel.Text = AppLocalization.Get("settings_url");
        if (CopyOverlayUrlButton is not null) CopyOverlayUrlButton.Content = AppLocalization.Get("settings_copy_url");
        if (SettingsAutoConnectCheckBox is not null) SettingsAutoConnectCheckBox.Content = AppLocalization.Get("settings_autoconnect");
        if (SettingsStartWithWindowsCheckBox is not null) SettingsStartWithWindowsCheckBox.Content = AppLocalization.Get("settings_autostart");
        if (SettingsStartMinimizedCheckBox is not null) SettingsStartMinimizedCheckBox.Content = AppLocalization.Get("settings_start_minimized");
        if (SaveSettingsButton is not null) SaveSettingsButton.Content = AppLocalization.Get("settings_save");
        if (ResetDefaultsButton is not null) ResetDefaultsButton.Content = AppLocalization.Get("settings_defaults");
        if (SettingsVersionText is not null) SettingsVersionText.Text = AppLocalization.Format("settings_version_label", UpdateCheckerDialog.CurrentVersionString);
        if (StudioWatcherSettingsLabel is not null) StudioWatcherSettingsLabel.Text = AppLocalization.Get("settings_studio_watcher_label");
        if (StudioAlertOutputLabel is not null) StudioAlertOutputLabel.Text = AppLocalization.Get("settings_studio_alert_output_label");
        if (SettingsDebugModeCheckBox is not null) SettingsDebugModeCheckBox.Content = AppLocalization.Get("settings_debug_mode");
        if (SettingsDebugModeDescText is not null) SettingsDebugModeDescText.Text = AppLocalization.Get("settings_debug_mode_desc");
        if (OpenLogsFolderButton is not null) OpenLogsFolderButton.Content = AppLocalization.Get("settings_open_logs_btn");
        PopulateStudioAlertOutputDevices();
        if (TestStudioAlertBtnText is not null)
        {
            TestStudioAlertBtnText.Text = _studioAlertTestTimer is { IsEnabled: true }
                ? AppLocalization.Format("settings_studio_alert_test_countdown_fmt", _studioAlertTestRemaining)
                : AppLocalization.Get("settings_studio_alert_test_btn");
        }
        if (CheckUpdatesButton is not null) CheckUpdatesButton.Content = AppLocalization.Get("settings_check_updates");

        if (ResetModalTitleText is not null) ResetModalTitleText.Text = AppLocalization.Get("reset_modal_title");
        if (ResetModalBodyText is not null) ResetModalBodyText.Text = AppLocalization.Get("reset_modal_body");
        if (ResetModalCancelBtn is not null) ResetModalCancelBtn.Content = AppLocalization.Get("btn_cancel");
        if (ResetModalConfirmBtn is not null) ResetModalConfirmBtn.Content = AppLocalization.Get("reset_modal_confirm");

        if (WinMinimizeBtn is not null) WinMinimizeBtn.ToolTip = AppLocalization.Get("win_min_tip");
        if (WinMaximizeBtn is not null) WinMaximizeBtn.ToolTip = AppLocalization.Get("win_max_tip");
        if (WinCloseTrayBtn is not null) WinCloseTrayBtn.ToolTip = AppLocalization.Get("win_hide_tray_tip");
        if (TabDebugLogButton is not null) TabDebugLogButton.Content = AppLocalization.Get("logs_tab_raw");
        if (TabConnectionLogButton is not null) TabConnectionLogButton.Content = AppLocalization.Get("logs_tab_conn");
        if (TabActivityLogButton is not null) TabActivityLogButton.Content = AppLocalization.Get("logs_tab_act");
        if (TabUiSettingsLogButton is not null) TabUiSettingsLogButton.Content = AppLocalization.Get("logs_tab_ui");
        if (ClearLogButton is not null) ClearLogButton.Content = AppLocalization.Get("logs_clear");

        OverlaysViewControl.ApplyLanguage();
        OverlaysViewControl.RefreshModuleCardButtons(_customFrameUrl);

        UpdateLiveStatusIndicator(_currentLiveState, "");
        SelectLogCategory(_activeLogCategory);
        RefreshSourcesList();
    }


    private static bool IsAnyDefaultLocalization(string? value, string key)
    {
        if (string.IsNullOrWhiteSpace(value))
            return true;

        string trimmed = value.Trim();

        if (key == "default_tpl_like" &&
            (trimmed.Equals("{totallikecount} lájk mérföldkő elérve!", StringComparison.OrdinalIgnoreCase) ||
             trimmed.Equals("{totallikecount} likes milestone reached!", StringComparison.OrdinalIgnoreCase) ||
             trimmed.Equals("{totallikecount} Likes-Meilenstein erreicht!", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return trimmed.Equals(AppLocalization.GetForLang("hu", key), StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals(AppLocalization.GetForLang("en", key), StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals(AppLocalization.GetForLang("de", key), StringComparison.OrdinalIgnoreCase);
    }

    private void SyncOverlayDefaultTextsToLanguage()
    {
        string coinsHeader = AppLocalization.Get("default_header_coins");
        string likesHeader = AppLocalization.Get("default_header_likes");

        foreach (var dict in new[] { _activeBoxes, _landscapeBoxes, _portraitBoxes })
        {
            if (dict.TryGetValue("coins", out var cBox) && IsAnyDefaultLocalization(cBox.HeaderText, "default_header_coins"))
                cBox.HeaderText = coinsHeader;

            if (dict.TryGetValue("likes", out var lBox) && IsAnyDefaultLocalization(lBox.HeaderText, "default_header_likes"))
                lBox.HeaderText = likesHeader;
        }

        if (IsAnyDefaultLocalization(_giftAlertTemplate, "default_tpl_gift"))
            _giftAlertTemplate = AppLocalization.Get("default_tpl_gift");

        if (IsAnyDefaultLocalization(_followAlertTemplate, "default_tpl_follow"))
            _followAlertTemplate = AppLocalization.Get("default_tpl_follow");

        if (IsAnyDefaultLocalization(_likeAlertTemplate, "default_tpl_like"))
            _likeAlertTemplate = AppLocalization.Get("default_tpl_like");

        OverlaysViewControl.GiftAlertTemplate = _giftAlertTemplate;
        OverlaysViewControl.FollowAlertTemplate = _followAlertTemplate;
        OverlaysViewControl.LikeAlertTemplate = _likeAlertTemplate;
    }

    private void SettingsLanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializingUi)
            return;

        string lang = (SettingsLanguageComboBox?.SelectedItem as LanguageOption)?.Code ?? "hu";
        ApplyUiLanguage(lang);
        LoadGiftCatalog();
        SyncOverlayDefaultTextsToLanguage();

        ApplyAllBoxLayoutsToCanvas();
        RefreshCanvasTestDisplay();
        RefreshSourcesList();
        NotifyLayoutChanged();

        SaveSettings();
        SaveLayout();
    }

}
