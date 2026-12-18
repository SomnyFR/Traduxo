using System.IO;
using System.Text;
using AssetsTools.NET;
using AssetsTools.NET.Extra;

namespace Traduxo.Engine;

public sealed record I2Language(string Name, string Code, byte Flags)
{
    public bool Disabled => (Flags & 1) != 0;
    // En-tête de colonne lu par le jeu : « Nom [code] », préfixe $ si la langue est désactivée.
    public string Header => (Disabled ? "$" : "") + $"{Name} [{Code}]";
}

public sealed record I2Term(string Key, string Type, string[] Languages);

/// <summary>Base I2 Localization lue dans les octets bruts du MonoBehaviour (le typetree n'est pas embarqué).</summary>
public sealed class I2Source
{
    public static readonly string[] TermTypes =
        ["Text", "Font", "Texture", "AudioClip", "GameObject", "Sprite", "Material", "Child", "Mesh", "TextMeshPFont", "Object", "Video"];

    public required string Name { get; init; }
    public required List<I2Term> Terms { get; init; }
    public required List<I2Language> Languages { get; init; }
    public required string Version { get; init; }   // LnF_LastUpdatedVersion (propre à Lost and Found Co.)
    public string File { get; set; } = "";

    public string[] Headers => Languages.Select(l => l.Header).ToArray();
    public List<string[]> Rows => Terms.Select(t => new[] { t.Key, t.Type }.Concat(t.Languages).ToArray()).ToList();

    private sealed class Reader(byte[] data)
    {
        public int Pos;
        public bool AtEnd => Pos >= data.Length;
        public int Remaining => data.Length - Pos;
        private ReadOnlySpan<byte> Take(int n)
        {
            if (n < 0 || Pos + n > data.Length) throw new InvalidDataException("Fin de données inattendue.");
            var s = data.AsSpan(Pos, n);
            Pos += n;
            return s;
        }
        public void Align() => Pos = (Pos + 3) & ~3;
        public int I32() => BitConverter.ToInt32(Take(4));
        public float F32() => BitConverter.ToSingle(Take(4));
        public byte Flag() { var v = Take(1)[0]; Align(); return v; }
        public void PPtr() => Take(12);
        public string Str() { var s = Encoding.UTF8.GetString(Take(I32())); Align(); return s; }
        public void Bytes() { Take(I32()); Align(); }
        public List<T> Array<T>(Func<T> read) { var n = I32(); var list = new List<T>(n); for (var i = 0; i < n; i++) list.Add(read()); return list; }
    }

    public static I2Source Parse(byte[] raw)
    {
        var r = new Reader(raw);
        r.PPtr(); r.Flag(); r.PPtr();
        var name = r.Str();
        for (var i = 0; i < 3; i++) r.Flag();
        var terms = r.Array(() =>
        {
            var key = r.Str();
            var type = TermTypes[r.I32()];
            var langs = r.Array(r.Str).ToArray();
            r.Bytes();          // Flags
            r.Array(r.Str);     // Languages_Touch
            return new I2Term(key, type, langs);
        });
        r.Flag(); r.I32(); r.Str();
        var languages = r.Array(() => new I2Language(r.Str(), r.Str(), r.Flag()));
        r.Flag(); r.I32();
        for (var i = 0; i < 4; i++) r.Str();
        for (var i = 0; i < 3; i++) r.I32();
        r.F32();
        r.Array(() => { r.PPtr(); return 0; });
        var version = r.AtEnd ? "" : r.Str();
        if (!r.AtEnd) throw new InvalidDataException($"{r.Remaining} octets non lus : format I2 inattendu.");
        return new I2Source { Name = name, Terms = terms, Languages = languages, Version = version };
    }

    // m_Name commence après 2 PPtr + m_Enabled (28 octets).
    private static readonly byte[] NameMarker = [11, 0, 0, 0, .. "I2Languages"u8];

    /// <summary>Cherche le MonoBehaviour « I2Languages » dans le dossier *_Data d'un jeu Unity.</summary>
    // shortcut: seul l'asset nommé I2Languages (nom par défaut d'I2) est cherché ; élargir si un jeu le renomme.
    public static I2Source? Find(string dataDir, IProgress<string>? progress = null)
    {
        var files = Directory.EnumerateFiles(dataDir)
            .Where(p => p.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".assets", StringComparison.OrdinalIgnoreCase)
                        || Path.GetFileName(p).StartsWith("level", StringComparison.Ordinal) || Path.GetFileName(p).StartsWith("globalgamemanagers", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);
        var manager = new AssetsManager();
        try
        {
            foreach (var path in files)
            {
                progress?.Report(Path.GetFileName(path));
                foreach (var file in OpenAssets(manager, path))
                    foreach (var info in file.file.GetAssetsOfType(AssetClassID.MonoBehaviour))
                    {
                        var raw = ReadRaw(file.file, info);
                        if (raw.Length > 28 + NameMarker.Length && raw.AsSpan(28, NameMarker.Length).SequenceEqual(NameMarker))
                        {
                            var source = Parse(raw);
                            source.File = Path.GetFileName(path);
                            return source;
                        }
                    }
                manager.UnloadAll();
            }
            return null;
        }
        finally { manager.UnloadAll(); }
    }

    private static IEnumerable<AssetsFileInstance> OpenAssets(AssetsManager manager, string path)
    {
        if (path.EndsWith(".unity3d", StringComparison.OrdinalIgnoreCase))
        {
            var bundle = manager.LoadBundleFile(path, unpackIfPacked: true);
            for (var i = 0; i < bundle.file.BlockAndDirInfo.DirectoryInfos.Count; i++)
                if (bundle.file.IsAssetsFile(i)) yield return manager.LoadAssetsFileFromBundle(bundle, i);
        }
        else if (AssetsFile.IsAssetsFile(path)) yield return manager.LoadAssetsFile(path);
    }

    private static byte[] ReadRaw(AssetsFile file, AssetFileInfo info)
    {
        lock (file.Reader)
        {
            file.Reader.Position = info.GetAbsoluteByteOffset(file);
            return file.Reader.ReadBytes((int)info.ByteSize);
        }
    }
}
