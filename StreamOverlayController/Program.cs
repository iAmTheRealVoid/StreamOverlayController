namespace StreamOverlayController;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var app = new System.Windows.Application
        {
            ShutdownMode = System.Windows.ShutdownMode.OnMainWindowClose
        };

        var mainWindow = new MainWindow();
        app.MainWindow = mainWindow;

        if (!mainWindow.ShouldStartMinimized)
        {
            mainWindow.Show();
        }

        app.Run();
    }
}