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

    public Geometry EyeGeometry => IsVisible
        ? Geometry.Parse("M12,4.5C7,4.5 2.73,7.61 1,12C2.73,16.39 7,19.5 12,19.5C17,19.5 21.27,16.39 23,12C21.27,7.61 17,4.5 12,4.5M12,17A5,5 0 0,1 7,12A5,5 0 0,1 12,7A5,5 0 0,1 17,12A5,5 0 0,1 12,17M12,9A3,3 0 0,0 9,12A3,3 0 0,0 12,15A3,3 0 0,0 15,12A3,3 0 0,0 12,9Z")
        : Geometry.Parse("M2,5.27L3.28,4L20,20.72L18.73,22L15.65,18.92C14.5,19.3 13.28,19.5 12,19.5C7,19.5 2.73,16.39 1,12C1.69,10.24 2.79,8.69 4.19,7.46L2,5.27M12,9A3,3 0 0,1 15,12C15,12.35 14.94,12.69 14.83,13L11,9.17C11.31,9.06 11.65,9 12,9M12,4.5C17,4.5 21.27,7.61 23,12C22.18,14.08 20.79,15.88 19,17.19L17.58,15.76C18.94,14.82 20.06,13.54 20.82,12C19.17,8.64 15.76,6.5 12,6.5C10.91,6.5 9.84,6.68 8.84,7L7.3,5.47C8.74,4.85 10.33,4.5 12,4.5Z");

    public System.Windows.Media.Brush EyeStroke => new SolidColorBrush(
        IsVisible
            ? System.Windows.Media.Color.FromRgb(148, 163, 184)
            : System.Windows.Media.Color.FromRgb(239, 68, 68));

    public Geometry LockGeometry => IsLocked
        ? Geometry.Parse("M12,17A2,2 0 0,0 14,15C14,13.89 13.1,13 12,13A2,2 0 0,0 10,15A2,2 0 0,0 12,17M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6A2,2 0 0,1 4,20V10C4,8.89 4.9,8 6,8H7V6A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18M12,3A3,3 0 0,0 9,6V8H15V6A3,3 0 0,0 12,3Z")
        : Geometry.Parse("M18,8A2,2 0 0,1 20,10V20A2,2 0 0,1 18,22H6C4.89,22 4,21.1 4,20V10A2,2 0 0,1 6,8H15V6A3,3 0 0,0 12,3A3,3 0 0,0 9,6H7A5,5 0 0,1 12,1A5,5 0 0,1 17,6V8H18Z");

    public System.Windows.Media.Brush LockStroke => new SolidColorBrush(
        IsLocked
            ? System.Windows.Media.Color.FromRgb(245, 158, 11)
            : System.Windows.Media.Color.FromRgb(148, 163, 184));

    public Visibility HoverControlsVisibility => (IsLocked || !IsVisible) ? Visibility.Visible : Visibility.Collapsed;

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
    public string TikTokSessionIdProtected { get; set; } = "";
    public string TikTokTargetIdc { get; set; } = "";
    public string TtsVoice { get; set; } = "hu-HU-TamasNeural";
    public string Language { get; set; } = "hu";
    public string CustomFollowIconUrl { get; set; } = "";
    public bool TtsEnabled { get; set; } = false;
    public bool AutoConnectOnStartup { get; set; } = false;
    public bool StartWithWindows { get; set; } = false;
    public bool StartMinimized { get; set; } = false;
    public double TtsRate { get; set; } = 1.0;
    public int TtsPitchHz { get; set; } = 0;
    public int TtsVolumePercent { get; set; } = 90;
    public string StudioAlertOutputDevice { get; set; } = "";
    public bool DebugMode { get; set; } = false;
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
    public bool Hidden { get; set; } = false;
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
        Hidden = Hidden,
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
    public double? AlertCenterX { get; set; }
    public string CustomFrameUrl { get; set; } = "";
    public string CustomAlertSoundUrl { get; set; } = "";
    public string CustomFollowSoundUrl { get; set; } = "";
    public string CustomLikeSoundUrl { get; set; } = "";
    public double AlertVolume { get; set; } = 0.85;
    public string GiftAlertTemplate { get; set; } = "";
    public string FollowAlertTemplate { get; set; } = "";
    public string LikeAlertTemplate { get; set; } = "";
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