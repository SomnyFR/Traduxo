using System.IO;
using System.Windows.Threading;
using Traduxo.Views;
using Velopack;

namespace Traduxo.Services;

/// <summary>
/// Mises à jour par les releases GitHub (Velopack), sur le modèle d'InputOS : recherche au démarrage et toutes les 4 h,
/// téléchargement puis installation seulement sur un clic. Exception : un correctif marqué
/// « &lt;!-- silencieux depuis X.Y.Z --&gt; » se télécharge seul et s'installe au lancement suivant.
/// </summary>
public sealed class UpdateService
{
    public const string Repository = "SomnyFR/Traduxo";

    private static readonly string SilentFile = Path.Combine(AppSettings.Folder, "maj-silencieuse.txt");
    private readonly GithubReleaseUpdateSource source = new($"https://api.github.com/repos/{Repository}/releases/latest");
    private readonly UpdateManager manager;
    private readonly CancellationTokenSource cancellation = new();
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromHours(4) };
    private UpdateInfo? available;
    private string? askedDownload, askedInstall;
    private bool busy;

    public string Status { get; private set; } = L.T("Recherche des mises à jour au démarrage. Rien n'est téléchargé sans votre accord.");
    public bool CanCheck => !busy && manager.IsInstalled;
    public bool CanDownload => !busy && available != null;
    public bool CanInstall => !busy && manager.UpdatePendingRestart != null;
    public string CurrentVersion => manager.IsInstalled ? manager.CurrentVersion!.ToString()
        : typeof(App).Assembly.GetName().Version?.ToString(3) ?? "?";
    public event EventHandler? Changed;

    public UpdateService() => manager = new UpdateManager(source);

    /// <summary>Au lancement, avant toute fenêtre. Vrai = fermer, Traduxo redémarre mis à jour.</summary>
    public static bool TryApplySilent()
    {
        try
        {
            if (!File.Exists(SilentFile)) return false;
            var version = File.ReadAllText(SilentFile).Trim();
            File.Delete(SilentFile);   // un seul essai : jamais de redémarrage en boucle si l'installation échoue
            var updates = new UpdateManager(new GithubReleaseUpdateSource($"https://api.github.com/repos/{Repository}/releases/latest"));
            if (!updates.IsInstalled || updates.UpdatePendingRestart is not { } pending || pending.Version.ToString() != version) return false;
            updates.WaitExitThenApplyUpdates(pending, silent: true, restart: true, []);
            return true;
        }
        catch (Exception) { return false; }   // Traduxo démarre normalement ; la mise à jour sera reproposée
    }

    public void Start()
    {
        timer.Tick += async (_, _) => await CheckAsync();
        timer.Start();
        _ = CheckAsync();
    }

    public async Task CheckAsync()
    {
        if (busy) return;
        if (!manager.IsInstalled)
        {
            SetStatus(L.T("Copie de développement : les mises à jour ne fonctionnent qu'avec la version installée."));
            return;
        }
        busy = true;
        SetStatus(L.T("Recherche d'une mise à jour…"));
        try
        {
            if (manager.UpdatePendingRestart is { } waiting)
            {
                SetStatus(ReadSilent() == waiting.Version.ToString()
                    ? L.F("Le correctif {0} s'installera au prochain lancement.", waiting.Version)
                    : L.F("La version {0} est téléchargée.", waiting.Version));
                if (ReadSilent() != waiting.Version.ToString()) OfferInstall();
                return;
            }
            available = await manager.CheckForUpdatesAsync();
            cancellation.Token.ThrowIfCancellationRequested();
            if (available == null) { SetStatus(L.T("Traduxo est à jour.")); return; }
            var version = available.TargetFullRelease.Version;
            if (source.SilentSince is { } since && manager.CurrentVersion >= since)
            {
                await manager.DownloadUpdatesAsync(available, null, cancellation.Token);
                Directory.CreateDirectory(AppSettings.Folder);
                File.WriteAllText(SilentFile, version.ToString());
                available = null;
                SetStatus(L.F("Le correctif {0} s'installera au prochain lancement.", version));
                return;
            }
            SetStatus(L.F("La version {0} de Traduxo est disponible.", version));
            OfferDownload(version.ToString());
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            SetStatus(L.T("Mise à jour indisponible pour le moment. Nouvelle vérification plus tard."));
        }
        finally
        {
            busy = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public async Task DownloadAsync()
    {
        if (busy || available is not { } update) return;
        busy = true;
        SetStatus(L.T("Téléchargement de la mise à jour…"));
        try
        {
            await manager.DownloadUpdatesAsync(update, p =>
                Application.Current.Dispatcher.BeginInvoke(() => SetStatus(L.F("Téléchargement de la mise à jour : {0} %", p))), cancellation.Token);
            available = null;
        }
        catch (OperationCanceledException) { return; }
        catch (Exception)
        {
            SetStatus(L.T("Le téléchargement a échoué. Réessayez depuis les paramètres."));
            return;
        }
        finally
        {
            busy = false;
            Changed?.Invoke(this, EventArgs.Empty);
        }
        OfferInstall();
    }

    public void Install()
    {
        if (busy || manager.UpdatePendingRestart is not { } pending) return;
        try { manager.ApplyUpdatesAndRestart(pending); }
        catch (Exception) { SetStatus(L.T("La mise à jour n'a pas pu s'installer. Réessayez ou réinstallez Traduxo.")); }
    }

    private void OfferDownload(string version)
    {
        if (askedDownload == version) return;
        askedDownload = version;
        new UpdateNoticeWindow(L.F("La version {0} de Traduxo est disponible. Voulez-vous la télécharger ?", version),
            L.T("Rien n'est téléchargé ni installé sans votre accord. Vous pourrez aussi le faire plus tard depuis les paramètres."),
            L.T("Plus tard"), L.T("Télécharger"), () => _ = DownloadAsync()).Show();
    }

    private void OfferInstall()
    {
        if (manager.UpdatePendingRestart is not { } pending) return;
        var version = pending.Version.ToString();
        SetStatus(L.F("La version {0} est téléchargée. Elle ne sera installée qu'à votre demande.", version));
        if (askedInstall == version) return;
        askedInstall = version;
        new UpdateNoticeWindow(L.F("La version {0} de Traduxo est téléchargée. Voulez-vous l'installer maintenant ?", version),
            L.T("Traduxo va redémarrer. Votre fichier de travail est enregistré sur le disque et ne sera pas touché."),
            L.T("Plus tard"), L.T("Installer"), Install).Show();
    }

    private static string? ReadSilent()
    {
        try { return File.Exists(SilentFile) ? File.ReadAllText(SilentFile).Trim() : null; }
        catch (Exception) { return null; }
    }

    public void Stop()
    {
        timer.Stop();
        cancellation.Cancel();
    }

    private void SetStatus(string status)
    {
        Status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
