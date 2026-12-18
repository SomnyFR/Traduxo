using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Traduxo.Engine;

public sealed record CatalogPack(string Code, string Name, string File)
{
    public override string ToString() => Name;
}

public sealed record CatalogGame(string Id, string Name, string DataFolder, List<CatalogPack> Languages);

/// <summary>
/// Traductions publiées sur la branche « traductions » du dépôt : index.json + un CSV « Key,&lt;code&gt; » par jeu et par langue.
/// Un paquet ne contient que nos traductions ; le patch complet est refait chez chacun à partir de son propre jeu.
/// </summary>
public static class Catalog
{
    public const string BaseUrl = "https://raw.githubusercontent.com/SomnyFR/Traduxo/traductions/";
    public const string BackupFile = "strings.loc.avant-traduxo";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private sealed record Index(List<CatalogGame> Games);

    public static List<CatalogGame> Parse(string json) => JsonSerializer.Deserialize<Index>(json, Json)?.Games ?? [];

    public static async Task<List<CatalogGame>> LoadAsync() => Parse(await Http.GetStringAsync(BaseUrl + "index.json"));

    public static Task<string> DownloadAsync(CatalogPack pack) => Http.GetStringAsync(BaseUrl + pack.File);

    /// <summary>Le jeu du catalogue installé dans ce dossier, reconnu à son dossier de données (ex. « Lost and Found Co_Data »).</summary>
    public static CatalogGame? Match(IEnumerable<CatalogGame> catalog, string gameFolder) =>
        catalog.FirstOrDefault(g => Directory.Exists(Path.Combine(gameFolder, g.DataFolder)));

    /// <summary>Base du jeu + traductions du paquet : le strings.loc complet, vérifié par aller-retour comme le jeu le relira.</summary>
    public static (string Loc, int Applied, List<string> Unknown) Build(I2Source source, string packCsv, string code)
    {
        var pack = WorkCsv.Parse(packCsv);
        if (pack.Count == 0 || pack[0].Length < 2 || pack[0][0] != "Key" || pack[0][1] != code)
            throw new InvalidDataException(L.F("Paquet de traduction illisible (en-tête « Key,{0} » attendu).", code));
        var headers = source.Headers;
        var col = WorkCsv.Column(headers, code);
        var rows = source.Rows;
        var byKey = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var r in rows) byKey.TryAdd(r[0], r);
        var unknown = new List<string>();
        var applied = 0;
        foreach (var p in pack.Skip(1).Where(p => p.Length >= 2))
        {
            if (byKey.TryGetValue(p[0], out var row)) { row[col] = p[1]; applied++; }
            else unknown.Add(p[0]);   // texte retiré par une mise à jour du jeu
        }
        var loc = LocFile.Build(headers, rows, LocFile.NextTimestamp(source.Version));
        var (errors, _) = LocFile.RoundTrip(loc, headers, rows, source.Version);
        if (errors.Count > 0)
            throw new InvalidDataException(L.T("Traduction refusée, le jeu la lirait mal : ") + string.Join(" ; ", errors.Take(3)));
        return (loc, applied, unknown);
    }

    public static string Hash(byte[] data) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data));
    public static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));

    public static string LocPath(string dataDir) => Path.Combine(dataDir, "StreamingAssets", Workflow.OutputFile);

    /// <summary>Écrit le patch dans le jeu. Un strings.loc qui n'est pas de Traduxo est mis de côté et sera rendu à la désinstallation.</summary>
    public static void Install(string dataDir, string loc, bool replacesOurs)
    {
        var path = LocPath(dataDir);
        var backup = Path.Combine(Path.GetDirectoryName(path)!, BackupFile);
        try
        {
            if (File.Exists(path) && !replacesOurs && !File.Exists(backup)) File.Move(path, backup);
            var temp = path + ".tmp";
            File.WriteAllText(temp, loc, new UTF8Encoding(false));
            File.Move(temp, path, overwrite: true);   // jamais de patch à moitié écrit
        }
        catch (UnauthorizedAccessException)
        {
            throw new IOException(L.F("Windows refuse d'écrire dans le dossier du jeu ({0}). Relancez Traduxo en tant qu'administrateur.", Path.GetDirectoryName(path)));
        }
    }

    /// <summary>Retire le patch ; renvoie vrai si le strings.loc d'avant Traduxo a été remis.</summary>
    public static bool Uninstall(string dataDir)
    {
        var path = LocPath(dataDir);
        var backup = Path.Combine(Path.GetDirectoryName(path)!, BackupFile);
        File.Delete(path);
        if (!File.Exists(backup)) return false;
        File.Move(backup, path);
        return true;
    }
}
