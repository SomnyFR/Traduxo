using System.IO;
using Traduxo.Engine;

namespace Traduxo.Tests;

public class ObfuscationTests
{
    // Valeur renvoyée par I2.Loc.StringObfucator.Encode du jeu (.NET), emoji compris.
    private const string Reference = "wp9YIlhGw4zCu3pGw6XDscOLasKAw5UOeBTwl5m3wrjCnMKOeg==";

    [Fact]
    public void EncodeCommeLeJeu()
    {
        Assert.Equal(Reference, LocFile.Encode("Bonjour <w=0.3> é 😀 {0}"));
        Assert.Equal("Bonjour <w=0.3> é 😀 {0}", LocFile.Decode(Reference));
    }
}

public class GameCsvTests
{
    private static readonly string[] Headers = ["English [en]", "Français [fr]"];

    private static (List<string> Errors, List<string> Losses) RoundTrip(List<string[]> rows) =>
        LocFile.RoundTrip(LocFile.Build(Headers, rows, "12/31/26 - 00:00:00"), Headers, rows, "12/11/26 - 06:10:21");

    [Fact]
    public void CasPieges()
    {
        string[] values = ["dit \"salut\"", "\",", "a,b", "ligne1\nligne2", "\"début", "fin\"", "x\"\",y",
                           "<waitfor=0.3>@kit: {0}", "retour\r\nwindows", " espace ", "😀"];
        var rows = values.Select((v, i) => new[] { $"Cat/k{i}", "Text", v, v }).ToList();
        var (errors, losses) = RoundTrip(rows);
        Assert.Empty(errors);
        Assert.Empty(losses);
    }

    [Fact]
    public void Fuzz()
    {
        var rnd = new Random(42);
        const string alphabet = "ab ,\"\n-é<>{}[]/";
        string Next() => new(Enumerable.Range(0, rnd.Next(0, 13)).Select(_ => alphabet[rnd.Next(alphabet.Length)]).ToArray());
        var rows = Enumerable.Range(0, 5000).Select(i => new[] { $"Cat/k{i}", "Text", Next(), Next() }).ToList();
        var (errors, _) = RoundTrip(rows);
        Assert.Empty(errors);   // seules pertes possibles : « - » et cellules faites uniquement de guillemets
    }

    [Fact]
    public void PertesConnues()
    {
        var (errors, losses) = RoundTrip([["k1", "Text", "-", "\""], ["k2", "Text", "\"\"", "ok"]]);
        Assert.Empty(errors);
        Assert.Equal(3, losses.Count);
    }

    [Fact]
    public void HorodatageTropVieuxDetecte()
    {
        string[] headers = ["English [en]"];
        List<string[]> rows = [["k", "Text", "x"]];
        var (errors, _) = LocFile.RoundTrip(LocFile.Build(headers, rows, "01/01/20 - 00:00:00"), headers, rows, "12/11/26 - 06:10:21");
        Assert.Contains(errors, e => e.Contains("Horodatage"));
    }

    [Fact]
    public void ProchainHorodatage() =>
        Assert.Equal("12/11/26 - 06:10:22", LocFile.NextTimestamp("12/11/26 - 06:10:21", new DateTime(2020, 1, 1)));

    [Fact]
    public void NormalisationDesCles()
    {
        Assert.Equal("_Editor/_Feedback/Undo", LocFile.ValidTerm("_Editor/_Feedback/Undo"));
        Assert.Equal("Titre", LocFile.ValidTerm("Default/Titre"));
        Assert.Equal("a b/c", LocFile.ValidTerm("  a   b\\c "));
        Assert.Equal("ab c", LocFile.ValidTerm("a<tag>b%c"));
    }
}

public class TagTests
{
    [Fact]
    public void Identiques()
    {
        var (m, e) = Tags.Diff("@kit: <waitfor=0.3>Hello {0}, see <style=\"Instapix_en\">Instapix</style>!",
                               "@kit: <waitfor=0.3>Salut {0}, regarde <style=\"Instapix_fr\">Instapix</style> !", "en", "fr");
        Assert.Empty(m);
        Assert.Empty(e);
    }

    [Fact]
    public void Differences()
    {
        var (m, e) = Tags.Diff("@kit: Hi<w=0.3> {[NAME]}", "@kit : Salut<w=0.5>", "en", "fr");
        Assert.Equal(["<w=0.3>", "@kit:", "{[NAME]}"], m);
        Assert.Equal(["<w=0.5>"], e);
    }
}

public class WorkCsvTests
{
    [Fact]
    public void AllerRetour()
    {
        var path = Path.GetTempFileName();
        try
        {
            List<string[]> rows = [["k,1", "Text", "a \"b\"\nc", ""], ["k2", "Sprite", "", "x\r\ny"]];
            WorkCsv.Write(path, ["English [en]", "Français [fr]"], rows);
            var (headers, read) = WorkCsv.Read(path);
            Assert.Equal(["English [en]", "Français [fr]"], headers);
            Assert.Equal(rows, read);
        }
        finally { File.Delete(path); }
    }
}

public class LangueCibleTests
{
    [Fact]
    public void EnTetes()
    {
        Assert.Equal("es-ES", WorkCsv.Code("$español (España) [es-ES]"));
        Assert.Equal("español (España)", WorkCsv.Name("$español (España) [es-ES]"));
        Assert.Equal("en", Workflow.SourceCode(["ไทย [th]", "English [en]"]));
        Assert.Equal("ja", Workflow.SourceCode(["日本語 [ja]", "Deutsch [de]"]));   // pas d'anglais : première langue
    }

    [Fact]
    public void ControleEtListeSuiventLaLangueChoisie()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var work = Path.Combine(dir, Workflow.WorkFile);
            WorkCsv.Write(work, ["English [en]", "Français [fr]", "Deutsch [de]"],
            [
                ["a", "Text", "Hi <w=0.3>{0}", "Salut <w=0.3>{0}", "Hallo {0}"],   // balise oubliée en allemand seulement
                ["b", "Text", "Bye", "", "Tschüss"],                                // manque en français seulement
            ]);
            var fr = Workflow.Check(work, "en", "fr");
            var de = Workflow.Check(work, "en", "de");
            Assert.Empty(fr.Issues);
            Assert.Equal(1, fr.Missing);
            Assert.Equal(["a"], de.Issues.Select(i => i.Key));
            Assert.Equal(0, de.Missing);

            Assert.EndsWith("a_traduire_fr.csv", Workflow.Todo(work, "en", "fr"));
            var (headers, rows) = WorkCsv.Read(Workflow.Todo(work, "en", "de"));
            Assert.Equal(["Statut", "English [en]", "Deutsch [de]"], headers);
            Assert.Empty(rows);
        }
        finally { Directory.Delete(dir, true); }
    }
}

public class GameLibraryTests
{
    [Fact]
    public void ManifesteSteam()
    {
        const string acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"2101390\"\n\t\"name\"\t\t\"Lost and Found Co.\"\n\t\"installdir\"\t\t\"Lost and Found Co\"\n}";
        Assert.Equal("Lost and Found Co.", GameLibrary.AcfValue(acf, "name"));
        Assert.Equal("Lost and Found Co", GameLibrary.AcfValue(acf, "installdir"));
        Assert.Null(GameLibrary.AcfValue(acf, "absent"));
    }

    [Fact]
    public void LanceursReconnusDansLeRegistre()
    {
        Assert.Equal("Riot", GameLibrary.UninstallLauncher("VALORANT", "Riot Games, Inc", "\"B:\\Riot Games\\Riot Client\\RiotClientServices.exe\" --uninstall-product=valorant"));
        Assert.Null(GameLibrary.UninstallLauncher("Riot Client", "Riot Games, Inc", "RiotClientServices.exe --uninstall"));   // le lanceur lui-même
        Assert.Equal("Battle.net", GameLibrary.UninstallLauncher("Diablo IV", "Blizzard Entertainment", "Battle.net.exe --uninstall"));
        Assert.Equal("EA app", GameLibrary.UninstallLauncher("Battlefield 2042", "Electronic Arts", "EAInstaller\\Cleanup.exe"));
        Assert.Equal("Amazon Games", GameLibrary.UninstallLauncher("Quake", "id Software", "\"C:\\Amazon Game Remover.exe\" -m Game"));
        Assert.Null(GameLibrary.UninstallLauncher("Blender", "Blender Foundation", "steam.exe steam://uninstall/365670"));   // Steam : lu ailleurs
    }

    [Fact]
    public void ScanDeCetteMachine()
    {
        var games = GameLibrary.Scan();
        var lnf = Assert.Single(games, g => g.Folder.EndsWith(@"\Lost and Found Co", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Steam", lnf.Launcher);
        Assert.Equal(games.Count, games.Select(g => g.Folder.ToLowerInvariant()).Distinct().Count());   // pas de doublon
    }
}

public class CatalogTests
{
    private const string Game = @"D:\SteamLibrary\steamapps\common\Lost and Found Co";
    private const string Pack = @"D:\Projets\traducteur-jeux\traductions\lost-and-found-co_fr.csv";
    private const string PythonLoc = @"D:\Projets\traducteur-jeux\sortie\strings.loc";

    private static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "traduxo-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void IndexEtJeuReconnu()
    {
        var catalog = Catalog.Parse("""{"games":[{"id":"lnf","name":"Lost and Found Co.","dataFolder":"Lost and Found Co_Data","languages":[{"code":"fr","name":"Français","file":"lnf/fr.csv"}]}]}""");
        var dir = TempDir();
        try
        {
            Assert.Null(Catalog.Match(catalog, dir));
            Directory.CreateDirectory(Path.Combine(dir, "Lost and Found Co_Data"));
            var game = Assert.IsType<CatalogGame>(Catalog.Match(catalog, dir));
            Assert.Equal("lnf/fr.csv", Assert.Single(game.Languages).File);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void InstallationGardeEtRendLeFichierDAvant()
    {
        var data = TempDir();
        try
        {
            var loc = Catalog.LocPath(data);
            Directory.CreateDirectory(Path.GetDirectoryName(loc)!);
            File.WriteAllText(loc, "autre mod");
            Catalog.Install(data, "traduxo 1", replacesOurs: false);
            Catalog.Install(data, "traduxo 2", replacesOurs: true);   // réinstallation : la copie d'origine reste celle de l'autre mod
            Assert.Equal("traduxo 2", File.ReadAllText(loc));
            Assert.True(Catalog.Uninstall(data));
            Assert.Equal("autre mod", File.ReadAllText(loc));
            Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(loc)!, Catalog.BackupFile)));
            Assert.False(Catalog.Uninstall(data));   // sans copie : le jeu revient à son état d'origine
            Assert.False(File.Exists(loc));
        }
        finally { Directory.Delete(data, true); }
    }

    // Le paquet français publié, appliqué à la base du jeu : même strings.loc (hors horodatage) que celui de l'outil Python.
    [Fact]
    public void PaquetFrancaisSurLeVraiJeu()
    {
        if (!Directory.Exists(Game) || !File.Exists(Pack)) return;
        var source = Workflow.LoadSource(GameDetector.Detect(Game));
        var (loc, applied, unknown) = Catalog.Build(source, File.ReadAllText(Pack), "fr");
        Assert.Equal(229, applied);
        Assert.Empty(unknown);
        var csv = LocFile.Read(loc).Csv;
        var fr = 3 + Array.FindIndex(source.Headers, h => WorkCsv.Code(h) == "fr");
        Assert.Contains(csv, r => r[0] == "_CharacterNames/count_friend02" && r[fr] == "P'tit Caillou");
        foreach (var p in WorkCsv.Parse(File.ReadAllText(Pack)).Skip(1))
        {
            var en = source.Terms.First(t => t.Key == p[0]).Languages[Array.FindIndex(source.Headers, h => WorkCsv.Code(h) == "en")];
            var (missing, extra) = Tags.Diff(en, p[1], "en", "fr");
            Assert.True(missing.Count == 0 && extra.Count == 0, $"{p[0]} : balises différentes");
        }
        if (File.Exists(PythonLoc)) Assert.Equal(LocFile.Read(File.ReadAllText(PythonLoc)).Csv, csv);
    }
}

public class LangueAppTests
{
    // Une phrase anglaise doit reprendre exactement les valeurs insérées dans la française ({0}, {1:N0}…).
    [Fact]
    public void MemesValeursInsereesEnAnglais()
    {
        static string[] Holes(string s) => System.Text.RegularExpressions.Regex.Matches(s, @"(?<!\{)\{(\d+)[^}]*\}(?!\})")
            .Select(m => m.Groups[1].Value).Distinct().Order().ToArray();
        foreach (var (fr, en) in Traduxo.L.English_)
            Assert.True(Holes(fr).SequenceEqual(Holes(en)), $"« {fr} » → « {en} »");
    }
}

public class RealGameTests
{
    private const string Game = @"D:\SteamLibrary\steamapps\common\Lost and Found Co";

    [Fact]
    public void BaseCompleteAllerRetour()
    {
        if (!Directory.Exists(Game)) return;   // jeu non installé : rien à vérifier
        var detection = GameDetector.Detect(Game);
        Assert.True(detection.Supported);
        var source = Workflow.LoadSource(detection);
        Assert.True(source.Terms.Count > 17000);
        var loc = LocFile.Build(source.Headers, source.Rows, LocFile.NextTimestamp(source.Version));
        var (errors, losses) = LocFile.RoundTrip(loc, source.Headers, source.Rows, source.Version);
        Assert.Empty(errors);
        Assert.True(losses.Count <= 29);
    }
}

public class PythonReferenceTests
{
    private const string Game = @"D:\SteamLibrary\steamapps\common\Lost and Found Co";
    private const string Reference = @"D:\Projets\traducteur-jeux";

    // Même jeu, même horodatage : le strings.loc C# doit être identique, octet par octet, à celui de l'outil Python validé.
    [Fact]
    public void MemeFichierQueLaReferencePython()
    {
        if (!Directory.Exists(Game) || !Directory.Exists(Path.Combine(Reference, "traducteur"))) return;
        var output = Path.GetTempFileName();
        try
        {
            const string ts = "12/31/26 - 12:00:00";
            var script = "import sys; from traducteur import i2; s=i2.find_i2_source(sys.argv[1]); h,r=i2.source_to_table(s); "
                         + "open(sys.argv[2],'w',encoding='utf-8',newline='').write(i2.build_loc(h,r,sys.argv[3]))";
            var psi = new System.Diagnostics.ProcessStartInfo("python", ["-c", script, Path.Combine(Game, "Lost and Found Co_Data"), output, ts])
                { WorkingDirectory = Reference, UseShellExecute = false };
            using (var p = System.Diagnostics.Process.Start(psi)!) { p.WaitForExit(); Assert.Equal(0, p.ExitCode); }
            var source = Workflow.LoadSource(GameDetector.Detect(Game));
            Assert.Equal(File.ReadAllText(output), LocFile.Build(source.Headers, source.Rows, ts));
        }
        finally { File.Delete(output); }
    }
}
