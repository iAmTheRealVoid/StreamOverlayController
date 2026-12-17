using System.Threading;
using System.Windows;

namespace StreamOverlayController;

internal static class Program
{
    private const string MutexName = @"Global\StreamOverlayController_SingleInstance_Mutex";

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            System.Windows.MessageBox.Show(
                "A Stream Overlay Controller már fut a háttérben (ellenőrizd a tálcát / értesítési területet).",
                "Stream Overlay Controller",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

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