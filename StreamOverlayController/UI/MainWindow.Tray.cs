namespace StreamOverlayController;

public partial class MainWindow
{
    private void InitializeSystemTrayIcon()
    {
        Icon appIcon;
        try
        {
            string icoPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            appIcon = File.Exists(icoPath) ? new Icon(icoPath) : SystemIcons.Application;
        }
        catch
        {
            appIcon = SystemIcons.Application;
        }

        var menu = new System.Windows.Forms.ContextMenuStrip
        {
            Renderer = new DarkTrayMenuRenderer(),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            AutoSize = true,
            Padding = new Padding(2, 4, 2, 4)
        };

        var openItem = new ToolStripMenuItem(AppLocalization.Get("tray_open"), null, (_, _) => RestoreFromSystemTray())
        {
            ForeColor = System.Drawing.Color.FromArgb(248, 250, 252),
            Font = new Font("Segoe UI", 10f, System.Drawing.FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12, 6, 12, 6)
        };

        var exitItem = new ToolStripMenuItem(AppLocalization.Get("tray_exit"), null, (_, _) => ExitApplicationCompletely())
        {
            ForeColor = System.Drawing.Color.FromArgb(248, 113, 113),
            Font = new Font("Segoe UI", 10f, System.Drawing.FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            Padding = new Padding(12, 6, 12, 6)
        };

        menu.HandleCreated += (_, _) => TryApplyWin11RoundedCorner(menu.Handle);
        menu.Opening += (_, _) =>
        {
            openItem.Text = AppLocalization.Get("tray_open");
            exitItem.Text = AppLocalization.Get("tray_exit");
        };
        menu.Opened += (_, _) =>
        {
            TryApplyWin11RoundedCorner(menu.Handle);
            ApplyRoundedRegionFallback((System.Windows.Forms.ContextMenuStrip)menu, 10);
        };

        menu.Items.Add(openItem);
        menu.Items.Add(exitItem);

        _trayIcon = new NotifyIcon
        {
            Icon = appIcon,
            Text = "Stream Overlay Controller",
            ContextMenuStrip = menu,
            Visible = false
        };
        _trayIcon.DoubleClick += (_, _) => RestoreFromSystemTray();
    }

    private static void TryApplyWin11RoundedCorner(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            return;

        try
        {
            const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
            const int DWMWCP_ROUND = 2;
            int preference = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
        }
    }

    private static void ApplyRoundedRegionFallback(System.Windows.Forms.Control ctrl, int radius)
    {
        if (ctrl.Width <= 0 || ctrl.Height <= 0)
            return;

        try
        {
            using var path = CreateRoundedRectanglePath(0, 0, ctrl.Width, ctrl.Height, radius);
            var oldRegion = ctrl.Region;
            ctrl.Region = new System.Drawing.Region(path);
            oldRegion?.Dispose();
        }
        catch
        {
        }
    }

    private static System.Drawing.Drawing2D.GraphicsPath CreateRoundedRectanglePath(float x, float y, float w, float h, float r)
    {
        float d = r * 2f;
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private sealed class DarkTrayMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly System.Drawing.Color BgColor = System.Drawing.Color.FromArgb(24, 24, 28);
        private static readonly System.Drawing.Color HoverColor = System.Drawing.Color.FromArgb(42, 42, 48);
        private static readonly System.Drawing.Color BorderColor = System.Drawing.Color.FromArgb(63, 63, 70);
        private static readonly System.Drawing.Color AccentColor = System.Drawing.Color.FromArgb(56, 189, 248);

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var brush = new System.Drawing.SolidBrush(BgColor);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new System.Drawing.Pen(BorderColor, 1f);
            using var path = CreateRoundedRectanglePath(0.5f, 0.5f, e.AffectedBounds.Width - 1.5f, e.AffectedBounds.Height - 1.5f, 10f);
            e.Graphics.DrawPath(pen, path);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var cr = e.Item.ContentRectangle;
            var rect = new System.Drawing.RectangleF(cr.X + 4, cr.Y + 2, cr.Width - 9, cr.Height - 4);
            if (e.Item.Selected)
            {
                using var fill = new System.Drawing.SolidBrush(HoverColor);
                using var pen = new System.Drawing.Pen(AccentColor, 1.2f);
                using var path = CreateRoundedRectanglePath(rect.X, rect.Y, rect.Width, rect.Height, 6f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }
            else
            {
                using var fill = new System.Drawing.SolidBrush(BgColor);
                e.Graphics.FillRectangle(fill, cr);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var textRect = new System.Drawing.Rectangle(14, -2, e.Item.Width - 18, e.Item.Height);
            TextRenderer.DrawText(
                e.Graphics,
                e.Text,
                e.TextFont,
                textRect,
                e.TextColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new System.Drawing.Pen(System.Drawing.Color.FromArgb(45, 45, 52), 1f);
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }
    }

    private void HideToSystemTray()
    {
        Hide();
        ShowInTaskbar = false;

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = true;
            _trayIcon.ShowBalloonTip(
                2000,
                "Stream Overlay Controller",
                AppLocalization.Get("tray_minimized_tip"),
                ToolTipIcon.Info);
        }
    }

    private void RestoreFromSystemTray()
    {
        ShowInTaskbar = true;
        Show();
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApplicationCompletely()
    {
        _isExplicitExit = true;
        Close();
    }

}
