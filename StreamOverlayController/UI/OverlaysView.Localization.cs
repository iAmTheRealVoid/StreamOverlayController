namespace StreamOverlayController.UI;

public partial class OverlaysView
{
    public void ApplyLanguage()
    {
        string urlTip = AppLocalization.Get("card_url_tooltip");
        if (CardCoinsUrlBtn is not null) CardCoinsUrlBtn.ToolTip = urlTip;
        if (CardLikesUrlBtn is not null) CardLikesUrlBtn.ToolTip = urlTip;
        if (CardAlertUrlBtn is not null) CardAlertUrlBtn.ToolTip = urlTip;
        if (CardFrameUrlBtn is not null) CardFrameUrlBtn.ToolTip = urlTip;

        if (GalleryTitleText is not null) GalleryTitleText.Text = AppLocalization.Get("gallery_title");
        if (GallerySubtitleText is not null) GallerySubtitleText.Text = AppLocalization.Get("gallery_subtitle");

        if (CardCoinsTitle is not null) CardCoinsTitle.Text = AppLocalization.Get("mod_coins_title");
        if (CardCoinsDesc is not null) CardCoinsDesc.Text = AppLocalization.Get("mod_coins_desc");
        if (CardCoinsCustomizeBtn is not null) CardCoinsCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardLikesTitle is not null) CardLikesTitle.Text = AppLocalization.Get("mod_likes_title");
        if (CardLikesDesc is not null) CardLikesDesc.Text = AppLocalization.Get("mod_likes_desc");
        if (CardLikesCustomizeBtn is not null) CardLikesCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardAlertTitle is not null) CardAlertTitle.Text = AppLocalization.Get("mod_alert_title");
        if (CardAlertDesc is not null) CardAlertDesc.Text = AppLocalization.Get("mod_alert_desc");
        if (CardAlertCustomizeBtn is not null) CardAlertCustomizeBtn.Content = AppLocalization.Get("btn_customize");

        if (CardFrameTitle is not null) CardFrameTitle.Text = AppLocalization.Get("mod_frame_title");
        if (CardFrameDesc is not null) CardFrameDesc.Text = AppLocalization.Get("mod_frame_desc");
        if (CardFrameUploadBtn is not null) CardFrameUploadBtn.Content = AppLocalization.Get("btn_upload_img");
        if (CardFrameRemoveBtn is not null) CardFrameRemoveBtn.Content = AppLocalization.Get("btn_delete");
        if (DrawerResetModuleBtn is not null) DrawerResetModuleBtn.Content = AppLocalization.Get("btn_reset");

        if (DrawerHeaderEditLabel is not null) DrawerHeaderEditLabel.Text = AppLocalization.Get("drawer_header_label");
        if (DrawerFontLabel is not null) DrawerFontLabel.Text = AppLocalization.Get("drawer_font_label");
        if (DrawerThemeLabel is not null) DrawerThemeLabel.Text = AppLocalization.Get("drawer_theme_label");
        if (DrawerPodiumColorsCheckBox is not null) DrawerPodiumColorsCheckBox.Content = AppLocalization.Get("drawer_podium_colors");

        if (AlertTplGiftLabel is not null) AlertTplGiftLabel.Text = AppLocalization.Get("alert_tpl_gift");
        if (AlertTplFollowLabel is not null) AlertTplFollowLabel.Text = AppLocalization.Get("alert_tpl_follow");
        if (AlertTplLikeLabel is not null) AlertTplLikeLabel.Text = AppLocalization.Get("alert_tpl_like");
        if (AlertPlaceholdersLabel is not null) AlertPlaceholdersLabel.Text = AppLocalization.Get("alert_placeholders");
        if (AlertTestHeaderLabel is not null) AlertTestHeaderLabel.Text = AppLocalization.Get("alert_test_header");
        if (AlertTestGiftBtnText is not null) AlertTestGiftBtnText.Text = AppLocalization.Get("alert_test_gift");
        if (AlertTestFollowBtnText is not null) AlertTestFollowBtnText.Text = AppLocalization.Get("alert_test_follow");
        if (AlertTestLikeBtnText is not null) AlertTestLikeBtnText.Text = AppLocalization.Get("alert_test_like");
        if (GiftSoundTitleLabel is not null) GiftSoundTitleLabel.Text = AppLocalization.Get("sound_gift_title");
        if (FollowSoundTitleLabel is not null) FollowSoundTitleLabel.Text = AppLocalization.Get("sound_follow_title");
        if (LikeSoundTitleLabel is not null) LikeSoundTitleLabel.Text = AppLocalization.Get("sound_like_title");
        if (DrawerVolumeLabel is not null) DrawerVolumeLabel.Text = AppLocalization.Get("drawer_volume_label");

        if (AudioUploadTitleText is not null) AudioUploadTitleText.Text = AppLocalization.Get("audio_upload_title");
        if (AudioUploadDescText is not null) AudioUploadDescText.Text = AppLocalization.Get("audio_upload_desc");
        if (AudioChooseFileBtnText is not null) AudioChooseFileBtnText.Text = AppLocalization.Get("audio_choose_file");

        RefreshCardThemeOptions();

        if (OverlayCustomizerDrawer is not null && OverlayCustomizerDrawer.Visibility == Visibility.Visible)
            OpenDrawerForModule(_activeDrawerModule);

        SyncDefaultTextsToCurrentLanguage();
        UpdateSliderReadouts();
    }

    private static bool IsAnyDefaultValue(string? current, string key)
    {
        if (string.IsNullOrWhiteSpace(current))
            return true;

        string trimmed = current.Trim();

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

    private void SyncDefaultTextsToCurrentLanguage()
    {
        bool prev = _isInitializingUi;
        _isInitializingUi = true;
        try
        {
            if (_activeBoxes.TryGetValue("coins", out var coinsBox) &&
                IsAnyDefaultValue(coinsBox.HeaderText, "default_header_coins"))
            {
                coinsBox.HeaderText = AppLocalization.Get("default_header_coins");
            }

            if (_activeBoxes.TryGetValue("likes", out var likesBox) &&
                IsAnyDefaultValue(likesBox.HeaderText, "default_header_likes"))
            {
                likesBox.HeaderText = AppLocalization.Get("default_header_likes");
            }

            if (_activeDrawerModule is "coins" or "likes" &&
                DrawerHeaderTextBox is not null &&
                _activeBoxes.TryGetValue(_activeDrawerModule, out var activeEditBox))
            {
                DrawerHeaderTextBox.Text = activeEditBox.HeaderText;
            }

            bool tplChanged = false;
            if (DrawerGiftAlertTemplateTextBox is not null &&
                IsAnyDefaultValue(DrawerGiftAlertTemplateTextBox.Text, "default_tpl_gift"))
            {
                DrawerGiftAlertTemplateTextBox.Text = AppLocalization.Get("default_tpl_gift");
                tplChanged = true;
            }

            if (DrawerFollowAlertTemplateTextBox is not null &&
                IsAnyDefaultValue(DrawerFollowAlertTemplateTextBox.Text, "default_tpl_follow"))
            {
                DrawerFollowAlertTemplateTextBox.Text = AppLocalization.Get("default_tpl_follow");
                tplChanged = true;
            }

            if (DrawerLikeAlertTemplateTextBox is not null &&
                IsAnyDefaultValue(DrawerLikeAlertTemplateTextBox.Text, "default_tpl_like"))
            {
                DrawerLikeAlertTemplateTextBox.Text = AppLocalization.Get("default_tpl_like");
                tplChanged = true;
            }

            if (tplChanged)
                AlertTemplatesChanged?.Invoke(GiftAlertTemplate, FollowAlertTemplate, LikeAlertTemplate);
        }
        finally
        {
            _isInitializingUi = prev;
        }
    }

    private void RefreshCardThemeOptions()
    {
        if (_cardThemeOptions.Count == 0)
            return;

        string? selectedId = DrawerThemeComboBox?.SelectedValue as string;
        bool prev = _isInitializingUi;
        _isInitializingUi = true;
        try
        {
            foreach (var opt in _cardThemeOptions)
            {
                opt.Name = opt.Id.ToLowerInvariant() switch
                {
                    "glass" => AppLocalization.Get("theme_glass"),
                    "neon" => AppLocalization.Get("theme_neon"),
                    "dark" => AppLocalization.Get("theme_dark"),
                    _ => AppLocalization.Get("theme_transparent")
                };
            }

            if (DrawerThemeComboBox is not null)
            {
                DrawerThemeComboBox.Items.Refresh();
                if (!string.IsNullOrEmpty(selectedId))
                    DrawerThemeComboBox.SelectedValue = selectedId;
            }
        }
        finally
        {
            _isInitializingUi = prev;
        }
    }

}
