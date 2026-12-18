using System.Windows;
using System.Windows.Interop;
using Traduxo.Services;
using Traduxo.Views;

namespace Traduxo;

public partial class App : Application
{
    public UpdateService? Updates { get; private set; }

    private Mutex? singleInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Une seule instance : deux Traduxo écriraient le même fichier de travail.
        singleInstance = new Mutex(true, "Traduxo.InstanceUnique", out var first);
        if (!first)
        {
            Shutdown();
            return;
        }

        // Correctif silencieux en attente : l'installer avant toute fenêtre.
        if (UpdateService.TryApplySilent())
        {
            Shutdown();
            return;
        }

        // Barre de titre fondue dans le haut du dégradé, sur toutes les fenêtres (Windows 11 ; ignoré sinon).
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) => ApplyDarkTitleBar((Window)sender)));

        L.Set(Services.AppSettings.Load().UiLanguage);
        try
        {
            var main = new MainWindow();
            MainWindow = main;
            main.Show();
            Updates = new UpdateService();
            main.AttachUpdates(Updates);
            Updates.Start();
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.ToString(), L.T("Erreur au démarrage de Traduxo"), MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private static void ApplyDarkTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        int dark = 1, caption = 0x0040130B /* #0B1340 en BGR, comme le haut du fond */, text = 0x00FFF7F5;
        DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
        DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
        DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Updates?.Stop();
        singleInstance?.Dispose();
        base.OnExit(e);
    }
}
