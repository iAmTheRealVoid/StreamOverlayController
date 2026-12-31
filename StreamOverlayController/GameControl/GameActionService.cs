namespace StreamOverlayController;

internal sealed class GameActionService : IDisposable
{
    private sealed record QueuedGameAction(GameActionRule Rule, string Reason, int Times, bool IgnoreEnabled, bool IgnoreWindowFilter);

    private readonly string _appDataDir;
    private readonly Action<string> _log;
    private readonly GameInputController _input = new();
    private readonly object _configLock = new();
    private readonly Dictionary<string, DateTime> _lastRuleRunUtc = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> _lastLikeBucket = new(StringComparer.OrdinalIgnoreCase);

    private readonly Channel<QueuedGameAction> _queue = Channel.CreateBounded<QueuedGameAction>(
        new BoundedChannelOptions(20)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

    private readonly CancellationTokenSource _shutdownCts = new();
    private CancellationTokenSource? _activeActionCts;
    private readonly Task _workerTask;

    private GameControlConfig _config;
    private Dispatcher? _uiDispatcher;
    private bool _disposed;

    public event Action<string, bool>? StatusChanged;
    public event Action<bool>? EnabledChanged;
    public event Action<string>? ActivityLogged;
    public event Action? ConfigChanged;
    public event Action<string>? RuleTriggered;

    public GameControlConfig CurrentConfig
    {
        get
        {
            lock (_configLock)
                return _config;
        }
    }

    public object BuildGameGuidePayload()
    {
        GameControlConfig cfg;
        lock (_configLock)
            cfg = _config;

        var rules = cfg.Rules
            .Where(r => r.Enabled)
            .Select(r => new
            {
                id = r.Id,
                name = r.Name,
                triggerType = r.TriggerType,
                minCoins = r.MinCoins,
                maxCoins = r.MaxCoins,
                likeStep = Math.Max(1, r.LikeStep),
                badge = r.TriggerBadge,
                summary = r.StepsSummary
            })
            .ToList();

        return new
        {
            type = "game_guide",
            enabled = cfg.Enabled,
            rules
        };
    }

    public GameActionService(string appDataDir, Action<string> log)
    {
        _appDataDir = appDataDir;
        _log = log ?? (_ => { });
        _config = GameControlStorage.Load(appDataDir);
        _input.SetEmergencyHotkey(_config.EmergencyHotkey);
        _input.EmergencyHotkeyPressed += HandleEmergencyHotkey;

        _workerTask = Task.Run(() => WorkerLoopAsync(_shutdownCts.Token));
    }

    public void InitializeHooksOnUiThread()
    {
        _uiDispatcher = Dispatcher.CurrentDispatcher;
        SyncHooksToEnabledState(CurrentConfig.Enabled);
    }

    private void SyncHooksToEnabledState(bool enabled)
    {
        void Apply()
        {
            if (_disposed)
                return;

            if (enabled)
                _input.InstallHooksOnUiThread();
            else
                _input.UninstallHooks();
        }

        if (_uiDispatcher is null || _uiDispatcher.CheckAccess())
            Apply();
        else
            _uiDispatcher.BeginInvoke(Apply);
    }

    public void UpdateConfig(GameControlConfig config, bool persist = true)
    {
        lock (_configLock)
        {
            _config = config;
        }

        _input.SetEmergencyHotkey(config.EmergencyHotkey);
        if (!config.Enabled)
            CancelActiveAndClearQueue();
        SyncHooksToEnabledState(config.Enabled);

        if (persist)
        {
            try
            {
                GameControlStorage.Save(_appDataDir, config);
            }
            catch (Exception ex)
            {
                EmitActivity(AppLocalization.Format("gc_log_save_err", ex.Message));
            }
        }

        EnabledChanged?.Invoke(config.Enabled);
        ConfigChanged?.Invoke();
        StatusChanged?.Invoke(AppLocalization.Get(config.Enabled ? "gc_status_ready" : "gc_status_inactive"), false);
    }

    public void SetEnabled(bool enabled)
    {
        GameControlConfig snapshot;
        lock (_configLock)
        {
            _config.Enabled = enabled;
            snapshot = _config;
        }

        if (!enabled)
            CancelActiveAndClearQueue();
        SyncHooksToEnabledState(enabled);

        try
        {
            GameControlStorage.Save(_appDataDir, snapshot);
        }
        catch
        {
        }

        EnabledChanged?.Invoke(enabled);
        ConfigChanged?.Invoke();
        StatusChanged?.Invoke(AppLocalization.Get(enabled ? "gc_status_ready" : "gc_status_inactive"), false);
        EmitActivity(AppLocalization.Get(enabled ? "gc_log_enabled" : "gc_log_disabled"));
    }

    public void ResetSessionTracking()
    {
        lock (_configLock)
        {
            _lastLikeBucket.Clear();
            _lastRuleRunUtc.Clear();
        }
    }

    public void HandleFollow(string user)
    {
        GameControlConfig cfg;
        lock (_configLock)
        {
            if (!_config.Enabled)
                return;
            cfg = _config;
        }

        foreach (var rule in cfg.Rules)
        {
            if (!rule.Enabled || !rule.TriggerType.Equals("follow", StringComparison.OrdinalIgnoreCase))
                continue;

            TryEnqueueRule(rule, AppLocalization.Format("gc_reason_follow", user), times: 1, ignoreEnabled: false, ignoreWindowFilter: false);
        }
    }

    public void HandleGift(string user, string giftName, int repeatCount, long totalCoins)
    {
        GameControlConfig cfg;
        lock (_configLock)
        {
            if (!_config.Enabled)
                return;
            cfg = _config;
        }

        foreach (var rule in cfg.Rules)
        {
            if (!rule.Enabled || !rule.TriggerType.Equals("gift", StringComparison.OrdinalIgnoreCase))
                continue;

            bool matchesMin = totalCoins >= Math.Max(1, rule.MinCoins);
            bool matchesMax = rule.MaxCoins <= 0 || totalCoins <= rule.MaxCoins;
            if (!matchesMin || !matchesMax)
                continue;

            int times = rule.ScaleWithGiftCount ? Math.Clamp(repeatCount, 1, 5) : 1;
            TryEnqueueRule(rule, AppLocalization.Format("gc_reason_gift", user, giftName, totalCoins), times, ignoreEnabled: false, ignoreWindowFilter: false);
        }
    }

    public void HandleLikeTotal(long totalLikes)
    {
        GameControlConfig cfg;
        lock (_configLock)
        {
            if (!_config.Enabled)
                return;
            cfg = _config;
        }

        foreach (var rule in cfg.Rules)
        {
            if (!rule.Enabled || !rule.TriggerType.Equals("like_milestone", StringComparison.OrdinalIgnoreCase))
                continue;

            int step = Math.Max(1, rule.LikeStep);
            long bucket = totalLikes / step;
            bool crossed = false;

            lock (_configLock)
            {
                if (!_lastLikeBucket.TryGetValue(rule.Id, out long prev))
                {
                    _lastLikeBucket[rule.Id] = bucket;
                    crossed = bucket > 0 && totalLikes <= step * 2L;
                }
                else if (bucket > prev)
                {
                    _lastLikeBucket[rule.Id] = bucket;
                    crossed = true;
                }
            }

            if (crossed)
                TryEnqueueRule(rule, AppLocalization.Format("gc_reason_like", bucket * step), times: 1, ignoreEnabled: false, ignoreWindowFilter: false);
        }
    }

    public void TriggerTestRule(GameActionRule rule, int countdownSeconds = 0)
    {
        var copy = rule.Clone();
        if (countdownSeconds <= 0)
        {
            TryEnqueueRule(copy, AppLocalization.Format("gc_reason_test", copy.Name), times: 1, ignoreEnabled: true, ignoreWindowFilter: true, bypassCooldown: true);
            return;
        }

        _ = Task.Run(async () =>
        {
            for (int i = countdownSeconds; i >= 1; i--)
            {
                StatusChanged?.Invoke(AppLocalization.Format("gc_status_test_countdown", i), true);
                await Task.Delay(1000);
            }

            TryEnqueueRule(copy, AppLocalization.Format("gc_reason_test", copy.Name), times: 1, ignoreEnabled: true, ignoreWindowFilter: true, bypassCooldown: true);
        });
    }

    private void TryEnqueueRule(GameActionRule rule, string reason, int times, bool ignoreEnabled, bool ignoreWindowFilter, bool bypassCooldown = false)
    {
        if (rule.Steps.Count == 0)
            return;

        if (!bypassCooldown)
        {
            DateTime now = DateTime.UtcNow;
            lock (_configLock)
            {
                if (_lastRuleRunUtc.TryGetValue(rule.Id, out var prev) &&
                    (now - prev).TotalMilliseconds < Math.Max(0, rule.CooldownMs))
                    return;
                _lastRuleRunUtc[rule.Id] = now;
            }
        }

        _queue.Writer.TryWrite(new QueuedGameAction(rule.Clone(), reason, times, ignoreEnabled, ignoreWindowFilter));
    }

    private void HandleEmergencyHotkey()
    {
        bool wasEnabled;
        lock (_configLock)
            wasEnabled = _config.Enabled;

        SetEnabled(!wasEnabled);
        EmitActivity(AppLocalization.Get(wasEnabled ? "gc_log_emergency_stop" : "gc_log_emergency_resume"));
    }

    private void CancelActiveAndClearQueue()
    {
        while (_queue.Reader.TryRead(out _)) { }
        try { _activeActionCts?.Cancel(); } catch { }
        _input.ClearBlockedInputs();
        _input.ReleaseAllHeldInputs();
    }

    private async Task WorkerLoopAsync(CancellationToken shutdownCt)
    {
        try
        {
            await foreach (var item in _queue.Reader.ReadAllAsync(shutdownCt))
            {
                GameControlConfig cfg;
                lock (_configLock)
                    cfg = _config;

                if (!item.IgnoreEnabled && !cfg.Enabled)
                    continue;

                if (GameInputController.TryGetProtectedAntiCheatProcess(out string acProc))
                {
                    EmitActivity(AppLocalization.Format("gc_log_anticheat_blocked", acProc));
                    if (cfg.Enabled)
                        SetEnabled(false);
                    continue;
                }

                if (!item.IgnoreWindowFilter && !_input.IsForegroundMatching(cfg.TargetWindowFilter))
                {
                    EmitActivity(AppLocalization.Format("gc_log_skipped_window", item.Reason));
                    continue;
                }

                using var actionCts = CancellationTokenSource.CreateLinkedTokenSource(shutdownCt);
                _activeActionCts = actionCts;
                var ct = actionCts.Token;

                List<ushort>? releasedPhysicalVks = null;
                BlockedMouseButtons releasedPhysicalMouse = BlockedMouseButtons.None;
                bool completedNormally = false;

                try
                {
                    bool shouldBlock = cfg.BlockUserInputDuringAction && item.Rule.BlockUserInput;
                    if (shouldBlock)
                    {
                        var (vks, mouse) = GameInputController.ExtractRequiredInputs(item.Rule.Steps);
                        _input.SetBlockedInputs(vks, mouse, cfg.BlockAllInputDuringAction);
                        (releasedPhysicalVks, releasedPhysicalMouse) =
                            _input.ReleaseAndCapturePhysicalInputs(vks, mouse, cfg.BlockAllInputDuringAction);

                        if (releasedPhysicalVks.Count > 0 || releasedPhysicalMouse != BlockedMouseButtons.None)
                            await Task.Delay(20, ct);
                    }

                    string lockTag = shouldBlock
                        ? AppLocalization.Get(cfg.BlockAllInputDuringAction ? "gc_lock_all" : "gc_lock_input")
                        : "";
                    StatusChanged?.Invoke(AppLocalization.Format("gc_status_active_fmt", item.Rule.Name, lockTag), true);
                    RuleTriggered?.Invoke(item.Rule.Id);
                    EmitActivity(AppLocalization.Format("gc_log_executing", item.Reason, lockTag));

                    for (int t = 0; t < item.Times; t++)
                    {
                        foreach (var step in item.Rule.Steps)
                        {
                            ct.ThrowIfCancellationRequested();
                            await ExecuteStepAsync(step, ct);
                        }
                    }

                    if (cfg.GlobalGapMs > 0)
                        await Task.Delay(Math.Clamp(cfg.GlobalGapMs, 0, 2000), ct);

                    completedNormally = true;
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    EmitActivity(AppLocalization.Format("gc_log_action_err", ex.Message));
                }
                finally
                {
                    _activeActionCts = null;
                    _input.ReleaseAllHeldInputs();
                    _input.ClearBlockedInputs();

                    if (completedNormally && releasedPhysicalVks is not null &&
                        (releasedPhysicalVks.Count > 0 || releasedPhysicalMouse != BlockedMouseButtons.None))
                    {
                        _input.RestorePhysicalInputs(releasedPhysicalVks, releasedPhysicalMouse);
                    }

                    bool enabledNow;
                    lock (_configLock)
                        enabledNow = _config.Enabled;
                    StatusChanged?.Invoke(AppLocalization.Get(enabledNow ? "gc_status_ready" : "gc_status_inactive"), false);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task ExecuteStepAsync(GameActionStep step, CancellationToken ct)
    {
        int repeats = Math.Clamp(step.RepeatCount, 1, 30);
        int holdMs = Math.Clamp(step.HoldMs, 20, 10000);
        int delayAfterMs = Math.Clamp(step.DelayAfterMs, 0, 10000);

        for (int i = 0; i < repeats; i++)
        {
            ct.ThrowIfCancellationRequested();

            switch (step.ActionType)
            {
                case "key":
                    var combo = GameInputController.ParseKeyCombo(step.Key);
                    if (combo.Count > 0)
                    {
                        _input.SendKeyComboDown(combo);
                        try { await Task.Delay(holdMs, ct); }
                        finally { _input.SendKeyComboUp(combo); }
                    }
                    break;

                case "left_click":
                    _input.SendMouseButtonDown(BlockedMouseButtons.Left);
                    try { await Task.Delay(holdMs, ct); }
                    finally { _input.SendMouseButtonUp(BlockedMouseButtons.Left); }
                    break;

                case "right_click":
                    _input.SendMouseButtonDown(BlockedMouseButtons.Right);
                    try { await Task.Delay(holdMs, ct); }
                    finally { _input.SendMouseButtonUp(BlockedMouseButtons.Right); }
                    break;

                case "scroll_up":
                    _input.SendMouseWheel(120);
                    break;

                case "scroll_down":
                    _input.SendMouseWheel(-120);
                    break;

                case "delay":
                    if (delayAfterMs > 0)
                        await Task.Delay(delayAfterMs, ct);
                    continue;
            }

            if (delayAfterMs > 0)
                await Task.Delay(delayAfterMs, ct);
        }
    }

    private void EmitActivity(string message)
    {
        string stamped = $"[{DateTime.Now:HH:mm:ss}] {message}";
        ActivityLogged?.Invoke(stamped);
        _log($"[GameControl] {message}");
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        _queue.Writer.TryComplete();
        try { _activeActionCts?.Cancel(); } catch { }
        _shutdownCts.Cancel();
        try { _workerTask.Wait(TimeSpan.FromSeconds(1)); } catch { }
        _shutdownCts.Dispose();
        SyncHooksToEnabledState(false);
        _input.Dispose();
    }
}

