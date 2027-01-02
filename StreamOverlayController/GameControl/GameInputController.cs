namespace StreamOverlayController;

[Flags]
public enum BlockedMouseButtons
{
    None = 0,
    Left = 1,
    Right = 2,
    Scroll = 4,
    All = Left | Right | Scroll
}

internal sealed class GameInputController : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WH_MOUSE_LL = 14;

    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private const int WM_LBUTTONDOWN = 0x0201;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_RBUTTONDOWN = 0x0204;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_MOUSEWHEEL = 0x020A;

    private const uint LLKHF_INJECTED = 0x10;
    private const uint LLMHF_INJECTED = 0x01;

    private const uint INPUT_MOUSE = 0;
    private const uint INPUT_KEYBOARD = 1;

    private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    private const uint KEYEVENTF_KEYUP = 0x0002;

    private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
    private const uint MOUSEEVENTF_LEFTUP = 0x0004;
    private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
    private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
    private const uint MOUSEEVENTF_WHEEL = 0x0800;

    private const uint MAPVK_VK_TO_VSC = 0;

    private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly HookProc _kbHookProc;
    private readonly HookProc _mouseHookProc;
    private IntPtr _kbHookId = IntPtr.Zero;
    private IntPtr _mouseHookId = IntPtr.Zero;

    private readonly object _heldLock = new();
    private readonly HashSet<ushort> _heldVks = [];
    private BlockedMouseButtons _heldMouse = BlockedMouseButtons.None;

    // Lock-free snapshots read from OS low-level hook callbacks
    private ushort[] _blockedVks = [];
    private int _blockedMouse;
    private bool _blockAllInput;
    private int _emergencyVk;
    private bool _emergencyKeyDown;
    private readonly int[] _physicalKeyDown = new int[256];
    private int _physicalMouseDown;
    private bool _disposed;

    public event Action? EmergencyHotkeyPressed;

    public static readonly string[] AvailableKeys =
    [
        "Y", "Z", "X", "C", "V", "B", "Q", "W", "E", "R", "A", "S", "D", "F", "G", "H",
        "1", "2", "3", "4", "5", "6", "7", "8", "9", "0",
        "Space", "Shift", "Ctrl", "Alt", "Tab", "Enter", "Escape",
        "Up", "Down", "Left", "Right",
        "Shift+Q", "Shift+1", "Shift+2", "Shift+3", "Shift+4", "Shift+5",
        "Ctrl+Z", "Ctrl+Y"
    ];

    public static readonly string[] EmergencyHotkeys =
    [
        "F8", "F9", "F10", "F11", "F12", "Pause"
    ];

    public GameInputController()
    {
        _kbHookProc = KeyboardHookCallback;
        _mouseHookProc = MouseHookCallback;
    }

    public void InstallHooksOnUiThread()
    {
        if (_disposed)
            return;

        if (_kbHookId == IntPtr.Zero)
        {
            IntPtr mod = GetModuleHandle(null);
            _kbHookId = SetWindowsHookEx(WH_KEYBOARD_LL, _kbHookProc, mod, 0);
        }

        if (_mouseHookId == IntPtr.Zero)
        {
            IntPtr mod = GetModuleHandle(null);
            _mouseHookId = SetWindowsHookEx(WH_MOUSE_LL, _mouseHookProc, mod, 0);
        }
    }

    public void UninstallHooks()
    {
        if (_kbHookId != IntPtr.Zero)
        {
            try { UnhookWindowsHookEx(_kbHookId); } catch { }
            _kbHookId = IntPtr.Zero;
        }

        if (_mouseHookId != IntPtr.Zero)
        {
            try { UnhookWindowsHookEx(_mouseHookId); } catch { }
            _mouseHookId = IntPtr.Zero;
        }
    }

    public void SetEmergencyHotkey(string? keyName)
    {
        ushort vk = ParseSingleVk(keyName ?? "F9");
        Volatile.Write(ref _emergencyVk, vk);
    }

    public void SetBlockedInputs(ushort[] vks, BlockedMouseButtons mouse, bool blockAll)
    {
        Volatile.Write(ref _blockedVks, vks);
        Volatile.Write(ref _blockedMouse, (int)mouse);
        Volatile.Write(ref _blockAllInput, blockAll);
    }

    public void ClearBlockedInputs()
    {
        Volatile.Write(ref _blockedVks, []);
        Volatile.Write(ref _blockedMouse, 0);
        Volatile.Write(ref _blockAllInput, false);
    }

    private static readonly HashSet<string> ProtectedAntiCheatProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "RainbowSix", "RainbowSix_BE", "RainbowSix_Vulkan",
        "cod", "ModernWarfare", "Warzone",
        "VALORANT-Win64-Shipping", "VALORANT",
        "FortniteClient-Win64-Shipping", "FortniteClient-Win64-Shipping_BE", "FortniteClient-Win64-Shipping_EAC_EOS",
        "cs2", "r5apex", "r5apex_dx12", "TslGame",
        "EscapeFromTarkov", "EscapeFromTarkov_BE",
        "BF2042", "DayZ_x64", "DayZ_BE", "RustClient",
        "DeadByDaylight-Win64-Shipping", "helldivers2", "Destiny2", "LostArk", "Overwatch"
    };

    public static string GetForegroundProcessName()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return "";
            _ = GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0)
                return "";
            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName ?? "";
        }
        catch
        {
            return "";
        }
    }

    public static bool TryGetProtectedAntiCheatProcess(out string processName)
    {
        processName = GetForegroundProcessName();
        return !string.IsNullOrEmpty(processName) && ProtectedAntiCheatProcesses.Contains(processName);
    }

    public static string GetForegroundWindowTitle()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
                return "";
            int len = GetWindowTextLength(hwnd);
            if (len <= 0)
                return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(hwnd, sb, sb.Capacity);
            return sb.ToString().Trim();
        }
        catch
        {
            return "";
        }
    }

    private static readonly HashSet<string> IgnoredShellWindowTitles = new(StringComparer.OrdinalIgnoreCase)
    {
        "Program Manager",
        "Windows Input Experience",
        "Default IME",
        "MSCTFIME UI"
    };

    public static List<string> GetOpenWindowTitles()
    {
        var titles = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        uint selfPid = (uint)Environment.ProcessId;

        try
        {
            EnumWindows((hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd))
                    return true;

                int len = GetWindowTextLength(hwnd);
                if (len <= 0)
                    return true;

                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == selfPid)
                    return true;

                var sb = new StringBuilder(len + 1);
                if (GetWindowText(hwnd, sb, sb.Capacity) <= 0)
                    return true;

                string title = sb.ToString().Trim();
                if (string.IsNullOrWhiteSpace(title) || IgnoredShellWindowTitles.Contains(title))
                    return true;

                if (seen.Add(title))
                    titles.Add(title);

                return true;
            }, IntPtr.Zero);
        }
        catch
        {
        }

        titles.Sort(StringComparer.OrdinalIgnoreCase);
        return titles;
    }

    public bool IsForegroundMatching(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        string title = GetForegroundWindowTitle();
        if (string.IsNullOrWhiteSpace(title))
            return false;

        return filter
            .Split([';', '|', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(token => title.Contains(token, StringComparison.OrdinalIgnoreCase));
    }

    public static (ushort[] Vks, BlockedMouseButtons Mouse) ExtractRequiredInputs(IEnumerable<GameActionStep> steps)
    {
        var vks = new HashSet<ushort>();
        var mouse = BlockedMouseButtons.None;

        foreach (var step in steps)
        {
            switch (step.ActionType)
            {
                case "left_click":
                    mouse |= BlockedMouseButtons.Left;
                    break;
                case "right_click":
                    mouse |= BlockedMouseButtons.Right;
                    break;
                case "scroll_up":
                case "scroll_down":
                    mouse |= BlockedMouseButtons.Scroll;
                    break;
                case "key":
                    foreach (ushort vk in ParseKeyCombo(step.Key))
                        vks.Add(vk);
                    break;
            }
        }

        ExpandWithOpposingMovementKeys(vks);
        return ([.. vks], mouse);
    }

    private static void ExpandWithOpposingMovementKeys(HashSet<ushort> vks)
    {
        // Ha a szkript pl. S-t nyom hátrafelé, a W-t (és Fel nyilat) is fel kell engedni és tiltani,
        // különben a két irány kiüti egymást.
        const ushort vkW = 0x57, vkS = 0x53, vkA = 0x41, vkD = 0x44;
        const ushort vkUp = 0x26, vkDown = 0x28, vkLeft = 0x25, vkRight = 0x27;

        var snapshot = vks.ToArray();
        foreach (ushort vk in snapshot)
        {
            switch (vk)
            {
                case vkS:
                case vkDown:
                    vks.Add(vkW);
                    vks.Add(vkUp);
                    break;
                case vkW:
                case vkUp:
                    vks.Add(vkS);
                    vks.Add(vkDown);
                    break;
                case vkA:
                case vkLeft:
                    vks.Add(vkD);
                    vks.Add(vkRight);
                    break;
                case vkD:
                case vkRight:
                    vks.Add(vkA);
                    vks.Add(vkLeft);
                    break;
            }
        }
    }

    public static List<ushort> ParseKeyCombo(string? combo)
    {
        var result = new List<ushort>();
        if (string.IsNullOrWhiteSpace(combo))
            return result;

        foreach (string rawPart in combo.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            ushort vk = ParseSingleVk(rawPart);
            if (vk != 0)
                result.Add(vk);
        }

        return result;
    }

    private static ushort ParseSingleVk(string token)
    {
        string t = token.Trim().ToUpperInvariant();
        if (t.Length == 1)
        {
            char c = t[0];
            if (c is >= 'A' and <= 'Z')
                return c; // VK_A..VK_Z
            if (c is >= '0' and <= '9')
                return c; // VK_0..VK_9
        }

        return t switch
        {
            "SPACE" or "SZÓKÖZ" => 0x20,
            "SHIFT" or "LSHIFT" => 0x10,
            "CTRL" or "CONTROL" or "LCTRL" => 0x11,
            "ALT" or "LALT" => 0x12,
            "TAB" => 0x09,
            "ENTER" or "RETURN" => 0x0D,
            "ESC" or "ESCAPE" => 0x1B,
            "BACKSPACE" => 0x08,
            "LEFT" => 0x25,
            "UP" => 0x26,
            "RIGHT" => 0x27,
            "DOWN" => 0x28,
            "PAUSE" => 0x13,
            "F1" => 0x70,
            "F2" => 0x71,
            "F3" => 0x72,
            "F4" => 0x73,
            "F5" => 0x74,
            "F6" => 0x75,
            "F7" => 0x76,
            "F8" => 0x77,
            "F9" => 0x78,
            "F10" => 0x79,
            "F11" => 0x7A,
            "F12" => 0x7B,
            _ => 0
        };
    }

    public void SendKeyComboDown(IReadOnlyList<ushort> vks)
    {
        if (vks.Count == 0)
            return;

        lock (_heldLock)
        {
            foreach (ushort vk in vks)
            {
                SendKey(vk, keyUp: false);
                _heldVks.Add(vk);
            }
        }
    }

    public void SendKeyComboUp(IReadOnlyList<ushort> vks)
    {
        if (vks.Count == 0)
            return;

        lock (_heldLock)
        {
            for (int i = vks.Count - 1; i >= 0; i--)
            {
                ushort vk = vks[i];
                SendKey(vk, keyUp: true);
                _heldVks.Remove(vk);
            }
        }
    }

    public void SendMouseButtonDown(BlockedMouseButtons button)
    {
        lock (_heldLock)
        {
            if (button == BlockedMouseButtons.Left)
            {
                SendMouse(MOUSEEVENTF_LEFTDOWN, 0);
                _heldMouse |= BlockedMouseButtons.Left;
            }
            else if (button == BlockedMouseButtons.Right)
            {
                SendMouse(MOUSEEVENTF_RIGHTDOWN, 0);
                _heldMouse |= BlockedMouseButtons.Right;
            }
        }
    }

    public void SendMouseButtonUp(BlockedMouseButtons button)
    {
        lock (_heldLock)
        {
            if (button == BlockedMouseButtons.Left)
            {
                SendMouse(MOUSEEVENTF_LEFTUP, 0);
                _heldMouse &= ~BlockedMouseButtons.Left;
            }
            else if (button == BlockedMouseButtons.Right)
            {
                SendMouse(MOUSEEVENTF_RIGHTUP, 0);
                _heldMouse &= ~BlockedMouseButtons.Right;
            }
        }
    }

    public void SendMouseWheel(int delta)
    {
        SendMouse(MOUSEEVENTF_WHEEL, unchecked((uint)delta));
    }

    public void ReleaseAllHeldInputs()
    {
        lock (_heldLock)
        {
            foreach (ushort vk in _heldVks.ToArray())
            {
                try { SendKey(vk, keyUp: true); } catch { }
            }
            _heldVks.Clear();

            if ((_heldMouse & BlockedMouseButtons.Left) != 0)
            {
                try { SendMouse(MOUSEEVENTF_LEFTUP, 0); } catch { }
            }
            if ((_heldMouse & BlockedMouseButtons.Right) != 0)
            {
                try { SendMouse(MOUSEEVENTF_RIGHTUP, 0); } catch { }
            }
            _heldMouse = BlockedMouseButtons.None;
        }
    }

    public (List<ushort> ReleasedVks, BlockedMouseButtons ReleasedMouse) ReleaseAndCapturePhysicalInputs(
        ushort[] vks,
        BlockedMouseButtons mouse,
        bool blockAll)
    {
        var releasedVks = new List<ushort>();
        var releasedMouse = BlockedMouseButtons.None;
        int emergencyVk = Volatile.Read(ref _emergencyVk);

        IEnumerable<ushort> candidates = blockAll
            ? Enumerable.Range(1, 254).Select(i => (ushort)i)
            : vks;

        var seen = new HashSet<ushort>();
        foreach (ushort vk in candidates)
        {
            if (vk == emergencyVk || !seen.Add(vk))
                continue;

            bool trackedDown = vk < _physicalKeyDown.Length && Volatile.Read(ref _physicalKeyDown[vk]) != 0;
            bool osDown = (GetAsyncKeyState(vk) & 0x8000) != 0;
            if (!trackedDown && !osDown)
                continue;

            SendKey(vk, keyUp: true);
            if (trackedDown)
                releasedVks.Add(vk);
        }

        bool checkLeft = blockAll || (mouse & BlockedMouseButtons.Left) != 0;
        bool checkRight = blockAll || (mouse & BlockedMouseButtons.Right) != 0;
        int trackedMouse = Volatile.Read(ref _physicalMouseDown);

        if (checkLeft)
        {
            bool trackedLeft = (trackedMouse & (int)BlockedMouseButtons.Left) != 0;
            if (trackedLeft || (GetAsyncKeyState(0x01) & 0x8000) != 0)
            {
                SendMouse(MOUSEEVENTF_LEFTUP, 0);
                if (trackedLeft)
                    releasedMouse |= BlockedMouseButtons.Left;
            }
        }

        if (checkRight)
        {
            bool trackedRight = (trackedMouse & (int)BlockedMouseButtons.Right) != 0;
            if (trackedRight || (GetAsyncKeyState(0x02) & 0x8000) != 0)
            {
                SendMouse(MOUSEEVENTF_RIGHTUP, 0);
                if (trackedRight)
                    releasedMouse |= BlockedMouseButtons.Right;
            }
        }

        return (releasedVks, releasedMouse);
    }

    public void RestorePhysicalInputs(IReadOnlyList<ushort> releasedVks, BlockedMouseButtons releasedMouse)
    {
        if (_disposed)
            return;

        foreach (ushort vk in releasedVks)
        {
            if (vk < _physicalKeyDown.Length && Volatile.Read(ref _physicalKeyDown[vk]) != 0)
                SendKey(vk, keyUp: false);
        }

        int trackedMouse = Volatile.Read(ref _physicalMouseDown);
        if ((releasedMouse & BlockedMouseButtons.Left) != 0 && (trackedMouse & (int)BlockedMouseButtons.Left) != 0)
            SendMouse(MOUSEEVENTF_LEFTDOWN, 0);

        if ((releasedMouse & BlockedMouseButtons.Right) != 0 && (trackedMouse & (int)BlockedMouseButtons.Right) != 0)
            SendMouse(MOUSEEVENTF_RIGHTDOWN, 0);
    }

    private static void SendKey(ushort vk, bool keyUp)
    {
        uint flags = keyUp ? KEYEVENTF_KEYUP : 0;
        if (IsExtendedKey(vk))
            flags |= KEYEVENTF_EXTENDEDKEY;

        ushort scan = (ushort)MapVirtualKey(vk, MAPVK_VK_TO_VSC);

        var input = new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = vk,
                    wScan = scan,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    private static void SendMouse(uint flags, uint mouseData)
    {
        var input = new INPUT
        {
            type = INPUT_MOUSE,
            U = new InputUnion
            {
                mi = new MOUSEINPUT
                {
                    dx = 0,
                    dy = 0,
                    mouseData = mouseData,
                    dwFlags = flags,
                    time = 0,
                    dwExtraInfo = IntPtr.Zero
                }
            }
        };

        SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    private static bool IsExtendedKey(ushort vk) => vk is 0x25 or 0x26 or 0x27 or 0x28; // arrows

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);

            // Mindig átengedjük a saját SendInput által küldött eseményeket
            if ((info.flags & LLKHF_INJECTED) == 0)
            {
                ushort vk = (ushort)info.vkCode;
                if (vk < _physicalKeyDown.Length)
                {
                    if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
                        Volatile.Write(ref _physicalKeyDown[vk], 1);
                    else if (msg is WM_KEYUP or WM_SYSKEYUP)
                        Volatile.Write(ref _physicalKeyDown[vk], 0);
                }

                int emergencyVk = Volatile.Read(ref _emergencyVk);

                // Vészfék gyorsbillentyű soha nem tiltható le
                if (emergencyVk != 0 && vk == emergencyVk)
                {
                    if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
                    {
                        if (!Volatile.Read(ref _emergencyKeyDown))
                        {
                            Volatile.Write(ref _emergencyKeyDown, true);
                            ThreadPool.QueueUserWorkItem(_ => EmergencyHotkeyPressed?.Invoke());
                        }
                    }
                    else if (msg is WM_KEYUP or WM_SYSKEYUP)
                    {
                        Volatile.Write(ref _emergencyKeyDown, false);
                    }

                    return CallNextHookEx(_kbHookId, nCode, wParam, lParam);
                }

                if (Volatile.Read(ref _blockAllInput))
                    return (IntPtr)1;

                ushort[] blocked = Volatile.Read(ref _blockedVks);
                if (blocked.Length > 0 && Array.IndexOf(blocked, vk) >= 0)
                    return (IntPtr)1;
            }
        }

        return CallNextHookEx(_kbHookId, nCode, wParam, lParam);
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);

            if ((info.flags & LLMHF_INJECTED) == 0)
            {
                if (msg == WM_LBUTTONDOWN)
                    Interlocked.Or(ref _physicalMouseDown, (int)BlockedMouseButtons.Left);
                else if (msg == WM_LBUTTONUP)
                    Interlocked.And(ref _physicalMouseDown, ~(int)BlockedMouseButtons.Left);
                else if (msg == WM_RBUTTONDOWN)
                    Interlocked.Or(ref _physicalMouseDown, (int)BlockedMouseButtons.Right);
                else if (msg == WM_RBUTTONUP)
                    Interlocked.And(ref _physicalMouseDown, ~(int)BlockedMouseButtons.Right);

                if (Volatile.Read(ref _blockAllInput))
                {
                    if (msg is WM_LBUTTONDOWN or WM_LBUTTONUP or WM_RBUTTONDOWN or WM_RBUTTONUP or WM_MOUSEWHEEL)
                        return (IntPtr)1;
                }
                else
                {
                    var blocked = (BlockedMouseButtons)Volatile.Read(ref _blockedMouse);
                    if (blocked != BlockedMouseButtons.None)
                    {
                        if ((blocked & BlockedMouseButtons.Left) != 0 && msg is WM_LBUTTONDOWN or WM_LBUTTONUP)
                            return (IntPtr)1;
                        if ((blocked & BlockedMouseButtons.Right) != 0 && msg is WM_RBUTTONDOWN or WM_RBUTTONUP)
                            return (IntPtr)1;
                        if ((blocked & BlockedMouseButtons.Scroll) != 0 && msg == WM_MOUSEWHEEL)
                            return (IntPtr)1;
                    }
                }
            }
        }

        return CallNextHookEx(_mouseHookId, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;

        ClearBlockedInputs();
        ReleaseAllHeldInputs();
        UninstallHooks();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint uCode, uint uMapType);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

    [DllImport("user32.dll")]
    private static extern int GetWindowTextLength(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}

