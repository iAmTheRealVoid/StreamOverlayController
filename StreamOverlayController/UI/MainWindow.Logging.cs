namespace StreamOverlayController;

public partial class MainWindow
{
    private static bool IsRawDebugMessage(string message)
    {
        return message.Contains("[Bridge stderr]", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("[debug:", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("\"method\":\"Webcast", StringComparison.OrdinalIgnoreCase);
    }

    private void WriteLogToDisk(string filePrefix, string timestampedLine)
    {
        try
        {
            string filePath = Path.Combine(_logsDir, $"{filePrefix}_{DateTime.Now:yyyy-MM-dd}.log");
            lock (_fileLogLock)
            {
                File.AppendAllText(filePath, timestampedLine + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
        }
    }

    private void AppendLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        string trimmed = message.Trim();
        string timestamped = $"[{DateTime.Now:HH:mm:ss}] {trimmed}";
        bool isDebug = IsRawDebugMessage(trimmed);

        WriteLogToDisk(isDebug ? "bridge_debug" : "events", timestamped);

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => AppendLogOnUi(trimmed, timestamped, isDebug));
            return;
        }

        AppendLogOnUi(trimmed, timestamped, isDebug);
    }

    private static StyledLogEntry CreateStyledLogEntry(string rawMessage)
    {
        string time = $"[{DateTime.Now:HH:mm:ss}]";
        string tag = "Rendszer";
        string body = rawMessage;

        if (rawMessage.StartsWith('['))
        {
            int endIdx = rawMessage.IndexOf(']');
            if (endIdx > 1)
            {
                tag = rawMessage[1..endIdx].Trim();
                body = rawMessage[(endIdx + 1)..].Trim();
            }
        }

        WpfColor tagFg;
        WpfColor badgeBg;
        WpfColor msgFg = WpfColor.FromRgb(226, 232, 240);

        if (tag.Contains("Ajándék", StringComparison.OrdinalIgnoreCase) ||
            tag.Contains("Gift", StringComparison.OrdinalIgnoreCase) ||
            tag.Contains("Geschenk", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(251, 191, 36);
            badgeBg = WpfColor.FromArgb(45, 245, 158, 11);
            msgFg = WpfColor.FromRgb(254, 243, 199);
        }
        else if (tag.Contains("Chat", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(56, 189, 248);
            badgeBg = WpfColor.FromArgb(45, 56, 189, 248);
        }
        else if (tag.Contains("Követés", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("Follow", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(192, 132, 252);
            badgeBg = WpfColor.FromArgb(45, 168, 85, 247);
        }
        else if (tag.Contains("Kedvelés", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("Lájk", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("Like", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(248, 113, 113);
            badgeBg = WpfColor.FromArgb(45, 239, 68, 68);
        }
        else if (tag.Contains("TTS", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(52, 211, 153);
            badgeBg = WpfColor.FromArgb(40, 16, 185, 129);
        }
        else if (tag.Contains("hiba", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("error", StringComparison.OrdinalIgnoreCase) ||
                 tag.Contains("stderr", StringComparison.OrdinalIgnoreCase))
        {
            tagFg = WpfColor.FromRgb(252, 165, 165);
            badgeBg = WpfColor.FromArgb(55, 220, 38, 38);
        }
        else if (tag.StartsWith("Debug", StringComparison.OrdinalIgnoreCase) && IsImportantDebugError(body))
        {
            tagFg = WpfColor.FromRgb(252, 165, 165);
            badgeBg = WpfColor.FromArgb(55, 220, 38, 38);
            msgFg = WpfColor.FromRgb(254, 202, 202);
        }
        else
        {
            tagFg = WpfColor.FromRgb(148, 163, 184);
            badgeBg = WpfColor.FromArgb(40, 100, 116, 139);
        }

        return new StyledLogEntry
        {
            Timestamp = time,
            TagLabel = tag,
            Message = body,
            BadgeBackground = new SolidColorBrush(badgeBg),
            TagForeground = new SolidColorBrush(tagFg),
            MessageForeground = new SolidColorBrush(msgFg)
        };
    }

    private void ApplyDebugModeUi()
    {
        if (TabDebugLogButton is not null)
            TabDebugLogButton.Visibility = _debugMode ? Visibility.Visible : Visibility.Collapsed;

        if (!_debugMode && _activeLogCategory == "debug")
            SelectLogCategory("connection");
    }

    private static bool IsImportantDebugError(string message)
    {
        if (string.IsNullOrEmpty(message))
            return false;

        return message.Contains("error", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("hiba", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("exception", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("rate limit", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("429", StringComparison.Ordinal) ||
               message.Contains("403", StringComparison.Ordinal) ||
               message.Contains("401", StringComparison.Ordinal) ||
               message.Contains("econn", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("enotfound", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("unhandled", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("fatal", StringComparison.OrdinalIgnoreCase) ||
               message.Contains("crash", StringComparison.OrdinalIgnoreCase);
    }

    private void AppendDebugOnlyUiLog(string message)
    {
        if (!_debugMode || string.IsNullOrWhiteSpace(message))
            return;

        string trimmed = message.Trim();
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => AppendDebugOnlyUiLog(trimmed));
            return;
        }

        if (!_debugMode)
            return;

        var entry = CreateStyledLogEntry(trimmed);
        AddBoundedLog(_debugLogEntries, entry);
        if (IsImportantDebugError(trimmed))
        {
            AddBoundedLog(_connectionLogEntries, entry);
            AddBoundedLog(_liveFeedEntries, entry);
            LiveFeedScrollViewer?.ScrollToEnd();
            CategoryLogScrollViewer?.ScrollToEnd();
        }
        else if (_activeLogCategory == "debug")
        {
            CategoryLogScrollViewer?.ScrollToEnd();
        }
    }

    private void AppendLogOnUi(string rawMessage, string timestamped, bool isDebug)
    {
        var entry = CreateStyledLogEntry(rawMessage);

        if (isDebug)
        {
            AddBoundedLog(_debugLogEntries, entry);
            if (_debugMode && IsImportantDebugError(rawMessage))
            {
                AddBoundedLog(_connectionLogEntries, entry);
                AddBoundedLog(_liveFeedEntries, entry);
                LiveFeedScrollViewer?.ScrollToEnd();
                CategoryLogScrollViewer?.ScrollToEnd();
            }
            else if (_activeLogCategory == "debug")
            {
                CategoryLogScrollViewer?.ScrollToEnd();
            }
            return;
        }

        // A [TTS] ismétlések ne duplikálják a chatet a főképernyőn (a Logok fülön ott maradnak)
        if (!rawMessage.StartsWith("[TTS]", StringComparison.OrdinalIgnoreCase))
        {
            AddBoundedLog(_liveFeedEntries, entry);
            LiveFeedScrollViewer?.ScrollToEnd();
        }

        if (rawMessage.Contains("[Stream", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Bridge]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Bridge hiba]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Overlay]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Kapcsolat]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Connection]", StringComparison.OrdinalIgnoreCase) ||
            rawMessage.Contains("[Verbindung]", StringComparison.OrdinalIgnoreCase))
        {
            AddBoundedLog(_connectionLogEntries, entry);
        }
        else if (rawMessage.Contains("[Chat]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Ajándék]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Gift]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Geschenk]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Követés]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Follow]", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Kedvelés", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Teszt Kedvelés", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Lájk", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Teszt Lájk", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[Like", StringComparison.OrdinalIgnoreCase) ||
                 rawMessage.Contains("[TTS]", StringComparison.OrdinalIgnoreCase))
        {
            AddBoundedLog(_activityLogEntries, entry);
        }
        else
        {
            AddBoundedLog(_uiSettingsLogEntries, entry);
        }

        CategoryLogScrollViewer?.ScrollToEnd();
    }

    private static void AddBoundedLog(ObservableCollection<StyledLogEntry> target, StyledLogEntry item)
    {
        target.Add(item);
        while (target.Count > 350)
            target.RemoveAt(0);
    }

    private void RefreshCategoryLogBox()
    {
        if (CategoryLogItemsControl is null)
            return;

        CategoryLogItemsControl.ItemsSource = _activeLogCategory switch
        {
            "activity" => _activityLogEntries,
            "uisettings" => _uiSettingsLogEntries,
            "debug" => _debugLogEntries,
            _ => _connectionLogEntries
        };

        CategoryLogScrollViewer?.ScrollToEnd();
    }

    private void SelectLogCategory(string category)
    {
        _activeLogCategory = category;

        StyleNavPill(TabConnectionLogButton, category == "connection");
        StyleNavPill(TabActivityLogButton, category == "activity");
        StyleNavPill(TabUiSettingsLogButton, category == "uisettings");
        StyleNavPill(TabDebugLogButton, category == "debug");

        if (ActiveLogCategoryDescription is not null)
        {
            ActiveLogCategoryDescription.Text = category switch
            {
                "activity" => AppLocalization.Get("logs_desc_act"),
                "uisettings" => AppLocalization.Get("logs_desc_ui"),
                "debug" => AppLocalization.Get("logs_desc_raw"),
                _ => AppLocalization.Get("logs_desc_conn")
            };
        }

        RefreshCategoryLogBox();
    }

    private static void StyleNavPill(WpfButton? btn, bool active)
    {
        if (btn is null)
            return;
        btn.Background = active
            ? new SolidColorBrush(WpfColor.FromRgb(30, 64, 175))
            : new SolidColorBrush(WpfColor.FromRgb(30, 41, 59));
        btn.BorderBrush = active
            ? new SolidColorBrush(WpfColor.FromRgb(56, 189, 248))
            : new SolidColorBrush(WpfColor.FromRgb(51, 65, 85));
    }

    private void SelectLogTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender == TabActivityLogButton)
            SelectLogCategory("activity");
        else if (sender == TabUiSettingsLogButton)
            SelectLogCategory("uisettings");
        else if (sender == TabDebugLogButton)
            SelectLogCategory("debug");
        else
            SelectLogCategory("connection");
    }

    private void ClearCurrentLogCategory_Click(object sender, RoutedEventArgs e)
    {
        if (_activeLogCategory == "activity")
            _activityLogEntries.Clear();
        else if (_activeLogCategory == "uisettings")
            _uiSettingsLogEntries.Clear();
        else if (_activeLogCategory == "debug")
            _debugLogEntries.Clear();
        else
            _connectionLogEntries.Clear();

        RefreshCategoryLogBox();
    }

}
