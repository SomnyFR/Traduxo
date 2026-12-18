using System.IO;
using System.Text;

namespace Traduxo.Engine;

public sealed record Detection(string Engine, bool Supported, string? DataDir, List<string> TextHints, List<string> Notes);

/// <summary>Identification du moteur d'un jeu installé et de l'emplacement probable des textes.</summary>
public static class GameDetector
{
    private static readonly HashSet<string> TextExtensions =
        new([".json", ".csv", ".txt", ".xml", ".po", ".ini", ".yaml", ".yml", ".tsv", ".loc"], StringComparer.OrdinalIgnoreCase);

    private static string? First(string dir, string pattern, SearchOption option = SearchOption.TopDirectoryOnly)
    {
        try { return Directory.EnumerateFileSystemEntries(dir, pattern, option).Order(StringComparer.Ordinal).FirstOrDefault(); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    private static bool Exists(params string[] parts) => Path.Exists(Path.Combine(parts));

    // Godot embarque son .pck à la fin de l'exécutable, signé « GDPC ».
    private static bool GodotExe(string exe)
    {
        using var f = File.OpenRead(exe);
        f.Seek(Math.Max(0, f.Length - 12), SeekOrigin.Begin);
        var buffer = new byte[12];
        var read = f.Read(buffer);
        return Encoding.ASCII.GetString(buffer, 0, read).Contains("GDPC");
    }

    private static bool Contains(string file, byte[] needle)
    {
        var data = File.ReadAllBytes(file);
        return data.AsSpan().IndexOf(needle) >= 0;
    }

    public static Detection Detect(string game)
    {
        if (!Directory.Exists(game)) throw new DirectoryNotFoundException($"Dossier introuvable : {game}");
        string engine = "Inconnu";
        var supported = false;
        string? dataDir = null;
        var hints = new List<string>();
        var notes = new List<string>();

        var data = First(game, "*_Data");
        if (data != null && (Exists(game, "UnityPlayer.dll") || Exists(data, "globalgamemanagers") || Exists(data, "data.unity3d")))
        {
            var name = Path.GetFileName(data);
            var asm = Path.Combine(data, "Managed", "Assembly-CSharp.dll");
            if (File.Exists(asm))
            {
                engine = "Unity (Mono)";
                dataDir = data;
                if (Contains(asm, "I2.Loc"u8.ToArray()))
                {
                    engine += " + I2 Localization";
                    supported = true;
                    hints.Add($"{name} : base I2 « I2Languages »");
                }
                else notes.Add("Pas d'I2 Localization : ce système de textes n'est pas encore pris en charge.");
            }
            else if (Exists(game, "GameAssembly.dll") || Exists(data, "il2cpp_data"))
            {
                engine = "Unity (IL2CPP)";
                notes.Add("IL2CPP n'est pas encore pris en charge.");
            }
            else engine = "Unity (scripts de type inconnu)";
            if (Directory.Exists(Path.Combine(data, "StreamingAssets"))) hints.Add($"{name}\\StreamingAssets (fichiers externes)");
        }
        else if (Directory.Exists(Path.Combine(game, "Engine", "Binaries")) || First(game, "*.pak", SearchOption.AllDirectories) != null)
        {
            engine = "Unreal Engine";
            hints.Add("Fichiers .pak : Localization\\Game\\*\\Game.locres");
        }
        else if (First(game, "*.pck") != null || Directory.EnumerateFiles(game, "*.exe").Any(GodotExe))
        {
            engine = "Godot";
            hints.Add("Fichier .pck (ou .exe) : traductions .translation / .csv");
        }
        else if (Exists(game, "www", "data", "System.json") || Exists(game, "data", "System.json"))
        {
            engine = "RPG Maker MV/MZ";
            hints.Add("data\\*.json (ou www\\data\\*.json)");
        }
        else if (First(game, "Game.rgss*") != null || Directory.Exists(Path.Combine(game, "Data")) &&
                 (First(Path.Combine(game, "Data"), "*.rvdata2") ?? First(Path.Combine(game, "Data"), "*.rxdata") ?? First(Path.Combine(game, "Data"), "*.rvdata")) != null)
        {
            engine = "RPG Maker XP/VX/VX Ace";
            hints.Add("Data\\*.rxdata|rvdata|rvdata2 (ou archive Game.rgss*a)");
        }
        else if (Directory.Exists(Path.Combine(game, "renpy")) || Directory.Exists(Path.Combine(game, "game")) &&
                 (First(Path.Combine(game, "game"), "*.rpa") ?? First(Path.Combine(game, "game"), "*.rpy*")) != null)
        {
            engine = "Ren'Py";
            hints.Add("game\\*.rpy (ou .rpyc / .rpa) ; traductions dans game\\tl\\<langue>");
        }
        else
        {
            var files = new DirectoryInfo(game).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                .Where(f => TextExtensions.Contains(f.Extension) && f.Length > 0)
                .OrderByDescending(f => f.Length).Take(10).ToList();
            if (files.Count > 0)
            {
                engine = "Fichiers texte simples";
                hints.AddRange(files.Select(f => Path.GetRelativePath(game, f.FullName)));
            }
        }
        if (!supported) notes.Add("Ce jeu n'est pas encore pris en charge : seule la détection est disponible.");
        return new Detection(engine, supported, dataDir, hints, notes);
    }
}
