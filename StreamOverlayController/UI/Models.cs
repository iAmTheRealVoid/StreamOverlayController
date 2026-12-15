namespace StreamOverlayController;

public enum LiveState
{
    Offline,
    Waiting,
    Live
}

internal enum LogCategory
{
    Connection,
    Activity,
    Tts,
    UiSettings
}

internal sealed class TtsVoiceOption
{
    public string VoiceId { get; set; } = "hu-HU-TamasNeural";
    public string DisplayName { get; set; } = "";
    public string LanguageCode { get; set; } = "hu-HU";
}

internal sealed class LanguageOption
{
    public string Code { get; set; } = "hu";
    public string DisplayName { get; set; } = "";
}

internal sealed class CardThemeOption
{
    public string Id { get; set; } = "transparent";
    public string Name { get; set; } = "";
}

internal sealed class GiftCatalogEntry
{
    public string Name { get; set; } = "";
    public string FullImagePath { get; set; } = "";
    public string WebImageUrl { get; set; } = "";
    public int Coins { get; set; } = 1;
    public BitmapImage? PreviewImage { get; set; }
}

internal sealed class ChatCommandItem
{
    public string Trigger { get; set; } = "";
    public string ResponseText { get; set; } = "";
    public string SoundFile { get; set; } = "";
    public int CooldownSeconds { get; set; } = 15;
}

internal sealed class SourceLayerViewModel
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public int ZIndex { get; set; }
    public bool IsVisible { get; set; }
    public bool IsLocked { get; set; }
    public bool IsSelected { get; set; }
    public bool IsDragPlaceholder { get; set; }

    public Visibility NormalContentVisibility => IsDragPlaceholder ? Visibility.Hidden : Visibility.Visible;

    public DrawingImage ColorfulTypeIcon => Key switch
    {
        "coins" => BuildGiftIcon(),
        "likes" => BuildHeartIcon(),
        "frame" => BuildFrameIcon(),
        _ => BuildBellIcon()
    };

    private static DrawingImage BuildGiftIcon()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 158, 11)), null,
            Geometry.Parse("M3,9 H21 V21 A2,2 0 0,1 19,23 H5 A2,2 0 0,1 3,21 Z")));
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(System.Windows.Media.Color.FromRgb(251, 191, 36)), null,
            Geometry.Parse("M2,6 H22 V10 H2 Z")));
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(System.Windows.Media.Color.FromRgb(239, 68, 68)), null,
            Geometry.Parse("M10.5,6 H13.5 V23 H10.5 Z M12,6 C9,6 6,4 7.5,2 C9,0.5 11.5,3 12,6 Z M12,6 C15,6 18,4 16.5,2 C15,0.5 12.5,3 12,6 Z")));
        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }

    private static DrawingImage BuildHeartIcon()
    {
        var group = new DrawingGroup();
        var grad = new LinearGradientBrush(
            System.Windows.Media.Color.FromRgb(251, 113, 133),
            System.Windows.Media.Color.FromRgb(225, 29, 72),
            45);
        group.Children.Add(new GeometryDrawing(
            grad, null,
            Geometry.Parse("M12,21.35 L10.55,20.03 C5.4,15.36 2,12.27 2,8.5 C2,5.41 4.42,3 7.5,3 C9.24,3 10.91,3.81 12,5.08 C13.09,3.81 14.76,3 16.5,3 C19.58,3 22,5.41 22,8.5 C22,12.27 18.6,15.36 13.45,20.03 Z")));
        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }

    private static DrawingImage BuildFrameIcon()
    {
        var group = new DrawingGroup();
        var grad = new LinearGradientBrush(
            System.Windows.Media.Color.FromRgb(192, 132, 252),
            System.Windows.Media.Color.FromRgb(126, 34, 206),
            45);
        group.Children.Add(new GeometryDrawing(
            grad, null,
            Geometry.Parse("M3,5 A2,2 0 0,1 5,3 H19 A2,2 0 0,1 21,5 V19 A2,2 0 0,1 19,21 H5 A2,2 0 0,1 3,19 Z")));
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(System.Windows.Media.Color.FromRgb(244, 114, 182)), null,
            Geometry.Parse("M5,18 L9.5,12.5 L13,16.5 L16,13 L19,18 Z")));
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(System.Windows.Media.Color.FromRgb(253, 224, 71)), null,
            new EllipseGeometry(new System.Windows.Point(8.5, 8.2), 1.8, 1.8)));
        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }

    private static DrawingImage BuildBellIcon()
    {
        var group = new DrawingGroup();
        var grad = new LinearGradientBrush(
            System.Windows.Media.Color.FromRgb(56, 189, 248),
            System.Windows.Media.Color.FromRgb(2, 132, 199),
            90);
        group.Children.Add(new GeometryDrawing(
            grad, null,
            Geometry.Parse("M18,16 V11 C18,7.93 16.36,5.36 13.5,4.68 V4 A1.5,1.5 0 0,0 12,2.5 A1.5,1.5 0 0,0 10.5,4 V4.68 C7.63,5.36 6,7.92 6,11 V16 L4,18 V19 H20 V18 Z")));
        group.Children.Add(new GeometryDrawing(
            new SolidColorBrush(System.Windows.Media.Color.FromRgb(250, 204, 21)), null,
            Geometry.Parse("M10,20 H14 A2,2 0 0,1 10,20 Z")));
        var img = new DrawingImage(group);
        img.Freeze();
        return img;
    }

    public Geometry EyeGeometry => IsVisible
        ? Geometry.Parse("M12,4.5C7,4.5 2.73,7.61 1,12C2.73,16.39 7,19.5 12,19.5C17,19.5 21.27,16.39 23,12C21.27,7.61 17,4.5 12,4.5M12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9Z")
        : Geometry.Parse("M2,5.27L3.28,4L20,20.72L18.73,22L15.65,18.92C14.5,19.3 13.28,19.5 12,19.5C7,19.5 2.73,16.39 1,12C1.69,10.24 2.79,8.69 4.19,7.46L2,5.27M12,9A3,3 0 0,1 15,12C15,12.35 14.94,12.69 14.83,13L11,9.17C11.31,9.06 11.65,9 12,9M12,4.5C17,4.5 21.27,7.61 23,12C22.18,14.08 20.79,15.88 19,17.19L17.58,15.76C18.94,14.82 20.06,13.54 20.82,12C19.17,8.64 15.76,6.5 12,6.5C10.91,6.5 9.84,6.68 8.84,7L7.3,5.47C8.74,4.85 10.33,4.5 12,4.5Z");

    public System.Windows.Media.Brush EyeStroke => new SolidColorBrush(
        IsVisible
            ? System.Windows.Media.Color.FromRgb(56, 189, 248)
            : System.Windows.Media.Color.FromRgb(239, 68, 68));

    public Geometry LockGeometry => IsLocked
        ? Geometry.Parse("M12,17A2,2 0 0,0 14,15C14,13.89 13.1,13 12,13A2,2 0 0,0 10,15A2,2 0 0,0 12,17M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V10C4,8.89 4.9,8 6,8H7V6A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18M12,3A3,3 0 0,0 9,6V8H15V6A3,3 0 0,0 12,3Z")
        : Geometry.Parse("M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6C4.89,22 4,21.1 4,20V10A2,2 0 0,1 6,8H15V6A3,3 0 0,0 12,3A3,3 0 0,0 9,6H7A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18Z");

    public System.Windows.Media.Brush LockStroke => new SolidColorBrush(
        IsLocked
            ? System.Windows.Media.Color.FromRgb(245, 158, 11)
            : System.Windows.Media.Color.FromRgb(148, 163, 184));

    public Visibility HoverControlsVisibility => IsLocked ? Visibility.Visible : Visibility.Collapsed;

    public System.Windows.Media.Brush RowBackground => IsDragPlaceholder
        ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(140, 15, 23, 42))
        : IsSelected
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(23, 37, 84))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(15, 23, 42));

    public System.Windows.Media.Brush RowBorderBrush => IsDragPlaceholder
        ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(130, 56, 189, 248))
        : IsSelected
            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(56, 189, 248))
            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(30, 41, 59));

    public System.Windows.Media.Brush TitleBrush => new SolidColorBrush(
        IsVisible
            ? System.Windows.Media.Color.FromRgb(248, 250, 252)
            : System.Windows.Media.Color.FromRgb(100, 116, 139));
}

internal sealed class AppSettings
{
    public string Channel { get; set; } = "";
    public string EulerApiKeyProtected { get; set; } = "";
    public string TtsVoice { get; set; } = "hu-HU-TamasNeural";
    public string Language { get; set; } = "hu";
    public string FollowIconFile { get; set; } = "";
    public string CustomFollowIconUrl { get; set; } = "";
    public bool UseFollowerAvatar { get; set; } = true;
    public bool LocalAudioPreview { get; set; } = false;
    public bool AutoConnectOnStartup { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimized { get; set; } = false;
    public double TtsRate { get; set; } = 1.0;
    public int TtsPitchHz { get; set; } = 0;
    public int TtsVolumePercent { get; set; } = 90;
    public List<ChatCommandItem> ChatCommands { get; set; } =
    [
        new() { Trigger = "!dc", ResponseText = "Csatlakozz a Discord szerverünkhöz!", CooldownSeconds = 15 },
        new() { Trigger = "!parancsok", ResponseText = "Elérhető parancsok: !dc, !setup, !parancsok", CooldownSeconds = 15 }
    ];
}

internal sealed class BoxLayoutItem
{
    public double Left { get; set; }
    public double Top { get; set; }
    public double Scale { get; set; } = 1.0;
    public double Rotation { get; set; } = 0.0;
    public int ZIndex { get; set; } = 10;
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; } = false;
    public string HeaderText { get; set; } = "";
    public string FontFamily { get; set; } = "Montserrat";
    public string ColorHex { get; set; } = "#F59E0B";
    public string UserColorHex { get; set; } = "#F8FAFC";
    public string ValueColorHex { get; set; } = "#F59E0B";
    public string CardTheme { get; set; } = "transparent";
    public string DisplayMode { get; set; } = "list";
    public bool ShowTop1Crown { get; set; } = true;
    public bool UsePodiumColors { get; set; } = true;
    public string TextAlign { get; set; } = "left";
    public string ValueAlign { get; set; } = "right";
    public List<string> CustomPaletteColors { get; set; } = ["", ""];

    public BoxLayoutItem Clone() => new()
    {
        Left = Left,
        Top = Top,
        Scale = Scale > 0 ? Scale : 1.0,
        Rotation = Rotation,
        ZIndex = ZIndex,
        Visible = Visible,
        Locked = Locked,
        HeaderText = HeaderText,
        FontFamily = FontFamily,
        ColorHex = ColorHex,
        UserColorHex = UserColorHex,
        ValueColorHex = ValueColorHex,
        CardTheme = CardTheme,
        DisplayMode = DisplayMode,
        ShowTop1Crown = ShowTop1Crown,
        UsePodiumColors = UsePodiumColors,
        TextAlign = TextAlign,
        ValueAlign = ValueAlign,
        CustomPaletteColors = CustomPaletteColors is null ? ["", ""] : [.. CustomPaletteColors]
    };
}

internal sealed class DesignerLayoutData
{
    public bool IsPortrait { get; set; }
    public string Language { get; set; } = "hu";
    public double CanvasWidth { get; set; } = 360;
    public double CanvasHeight { get; set; } = 640;
    public double CoinsLeft { get; set; } = 16;
    public double CoinsTop { get; set; } = 14;
    public double CoinsScale { get; set; } = 0.85;
    public double LikesLeft { get; set; } = 190;
    public double LikesTop { get; set; } = 14;
    public double LikesScale { get; set; } = 0.85;
    public double AlertLeft { get; set; } = 12;
    public double AlertTop { get; set; } = 210;
    public double AlertScale { get; set; } = 0.68;
    public string CustomFrameUrl { get; set; } = "";
    public string CustomAlertSoundUrl { get; set; } = "";
    public string CustomFollowSoundUrl { get; set; } = "";
    public string CustomLikeSoundUrl { get; set; } = "";
    public double AlertVolume { get; set; } = 0.85;
    public string GiftAlertTemplate { get; set; } = "{username} {repeatcount} db {giftname} küldött!";
    public string FollowAlertTemplate { get; set; } = "{username} mostantól a közösség tagja!";
    public string LikeAlertTemplate { get; set; } = "{totallikecount} lájk mérföldkő elérve!";
    public BoxLayoutItem? ActiveCoins { get; set; }
    public BoxLayoutItem? ActiveLikes { get; set; }
    public BoxLayoutItem? ActiveAlert { get; set; }
    public BoxLayoutItem? ActiveFrame { get; set; }
    public BoxLayoutItem? LandscapeCoins { get; set; }
    public BoxLayoutItem? LandscapeLikes { get; set; }
    public BoxLayoutItem? LandscapeAlert { get; set; }
    public BoxLayoutItem? LandscapeFrame { get; set; }
    public BoxLayoutItem? PortraitCoins { get; set; }
    public BoxLayoutItem? PortraitLikes { get; set; }
    public BoxLayoutItem? PortraitAlert { get; set; }
    public BoxLayoutItem? PortraitFrame { get; set; }
}