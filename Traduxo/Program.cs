namespace Traduxo;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Rien ne s'installe sans un clic (sauf correctif silencieux, voir UpdateService).
        Velopack.VelopackApp.Build().SetAutoApplyOnStartup(false).Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
