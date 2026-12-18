using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Traduxo.Engine;

/// <param name="Image">Jaquette fournie par le lanceur (fichier local ou adresse web), sinon null.</param>
public sealed record InstalledGame(string Name, string Launcher, string Folder, string? Image = null);

/// <summary>
/// Retrouve les jeux installés par les lanceurs (Steam, Epic, EA, Battle.net, GOG, Ubisoft, Rockstar, Riot, Amazon, Xbox, itch.io).
/// Lecture seule : registre et fichiers de configuration des lanceurs. Un lanceur absent ou illisible est ignoré.
/// </summary>
public static partial class GameLibrary
{
    public static List<InstalledGame> Scan()
    {
        var found = new List<InstalledGame>();
        foreach (var source in new Func<IEnumerable<InstalledGame>>[] { Steam, Epic, Gog, Ubisoft, FromUninstallKeys, Rockstar, EaKeys, Xbox, Itch })
        {
            try { found.AddRange(source()); }
            catch (Exception) { }   // un lanceur mal installé ne doit pas empêcher de lister les autres
        }
        // Un même dossier peut être annoncé par deux sources (ex. GTA V : Steam et Rockstar) : on garde la première.
        return found.Where(g => g.Folder.Length > 0 && Directory.Exists(g.Folder))
                    .Select(g => g with { Folder = Normalize(g.Folder), Name = g.Name.Trim() })
                    .DistinctBy(g => g.Folder, StringComparer.OrdinalIgnoreCase)
                    .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
    }

    private static string Normalize(string folder) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder.Replace('/', '\\')));

    // ---------------------------------------------------------------------------
    // STEAM : bibliothèques de libraryfolders.vdf, puis un appmanifest_*.acf par jeu
    // ---------------------------------------------------------------------------

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex VdfPath();

    private static readonly string[] SteamTools = ["Steamworks Common Redistributables", "Steam Linux Runtime", "Proton", "SteamVR"];

    private static IEnumerable<InstalledGame> Steam()
    {
        var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
                    ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string;
        if (steam == null) yield break;
        var libraries = new List<string> { steam };
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            libraries.AddRange(VdfPath().Matches(File.ReadAllText(vdf)).Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
        foreach (var library in libraries.Select(Normalize).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                var text = File.ReadAllText(acf);
                string? name = AcfValue(text, "name"), dir = AcfValue(text, "installdir");
                if (name == null || dir == null || SteamTools.Any(t => name.StartsWith(t, StringComparison.OrdinalIgnoreCase))) continue;
                yield return new InstalledGame(name, "Steam", Path.Combine(apps, "common", dir), SteamCover(steam, AcfValue(text, "appid")));
            }
        }
    }

    /// <summary>Jaquette portrait : celle du cache de Steam si elle y est, sinon celle de son serveur d'images.</summary>
    private static string? SteamCover(string steam, string? appId)
    {
        if (appId == null) return null;
        var cache = Path.Combine(steam, "appcache", "librarycache", appId);
        if (Directory.Exists(cache))
            foreach (var file in new[] { "library_600x900.jpg", "library_capsule.jpg" })
                if (Directory.EnumerateFiles(cache, file, SearchOption.AllDirectories).FirstOrDefault() is { } local) return local;
        return $"https://shared.steamstatic.com/store_item_assets/steam/apps/{appId}/library_600x900.jpg";
    }

    public static string? AcfValue(string acf, string key)
    {
        var m = Regex.Match(acf, $"\"{key}\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase);
        return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
    }

    // ---------------------------------------------------------------------------
    // EPIC : un fichier JSON .item par jeu installé
    // ---------------------------------------------------------------------------

    private static IEnumerable<InstalledGame> Epic()
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data");
        var dir = Path.Combine(data, "Manifests");
        if (!Directory.Exists(dir)) yield break;
        var covers = EpicCovers(Path.Combine(data, "Catalog", "catcache.bin"));
        foreach (var item in Directory.EnumerateFiles(dir, "*.item"))
        {
            using var json = JsonDocument.Parse(File.ReadAllText(item));
            var root = json.RootElement;
            if (root.TryGetProperty("bIsIncompleteInstall", out var inc) && inc.ValueKind == JsonValueKind.True) continue;
            // Les moteurs et logiciels (Unreal Engine…) ne sont pas des jeux.
            if (root.TryGetProperty("AppCategories", out var cats) && cats.ValueKind == JsonValueKind.Array
                && !cats.EnumerateArray().Any(c => c.GetString() == "games")) continue;
            var name = root.TryGetProperty("DisplayName", out var n) ? n.GetString() : null;
            var folder = root.TryGetProperty("InstallLocation", out var l) ? l.GetString() : null;
            var catalogId = root.TryGetProperty("CatalogItemId", out var c) ? c.GetString() : null;
            if (name != null && folder != null) yield return new InstalledGame(name, "Epic Games", folder, catalogId == null ? null : covers.GetValueOrDefault(catalogId));
        }
    }

    /// <summary>Jaquettes du cache catalogue du lanceur Epic (JSON en base64) : identifiant d'article → image portrait.</summary>
    private static Dictionary<string, string> EpicCovers(string catcache)
    {
        var covers = new Dictionary<string, string>();
        try
        {
            using var json = JsonDocument.Parse(Convert.FromBase64String(File.ReadAllText(catcache).Trim()));
            foreach (var item in json.RootElement.EnumerateArray())
            {
                if (!item.TryGetProperty("id", out var id) || !item.TryGetProperty("keyImages", out var images)) continue;
                var urls = new Dictionary<string, string>();   // un même type peut revenir plusieurs fois (captures d'écran)
                foreach (var i in images.EnumerateArray()) urls.TryAdd(i.GetProperty("type").GetString() ?? "", i.GetProperty("url").GetString() ?? "");
                if ((urls.GetValueOrDefault("DieselGameBoxTall") ?? urls.GetValueOrDefault("DieselGameBox")) is { Length: > 0 } url) covers[id.GetString()!] = url;
            }
        }
        catch (Exception) { }   // cache absent ou d'un autre format : pas de jaquette
        return covers;
    }

    // ---------------------------------------------------------------------------
    // REGISTRE : GOG, Ubisoft, Rockstar, EA, et les entrées « Programmes et fonctionnalités »
    // ---------------------------------------------------------------------------

    /// <summary>Sous-clés de HKLM\SOFTWARE\{path} dans les vues 64 et 32 bits.</summary>
    private static IEnumerable<RegistryKey> SubKeys(RegistryHive hive, string path)
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(hive, view);
            using var key = root.OpenSubKey(path);
            if (key == null) continue;
            foreach (var name in key.GetSubKeyNames())
                if (key.OpenSubKey(name) is { } sub) yield return sub;
        }
    }

    private static string? Str(RegistryKey key, string name) => key.GetValue(name) as string;

    private static IEnumerable<InstalledGame> Gog()
    {
        foreach (var k in SubKeys(RegistryHive.LocalMachine, @"SOFTWARE\GOG.com\Games"))
            using (k)
                if (Str(k, "gameName") is { } name && Str(k, "path") is { } path) yield return new InstalledGame(name, "GOG", path);
    }

    private static IEnumerable<InstalledGame> Ubisoft()
    {
        foreach (var k in SubKeys(RegistryHive.LocalMachine, @"SOFTWARE\Ubisoft\Launcher\Installs"))
            using (k)
            {
                if (Str(k, "InstallDir") is not { } dir) continue;
                var id = Path.GetFileName(k.Name);
                var name = Registry.GetValue($@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Uplay Install {id}", "DisplayName", null) as string
                           ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(dir.Replace('/', '\\')));
                yield return new InstalledGame(name, "Ubisoft Connect", dir);
            }
    }

    private static readonly string[] RockstarTools = ["Launcher", "Rockstar Games Social Club", "Social Club"];

    private static IEnumerable<InstalledGame> Rockstar()
    {
        foreach (var k in SubKeys(RegistryHive.LocalMachine, @"SOFTWARE\Rockstar Games"))
            using (k)
            {
                var name = Path.GetFileName(k.Name);
                // Seul « InstallFolder » désigne une installation Rockstar ; « InstallFolderSteam/Epic » renvoie aux autres lanceurs.
                if (!RockstarTools.Contains(name) && Str(k, "InstallFolder") is { } dir) yield return new InstalledGame(name, "Rockstar", dir);
            }
    }

    private static IEnumerable<InstalledGame> EaKeys()
    {
        foreach (var path in new[] { @"SOFTWARE\EA Games", @"SOFTWARE\Electronic Arts" })
            foreach (var k in SubKeys(RegistryHive.LocalMachine, path))
                using (k)
                    if (Str(k, "Install Dir") is { } dir) yield return new InstalledGame(Str(k, "DisplayName") ?? Path.GetFileName(k.Name), "EA app", dir);
    }

    /// <summary>Lanceurs qui n'ont pas de liste à eux : on reconnaît leurs jeux dans les entrées de désinstallation.</summary>
    private static IEnumerable<InstalledGame> FromUninstallKeys()
    {
        const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var keys = SubKeys(RegistryHive.LocalMachine, Uninstall).Concat(SubKeys(RegistryHive.CurrentUser, Uninstall));
        foreach (var k in keys)
            using (k)
            {
                string? name = Str(k, "DisplayName"), folder = Str(k, "InstallLocation");
                if (name == null || string.IsNullOrWhiteSpace(folder)) continue;
                var launcher = UninstallLauncher(name, Str(k, "Publisher") ?? "", Str(k, "UninstallString") ?? "");
                if (launcher != null) yield return new InstalledGame(name, launcher, folder);
            }
    }

    private static readonly string[] LauncherApps = ["EA app", "Origin", "Battle.net", "Riot Client", "Riot Vanguard", "Amazon Games", "Ubisoft Connect", "Rockstar Games Launcher"];

    public static string? UninstallLauncher(string name, string publisher, string uninstall)
    {
        if (LauncherApps.Any(a => name.StartsWith(a, StringComparison.OrdinalIgnoreCase))) return null;
        if (uninstall.Contains("Amazon Game Remover", StringComparison.OrdinalIgnoreCase)) return "Amazon Games";
        if (uninstall.Contains("RiotClientServices", StringComparison.OrdinalIgnoreCase)) return "Riot";
        if (publisher.Contains("Blizzard", StringComparison.OrdinalIgnoreCase)) return "Battle.net";
        if (publisher.Contains("Electronic Arts", StringComparison.OrdinalIgnoreCase)) return "EA app";
        return null;
    }

    // ---------------------------------------------------------------------------
    // DOSSIERS : Xbox (X:\XboxGames\<jeu>\Content) et itch.io (%APPDATA%\itch\apps\<jeu>)
    // ---------------------------------------------------------------------------

    private static IEnumerable<InstalledGame> Xbox()
    {
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            var root = Path.Combine(drive.RootDirectory.FullName, "XboxGames");
            if (!Directory.Exists(root)) continue;
            // Un jeu Xbox a ses fichiers dans <jeu>\Content ; les autres dossiers (GameSave…) n'en sont pas.
            foreach (var dir in Directory.EnumerateDirectories(root))
                if (Directory.Exists(Path.Combine(dir, "Content")))
                    yield return new InstalledGame(Path.GetFileName(dir), "Xbox", Path.Combine(dir, "Content"));
        }
    }

    private static IEnumerable<InstalledGame> Itch()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "itch", "apps");
        if (!Directory.Exists(root)) yield break;
        foreach (var dir in Directory.EnumerateDirectories(root))
            yield return new InstalledGame(Path.GetFileName(dir), "itch.io", dir);
    }
}
