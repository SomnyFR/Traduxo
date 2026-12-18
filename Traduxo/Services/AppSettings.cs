using System.IO;
using System.Text.Json;

namespace Traduxo.Services;

/// <summary>Traduction installée : empreintes du paquet publié et du strings.loc écrit, version de la base du jeu au moment de l'installation.</summary>
public sealed record InstalledTranslation(string Code, string PackHash, string GameVersion, string LocHash);

/// <summary>Réglages enregistrés dans %APPDATA%\Traduxo\reglages.json.</summary>
public sealed class AppSettings
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Traduxo");
    private static readonly string FilePath = Path.Combine(Folder, "reglages.json");

    public List<string> RecentGames { get; set; } = [];
    /// <summary>Langue cible choisie pour chaque jeu (dossier du jeu → code de langue, ex. « de »).</summary>
    public Dictionary<string, string> TargetLanguages { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Traductions installées par Traduxo (dossier du jeu → code de langue) : sert à ne jamais prendre le strings.loc d'un autre pour le nôtre.</summary>
    public Dictionary<string, InstalledTranslation> Translations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Ancien format (dossier du jeu → code, sans empreintes) : repris par la page du jeu, puis vidé.</summary>
    public Dictionary<string, string> InstalledTranslations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Affiche les outils de traduction (extraction, fichier de travail, patch) ; les joueurs n'en ont pas besoin.</summary>
    public bool TranslatorMode { get; set; }
    /// <summary>Langue de l'interface : « » (celle de Windows), « fr » ou « en ».</summary>
    public string UiLanguage { get; set; } = "";
    public string WorkRoot { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Traduxo");

    public static AppSettings Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new() : new(); }
        catch (Exception) { return new(); }   // réglages illisibles : on repart des valeurs par défaut
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { }   // un réglage non enregistré n'empêche pas de travailler
    }

    public void Remember(string game)
    {
        RecentGames.RemoveAll(g => string.Equals(g, game, StringComparison.OrdinalIgnoreCase));
        RecentGames.Insert(0, game);
        if (RecentGames.Count > 6) RecentGames.RemoveRange(6, RecentGames.Count - 6);
        Save();
    }

    /// <summary>Dossier de travail d'un jeu : Documents\Traduxo\&lt;nom du dossier du jeu&gt;.</summary>
    public string WorkDir(string game) => Path.Combine(WorkRoot, Path.GetFileName(Path.TrimEndingDirectorySeparator(game)));
}
