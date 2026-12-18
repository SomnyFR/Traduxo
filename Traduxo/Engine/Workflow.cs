using System.IO;

namespace Traduxo.Engine;

public sealed record ExtractResult(int Terms, int Languages, string Version, string SourceFile, int Missing, int Identical, string WorkCsv, string TodoCsv);
public sealed record TagIssue(string Key, string Source, string Translation, List<string> Missing, List<string> Extra);
public sealed record CheckResult(List<TagIssue> Issues, int Missing, int Translated);
public sealed record BuildResult(bool Ok, string? OutputFile, List<string> Errors, List<string> Losses, string InstallPath);

/// <summary>Les quatre étapes : détecter, extraire, contrôler, produire le patch. Ne modifie jamais le dossier du jeu.</summary>
public static class Workflow
{
    public const string WorkFile = "travail.csv";
    public static string TodoFile(string dst) => $"a_traduire_{dst}.csv";   // une liste par langue cible
    public const string OutputFile = "strings.loc";

    public static I2Source LoadSource(Detection detection, IProgress<string>? progress = null)
    {
        if (!detection.Supported || detection.DataDir == null)
            throw new NotSupportedException($"{detection.Engine} : pas encore pris en charge.");
        return I2Source.Find(detection.DataDir, progress)
               ?? throw new InvalidDataException("Base I2 « I2Languages » introuvable dans les fichiers Unity du jeu.");
    }

    /// <summary>Langue source par défaut : l'anglais s'il existe, sinon la première langue du jeu.</summary>
    public static string SourceCode(IReadOnlyList<string> headers) =>
        headers.Select(WorkCsv.Code).FirstOrDefault(c => c == "en") ?? WorkCsv.Code(headers[0]);

    public static ExtractResult Extract(I2Source source, string workDir, string src, string dst)
    {
        Directory.CreateDirectory(workDir);
        var headers = source.Headers;
        var rows = source.Rows;
        var work = Path.Combine(workDir, WorkFile);
        if (File.Exists(work)) File.Copy(work, work + ".bak", overwrite: true);   // ne jamais écraser une traduction en cours sans copie
        WorkCsv.Write(work, headers, rows);
        var (todoPath, missing, identical) = WriteTodo(headers, rows, workDir, src, dst);
        return new ExtractResult(rows.Count, headers.Length, source.Version, source.File, missing, identical, work, todoPath);
    }

    /// <summary>Refait la liste « à traduire » d'une langue à partir du fichier de travail (traductions en cours comprises).</summary>
    public static string Todo(string workCsv, string src, string dst)
    {
        var (headers, rows) = WorkCsv.Read(workCsv);
        return WriteTodo(headers, rows, Path.GetDirectoryName(workCsv)!, src, dst).Path;
    }

    private static (string Path, int Missing, int Identical) WriteTodo(string[] headers, List<string[]> rows, string workDir, string src, string dst)
    {
        int s = WorkCsv.Column(headers, src), d = WorkCsv.Column(headers, dst);
        var todo = rows.Select(r => (Row: r, Status: WorkCsv.Status(r, s, d))).Where(x => x.Status != null).ToList();
        var path = Path.Combine(workDir, TodoFile(dst));
        WorkCsv.Write(path, ["Statut", headers[s - 2], headers[d - 2]],
            todo.Select(x => new[] { x.Row[0], x.Row[1], x.Status!, x.Row[s], x.Row[d] }));
        var missing = todo.Count(x => x.Status == "manquant");
        return (path, missing, todo.Count - missing);
    }

    public static CheckResult Check(string workCsv, string src, string dst)
    {
        var (headers, rows) = WorkCsv.Read(workCsv);
        int s = WorkCsv.Column(headers, src), d = WorkCsv.Column(headers, dst);
        var issues = new List<TagIssue>();
        int missing = 0, translated = 0;
        foreach (var r in rows)
        {
            if (WorkCsv.Status(r, s, d) == "manquant") missing++;
            if (r[1] != "Text" || r[s].Length == 0 || r[d].Length == 0) continue;
            translated++;
            var (m, e) = Tags.Diff(r[s], r[d], src, dst);
            if (m.Count > 0 || e.Count > 0) issues.Add(new TagIssue(r[0], r[s], r[d], m, e));
        }
        return new CheckResult(issues, missing, translated);
    }

    public static BuildResult Build(I2Source source, Detection detection, string workCsv, string outputFile)
    {
        var install = Path.Combine(detection.DataDir!, "StreamingAssets", OutputFile);
        var (headers, rows) = WorkCsv.Read(workCsv);
        // Le jeu remplace TOUTE sa base par ce fichier : un terme ou une langue oublié serait perdu.
        if (!headers.SequenceEqual(source.Headers))
            return Fail("Les colonnes de langues du CSV ne correspondent pas à la base du jeu : refaites l'extraction.");
        var keys = rows.Select(r => r[0]).ToHashSet(StringComparer.Ordinal);
        var absent = source.Terms.Where(t => !keys.Contains(t.Key)).Select(t => t.Key).ToList();
        if (absent.Count > 0)
            return Fail($"{absent.Count} termes du jeu absents du CSV (ex. {string.Join(", ", absent.Take(3))}) : patch annulé.");
        var full = Path.GetFullPath(outputFile);
        if (full.StartsWith(Path.GetFullPath(Path.GetDirectoryName(detection.DataDir!)!) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return Fail("Traduxo n'écrit jamais dans le dossier du jeu : choisissez une sortie ailleurs.");

        var loc = LocFile.Build(headers, rows, LocFile.NextTimestamp(source.Version));
        var (errors, losses) = LocFile.RoundTrip(loc, headers, rows, source.Version);
        if (errors.Count > 0) return new BuildResult(false, null, errors, losses, install);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, loc, new System.Text.UTF8Encoding(false));
        return new BuildResult(true, full, errors, losses, install);

        BuildResult Fail(string message) => new(false, null, [message], [], install);
    }
}
