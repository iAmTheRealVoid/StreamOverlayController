namespace StreamOverlayController;

public sealed class GameControlConfig
{
    public bool Enabled { get; set; }
    public bool BlockUserInputDuringAction { get; set; } = true;
    public bool BlockAllInputDuringAction { get; set; } = true;
    public string EmergencyHotkey { get; set; } = "F9";
    public string TargetWindowFilter { get; set; } = "";
    public bool TestUseCountdown { get; set; } = true;
    public int GlobalGapMs { get; set; } = 120;
    public List<GameActionRule> Rules { get; set; } = [];

    public static GameControlConfig CreateEatTheEarthDefaults() => new()
    {
        Enabled = false,
        BlockUserInputDuringAction = true,
        BlockAllInputDuringAction = true,
        EmergencyHotkey = "F9",
        TargetWindowFilter = "",
        TestUseCountdown = true,
        GlobalGapMs = 120,
        Rules =
        [
            new GameActionRule
            {
                Id = "like-500",
                Enabled = true,
                Name = "Kedvelés mérföldkő – Ugrás + Guggolás",
                TriggerType = "like_milestone",
                LikeStep = 500,
                CooldownMs = 3000,
                BlockUserInput = true,
                Steps =
                [
                    new GameActionStep { ActionType = "key", Key = "Space", HoldMs = 90, RepeatCount = 1, DelayAfterMs = 120 },
                    new GameActionStep { ActionType = "key", Key = "C", HoldMs = 90, RepeatCount = 1, DelayAfterMs = 100 }
                ]
            },
            new GameActionRule
            {
                Id = "follow-undo-fork",
                Enabled = true,
                Name = "Követés – 1× Visszavonás + Desszertvilla",
                TriggerType = "follow",
                CooldownMs = 2000,
                BlockUserInput = true,
                Steps =
                [
                    new GameActionStep { ActionType = "key", Key = "Y", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 120 },
                    new GameActionStep { ActionType = "key", Key = "1", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 80 }
                ]
            },
            new GameActionRule
            {
                Id = "gift-small",
                Enabled = true,
                Name = "Kis ajándék (1–9 coin) – Hátrálás + Zoom",
                TriggerType = "gift",
                MinCoins = 1,
                MaxCoins = 9,
                CooldownMs = 1500,
                BlockUserInput = true,
                ScaleWithGiftCount = false,
                Steps =
                [
                    new GameActionStep { ActionType = "key", Key = "S", HoldMs = 1000, RepeatCount = 1, DelayAfterMs = 80 },
                    new GameActionStep { ActionType = "scroll_down", HoldMs = 0, RepeatCount = 4, DelayAfterMs = 60 }
                ]
            },
            new GameActionRule
            {
                Id = "gift-medium",
                Enabled = true,
                Name = "Közepes ajándék (10–99 coin) – 3× Visszavonás",
                TriggerType = "gift",
                MinCoins = 10,
                MaxCoins = 99,
                CooldownMs = 1500,
                BlockUserInput = true,
                Steps =
                [
                    new GameActionStep { ActionType = "key", Key = "Y", HoldMs = 70, RepeatCount = 3, DelayAfterMs = 140 }
                ]
            },
            new GameActionRule
            {
                Id = "gift-large",
                Enabled = true,
                Name = "Nagy ajándék (100–499 coin) – Szerszámkeverés + Pause",
                TriggerType = "gift",
                MinCoins = 100,
                MaxCoins = 499,
                CooldownMs = 2000,
                BlockUserInput = true,
                Steps =
                [
                    new GameActionStep { ActionType = "key", Key = "Shift+Q", HoldMs = 70, RepeatCount = 3, DelayAfterMs = 110 },
                    new GameActionStep { ActionType = "key", Key = "1", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 110 },
                    new GameActionStep { ActionType = "key", Key = "Escape", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 80 }
                ]
            },
            new GameActionRule
            {
                Id = "gift-giant",
                Enabled = true,
                Name = "Óriás ajándék (500+ coin) – Mega Undo",
                TriggerType = "gift",
                MinCoins = 500,
                MaxCoins = 0,
                CooldownMs = 2500,
                BlockUserInput = true,
                Steps =
                [
                    new GameActionStep { ActionType = "key", Key = "Y", HoldMs = 65, RepeatCount = 10, DelayAfterMs = 100 },
                    new GameActionStep { ActionType = "key", Key = "1", HoldMs = 70, RepeatCount = 1, DelayAfterMs = 100 },
                    new GameActionStep { ActionType = "key", Key = "C", HoldMs = 80, RepeatCount = 1, DelayAfterMs = 80 }
                ]
            }
        ]
    };
}

public sealed class GameActionRule : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public void NotifyUiChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TriggerBadge)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StepsSummary)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
    }

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public bool Enabled { get; set; } = true;
    public string Name { get; set; } = "Új szabály";
    /// <summary>"follow" | "gift" | "like_milestone"</summary>
    public string TriggerType { get; set; } = "follow";
    public int MinCoins { get; set; } = 1;
    /// <summary>0 = nincs felső korlát.</summary>
    public int MaxCoins { get; set; }
    /// <summary>Hány lájkonként aktiválódjon (like_milestone).</summary>
    public int LikeStep { get; set; } = 500;
    public int CooldownMs { get; set; } = 1500;
    public bool BlockUserInput { get; set; } = true;
    public bool ScaleWithGiftCount { get; set; }
    public List<GameActionStep> Steps { get; set; } = [];

    [JsonIgnore]
    public string TriggerBadge => TriggerType switch
    {
        "gift" => MaxCoins > 0
            ? AppLocalization.Format("gc_badge_gift_range", MinCoins, MaxCoins)
            : AppLocalization.Format("gc_badge_gift_min", MinCoins),
        "like_milestone" => AppLocalization.Format("gc_badge_like", Math.Max(1, LikeStep)),
        _ => AppLocalization.Get("gc_badge_follow")
    };

    [JsonIgnore]
    public string QuickTestLabel => AppLocalization.Get("gc_quick_test");

    [JsonIgnore]
    public string StepsSummary
    {
        get
        {
            if (Steps.Count == 0)
                return AppLocalization.Get("gc_no_steps");

            return string.Join("  →  ", Steps.Select(s => s.DisplaySummary));
        }
    }

    public GameActionRule Clone() => new()
    {
        Id = Id,
        Enabled = Enabled,
        Name = Name,
        TriggerType = TriggerType,
        MinCoins = MinCoins,
        MaxCoins = MaxCoins,
        LikeStep = LikeStep,
        CooldownMs = CooldownMs,
        BlockUserInput = BlockUserInput,
        ScaleWithGiftCount = ScaleWithGiftCount,
        Steps = Steps.Select(s => s.Clone()).ToList()
    };
}

public sealed class GameActionStep
{
    /// <summary>"key" | "left_click" | "right_click" | "scroll_up" | "scroll_down" | "delay"</summary>
    public string ActionType { get; set; } = "key";
    /// <summary>Pl. "Y", "1", "Space", "Shift+Q", "Ctrl+Z".</summary>
    public string Key { get; set; } = "Y";
    public int HoldMs { get; set; } = 70;
    public int RepeatCount { get; set; } = 1;
    public int DelayAfterMs { get; set; } = 100;

    [JsonIgnore]
    public string DisplaySummary
    {
        get
        {
            string label = ActionType switch
            {
                "left_click" => AppLocalization.Get("gc_act_left_click"),
                "right_click" => AppLocalization.Get("gc_act_right_click"),
                "scroll_up" => AppLocalization.Get("gc_act_scroll_up"),
                "scroll_down" => AppLocalization.Get("gc_act_scroll_down"),
                "delay" => AppLocalization.Format("gc_act_delay_summary", Math.Max(0, DelayAfterMs)),
                _ => string.IsNullOrWhiteSpace(Key) ? "?" : Key
            };

            if (ActionType == "delay")
                return label;

            string rep = RepeatCount > 1 ? $"×{RepeatCount}" : "";
            string hold = HoldMs >= 250 ? $" ({HoldMs}ms)" : "";
            return $"{label}{rep}{hold}";
        }
    }

    public GameActionStep Clone() => new()
    {
        ActionType = ActionType,
        Key = Key,
        HoldMs = HoldMs,
        RepeatCount = RepeatCount,
        DelayAfterMs = DelayAfterMs
    };
}

public static class GameControlStorage
{
    public static string GetConfigPath(string appDataDir) =>
        Path.Combine(appDataDir, "game-actions.json");

    public static GameControlConfig Load(string appDataDir)
    {
        string path = GetConfigPath(appDataDir);
        try
        {
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                var cfg = JsonSerializer.Deserialize<GameControlConfig>(json, UiHelpers.JsonReadOptions);
                if (cfg is not null)
                {
                    cfg.Rules ??= [];
                    foreach (var r in cfg.Rules)
                        r.Steps ??= [];
                    if (string.IsNullOrWhiteSpace(cfg.EmergencyHotkey))
                        cfg.EmergencyHotkey = "F9";
                    cfg.BlockAllInputDuringAction = true;
                    cfg.GlobalGapMs = 120;
                    // Biztonságos alapállapot: indításkor mindig kikapcsolva (ne fusson Win32 hook feleslegesen)
                    cfg.Enabled = false;
                    return cfg;
                }
            }
        }
        catch
        {
        }

        return GameControlConfig.CreateEatTheEarthDefaults();
    }

    public static void Save(string appDataDir, GameControlConfig config)
    {
        Directory.CreateDirectory(appDataDir);
        string path = GetConfigPath(appDataDir);
        string json = JsonSerializer.Serialize(config, UiHelpers.JsonWriteOptions);
        UiHelpers.WriteFileAtomic(path, json);
    }
}

