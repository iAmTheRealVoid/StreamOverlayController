namespace StreamOverlayController.UI;

public partial class OverlaysView
{
    private void UpdateDrawerLivePreview()
    {
        if (!_activeBoxes.TryGetValue(_activeDrawerModule, out var box))
            return;

        var headerBrush = UiHelpers.ParseBrushOrDefault(box.ColorHex, WpfColor.FromRgb(245, 158, 11));
        var userBrush = UiHelpers.ParseBrushOrDefault(box.UserColorHex, WpfColor.FromRgb(248, 250, 252));
        var valBrush = UiHelpers.ParseBrushOrDefault(box.ValueColorHex, WpfColor.FromRgb(245, 158, 11));

        if (_activeDrawerModule is "coins" or "likes")
        {
            bool isCoins = _activeDrawerModule == "coins";
            ApplyCardThemeToBorder(DrawerLeaderboardPreviewBox, box.CardTheme);

            string fallbackTitle = isCoins
                ? AppLocalization.Get("default_header_coins")
                : AppLocalization.Get("default_header_likes");
            DrawerPreviewHeader.Text = string.IsNullOrWhiteSpace(box.HeaderText) ? fallbackTitle : box.HeaderText;
            DrawerPreviewHeader.Foreground = headerBrush;

            string pPrefix = isCoins
                ? AppLocalization.Get("test_gifter_name")
                : AppLocalization.Get("test_liker_name");
            DrawerPreviewUser1.Text = $"{pPrefix}1";
            DrawerPreviewUser2.Text = $"{pPrefix}2";
            DrawerPreviewUser3.Text = $"{pPrefix}3";

            DrawerPreviewUser1.Foreground = userBrush;
            DrawerPreviewUser2.Foreground = userBrush;
            DrawerPreviewUser3.Foreground = userBrush;

            ApplyRankBadgeStyle(DrawerPreviewRank1, 1, box.UsePodiumColors, userBrush);
            ApplyRankBadgeStyle(DrawerPreviewRank2, 2, box.UsePodiumColors, userBrush);
            ApplyRankBadgeStyle(DrawerPreviewRank3, 3, box.UsePodiumColors, userBrush);

            DrawerPreviewScore1.Text = isCoins ? "250 " : "1.2k ";
            DrawerPreviewScore2.Text = isCoins ? "120 " : "640 ";
            DrawerPreviewScore3.Text = isCoins ? "50 " : "310 ";
            DrawerPreviewScore1.Foreground = valBrush;
            DrawerPreviewScore2.Foreground = valBrush;
            DrawerPreviewScore3.Foreground = valBrush;

            DrawerPreviewCoin1.Visibility = isCoins ? Visibility.Visible : Visibility.Collapsed;
            DrawerPreviewCoin2.Visibility = isCoins ? Visibility.Visible : Visibility.Collapsed;
            DrawerPreviewCoin3.Visibility = isCoins ? Visibility.Visible : Visibility.Collapsed;

            DrawerPreviewHeart1.Visibility = isCoins ? Visibility.Collapsed : Visibility.Visible;
            DrawerPreviewHeart2.Visibility = isCoins ? Visibility.Collapsed : Visibility.Visible;
            DrawerPreviewHeart3.Visibility = isCoins ? Visibility.Collapsed : Visibility.Visible;

            UiHelpers.ApplyFontFamily(DrawerLeaderboardPreviewBox, box.FontFamily);
        }
        else if (_activeDrawerModule == "alert")
        {
            ApplyCardThemeToBorder(DrawerAlertPreviewBox, box.CardTheme);
            RenderAlertTemplatePreview();
            UiHelpers.ApplyFontFamily(DrawerAlertPreviewBox, box.FontFamily);
        }
    }

    private void RenderAlertTemplatePreview(GiftCatalogEntry? overrideGift = null)
    {
        if (DrawerAlertPreviewTokensPanel is null || !_activeBoxes.TryGetValue("alert", out var box))
            return;

        var nameBrush = UiHelpers.ParseBrushOrDefault(box.ColorHex, WpfColor.FromRgb(56, 189, 248));
        var bodyBrush = UiHelpers.ParseBrushOrDefault(box.UserColorHex, WpfColor.FromRgb(248, 250, 252));
        var valBrush = UiHelpers.ParseBrushOrDefault(box.ValueColorHex, WpfColor.FromRgb(245, 158, 11));

        string viewer = AppLocalization.Get("test_viewer_name");
        string follower = AppLocalization.Get("test_follower_name");
        var sampleGift = overrideGift
            ?? _giftCatalog.FirstOrDefault(g =>
                g.Name.Equals("Rózsa", StringComparison.OrdinalIgnoreCase) ||
                g.Name.Equals("Rose", StringComparison.OrdinalIgnoreCase))
            ?? _giftCatalog.FirstOrDefault();

        string giftName = sampleGift?.Name ?? AppLocalization.Get("default_gift_name");
        string mode = _activeAlertPreviewMode;
        string templateText;
        string activeName;

        if (mode == "follow")
        {
            templateText = FollowAlertTemplate;
            activeName = follower;
            if (DrawerAlertMainImg is not null && _followPreviewBitmap is not null)
                DrawerAlertMainImg.Source = _followPreviewBitmap;
        }
        else if (mode == "like")
        {
            templateText = LikeAlertTemplate;
            activeName = viewer;
            if (DrawerAlertMainImg is not null && _likePreviewBitmap is not null)
                DrawerAlertMainImg.Source = _likePreviewBitmap;
        }
        else
        {
            templateText = GiftAlertTemplate;
            activeName = viewer;
            if (DrawerAlertMainImg is not null && _giftBoxPreviewBitmap is not null)
                DrawerAlertMainImg.Source = _giftBoxPreviewBitmap;
        }

        string tokenized = templateText
            .Replace("{username}", $"[[USER:{activeName}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{nickname}", $"[[USER:{activeName}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{repeatcount}", "[[VAL:5]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{coins}", $"[[VAL:{(sampleGift?.Coins ?? 5).ToString(CultureInfo.InvariantCulture)}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{likecount}", "[[VAL:100]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{totallikecount}", "[[VAL:1 000]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{giftname}", $"[[VAL:{giftName}]]", StringComparison.OrdinalIgnoreCase)
            .Replace("{gift}", "[[GIFTICON]]", StringComparison.OrdinalIgnoreCase);

        DrawerAlertPreviewTokensPanel.Children.Clear();

        foreach (string part in AlertTokenRegex.Split(tokenized))
        {
            if (string.IsNullOrEmpty(part))
                continue;

            if (part.StartsWith("[[USER:", StringComparison.Ordinal))
            {
                DrawerAlertPreviewTokensPanel.Children.Add(new TextBlock
                {
                    Text = part[7..^2],
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = nameBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else if (part.StartsWith("[[VAL:", StringComparison.Ordinal))
            {
                DrawerAlertPreviewTokensPanel.Children.Add(new TextBlock
                {
                    Text = part[6..^2],
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = valBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else if (part == "[[GIFTICON]]")
            {
                if (mode == "gift" && sampleGift?.PreviewImage is not null)
                {
                    DrawerAlertPreviewTokensPanel.Children.Add(new WpfImage
                    {
                        Source = sampleGift.PreviewImage,
                        Width = 24,
                        Height = 24,
                        Margin = new Thickness(3, 0, 3, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
            }
            else
            {
                DrawerAlertPreviewTokensPanel.Children.Add(new TextBlock
                {
                    Text = part,
                    FontWeight = FontWeights.Bold,
                    FontSize = 14,
                    Foreground = bodyBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
        }
    }

    private static void ApplyRankBadgeStyle(FrameworkElement? rankElement, int rank, bool usePodiumColors, WpfBrush fallbackTextBrush)
    {
        if (rankElement is null)
            return;

        if (usePodiumColors && rank is >= 1 and <= 3)
        {
            WpfBrush bgBrush = rank switch
            {
                1 => new SolidColorBrush(WpfColor.FromRgb(250, 204, 21)),
                2 => new SolidColorBrush(WpfColor.FromRgb(203, 213, 225)),
                _ => new SolidColorBrush(WpfColor.FromRgb(217, 119, 6))
            };
            WpfBrush fgBrush = new SolidColorBrush(WpfColor.FromRgb(9, 13, 22));

            if (rankElement is Border b)
            {
                b.Background = bgBrush;
                b.BorderBrush = WpfBrushes.Transparent;
                b.BorderThickness = new Thickness(0);
                if (b.Child is TextBlock tb)
                    tb.Foreground = fgBrush;
            }
            else if (rankElement is TextBlock tb)
            {
                tb.Background = bgBrush;
                tb.Foreground = fgBrush;
            }
        }
        else
        {
            if (rankElement is Border b)
            {
                b.Background = WpfBrushes.Transparent;
                b.BorderBrush = WpfBrushes.Transparent;
                b.BorderThickness = new Thickness(0);
                if (b.Child is TextBlock tb)
                    tb.Foreground = fallbackTextBrush;
            }
            else if (rankElement is TextBlock tb)
            {
                tb.Background = WpfBrushes.Transparent;
                tb.Foreground = fallbackTextBrush;
            }
        }
    }


    internal static void ApplyCardThemeToBorder(Border border, string? theme)
    {
        switch ((theme ?? "transparent").ToLowerInvariant())
        {
            case "glass":
                border.Background = new SolidColorBrush(WpfColor.FromArgb(180, 15, 23, 42));
                border.BorderBrush = new SolidColorBrush(WpfColor.FromArgb(90, 255, 255, 255));
                border.BorderThickness = new Thickness(1);
                break;
            case "neon":
                border.Background = new SolidColorBrush(WpfColor.FromArgb(215, 7, 12, 28));
                border.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(56, 189, 248));
                border.BorderThickness = new Thickness(1.6);
                break;
            case "dark":
                border.Background = new SolidColorBrush(WpfColor.FromArgb(240, 9, 13, 22));
                border.BorderBrush = new SolidColorBrush(WpfColor.FromRgb(51, 65, 85));
                border.BorderThickness = new Thickness(1);
                break;
            default:
                border.Background = WpfBrushes.Transparent;
                border.BorderBrush = WpfBrushes.Transparent;
                border.BorderThickness = new Thickness(0);
                break;
        }
    }
}
