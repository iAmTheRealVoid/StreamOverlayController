using System.Windows;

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

        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Styles/OverlayTheme.xaml", UriKind.Absolute)
        });

        var mainWindow = new MainWindow();
        app.MainWindow = mainWindow;

        if (!mainWindow.ShouldStartMinimized)
        {
            mainWindow.Show();
        }

        app.Run();
    }
}