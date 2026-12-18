using System.Globalization;
using System.IO;
using System.Text;

namespace Traduxo.Engine;

/// <summary>
/// Fichier de mod de Lost and Found Co. : StreamingAssets/strings.loc =
/// "[LnF]" + Base64(UTF-8(XOR)) de "[TimeStamp]…[\TimeStamp][Strings]&lt;csv&gt;[\Strings]".
/// Le CSV et sa relecture reproduisent le code du jeu (I2.Loc.LocalizationReader, LanguageSourceData.Import_CSV).
/// </summary>
public static class LocFile
{
    public const string TimeFormat = "MM/dd/yy - HH:mm:ss";

    // I2.Loc.StringObfucator.StringObfuscatorPassword (138 caractères, lus par réflexion .NET dans le jeu).
    private static readonly char[] Password = new int[]
    {
        221, 250, 98, 85, 117, 184, 67, 193, 194, 167, 42, 52, 80, 218, 169, 45, 225, 169, 190, 64,
        84, 54, 68, 108, 177, 210, 87, 226, 117, 122, 197, 109, 52, 71, 208, 243, 216, 36, 61, 205,
        103, 44, 165, 81, 235, 174, 105, 75, 69, 223, 114, 161, 215, 54, 48, 205, 116, 52, 246, 195,
        126, 94, 171, 121, 58, 200, 100, 49, 60, 81, 219, 221, 250, 98, 85, 117, 184, 67, 193, 194,
        167, 42, 52, 80, 218, 169, 45, 225, 169, 190, 64, 84, 54, 68, 108, 177, 210, 87, 226, 117,
        122, 197, 109, 52, 71, 208, 243, 216, 36, 61, 205, 103, 44, 165, 81, 235, 174, 105, 75, 69,
        223, 114, 161, 215, 54, 48, 205, 116, 52, 246, 195, 126, 94, 171, 121, 58, 200, 100,
    }.Select(c => (char)c).ToArray();

    private static string Xor(string text)
    {
        var a = text.ToCharArray();
        for (var i = 0; i < a.Length; i++)
            a[i] = (char)(a[i] ^ Password[i % Password.Length] ^ unchecked((byte)(i % 2 == 0 ? i * 23 : -i * 51)));
        return new string(a);
    }

    public static string Encode(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(Xor(text)));
    public static string Decode(string b64) => Xor(Encoding.UTF8.GetString(Convert.FromBase64String(b64)));

    // ---------- CSV au format du jeu ----------

    public static string Cell(string text)
    {
        if (text.Length == 0) return "";   // cellule vide = ignorée par le jeu, le terme garde ""
        return text.IndexOfAny([',', '\n', '"']) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }

    public static string WriteGameCsv(IReadOnlyList<string> headers, IEnumerable<string[]> rows)
    {
        var sb = new StringBuilder();
        sb.Append("Key,Type,Desc");
        foreach (var h in headers) sb.Append(',').Append(h);
        sb.Append('\n');
        foreach (var row in rows)
        {
            sb.Append(Cell(row[0])).Append(',').Append(row[1]).Append(',');
            for (var i = 2; i < row.Length; i++) sb.Append(',').Append(Cell(row[i]));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Portage fidèle de LocalizationReader.ReadCSV / ParseCSVline / AddCSVtoken.</summary>
    public static List<string[]> ReadGameCsv(string text, char sep = ',')
    {
        var rows = new List<string[]>();
        var i = 0;
        var n = text.Length;
        while (i < n)
        {
            var row = new List<string>();
            var start = i;
            var quoted = false;
            void Add(int end)
            {
                var tok = text[start..end].Replace("\"\"", "\"");
                if (tok.Length > 1 && tok[0] == '"' && tok[^1] == '"') tok = tok[1..^1];
                row.Add(tok);
                start = end + 1;
            }
            while (i < n)
            {
                var c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 >= n || text[i + 1] != '"') quoted = false;
                        else if (i + 2 < n && text[i + 2] == '"') { quoted = false; i += 2; }
                        else i++;
                    }
                }
                else if (c == '\n' || c == sep)
                {
                    Add(i);
                    if (c == '\n') { i++; break; }
                }
                else if (c == '"') quoted = true;
                i++;
            }
            if (i > start) Add(i);
            rows.Add(row.ToArray());
        }
        return rows;
    }

    /// <summary>LanguageSourceData.ValidateFullTerm + I2Utils.GetValidTermName(allowCategory: true).
    /// Le jeu l'applique aussi à sa propre base : c'est la vraie clé de recherche.</summary>
    public static string ValidTerm(string term)
    {
        term = term.Replace('\\', '/').Trim();
        if (term.StartsWith("Default/", StringComparison.Ordinal) && term.Length > 8) term = term[8..];
        var sb = new StringBuilder();
        bool inTag = false, inSpace = false;
        var opener = '\0';
        for (var i = 0; i < term.Length; i++)
        {
            var c = term[i];
            var keep = true;
            if ((c == '{' || c == '[' || c == '<') && !inTag)
            {
                if (c != '{' || i + 1 >= term.Length || term[i + 1] == '[') { inTag = true; keep = false; opener = c; }
            }
            else if (inTag && ((c == '}' && opener == '{') || (c == ']' && opener == '[') || (c == '>' && opener == '<')))
            { inTag = false; keep = false; }
            else if (inTag) keep = false;
            if (!keep) continue;
            var value = c == '\\' || c == '"' || c == '/' || char.IsLetterOrDigit(c) || ".-_$#@*()[]{}+:?!&',^=<>~`".Contains(c) ? c : ' ';
            if (char.IsWhiteSpace(c))
            {
                if (!inSpace) { if (sb.Length > 0) sb.Append(' '); inSpace = true; }
            }
            else { inSpace = false; sb.Append(value); }
        }
        return sb.ToString();
    }

    /// <summary>Reproduit Import_CSV (mode Replace) : (en-têtes, clé → [type, langues…]).</summary>
    public static (string[] Headers, Dictionary<string, string[]> Terms) SimulateImport(List<string[]> csv)
    {
        var head = csv[0];
        if (head.Length < 4 || !head[0].Contains("key", StringComparison.OrdinalIgnoreCase) || !head[1].Contains("type", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("En-tête invalide (attendu Key,Type,Desc,…).");
        var headers = head[3..];
        var terms = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var row in csv.Skip(1))
        {
            var key = row[0];
            if (key.EndsWith(']') && key.LastIndexOf('[') > 0) key = key[..key.LastIndexOf('[')];  // « spécialisation » pour le jeu
            key = ValidTerm(key);
            if (key.Length == 0) continue;
            if (!terms.TryGetValue(key, out var t))
            {
                t = new string[headers.Length + 1];
                Array.Fill(t, "");
                terms[key] = t;
            }
            // Le jeu ne boucle que sur les types 0..10.
            t[0] = row.Length > 1 ? I2Source.TermTypes.Take(11).FirstOrDefault(x => string.Equals(x, row[1], StringComparison.OrdinalIgnoreCase)) ?? "Text" : "Text";
            for (var j = 0; j < headers.Length && j + 3 < row.Length; j++)
                if (row[j + 3].Length > 0) t[1 + j] = row[j + 3] == "-" ? "" : row[j + 3];
        }
        return (headers, terms);
    }

    // ---------- strings.loc ----------

    public static string NextTimestamp(string baseVersion, DateTime? now = null)
    {
        var current = now ?? DateTime.Now;
        current = current.AddTicks(-(current.Ticks % TimeSpan.TicksPerSecond));
        if (!DateTime.TryParseExact(baseVersion, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var b))
            return current.ToString(TimeFormat, CultureInfo.InvariantCulture);
        var next = b.AddSeconds(1);
        return (current > next ? current : next).ToString(TimeFormat, CultureInfo.InvariantCulture);
    }

    public static string Build(IReadOnlyList<string> headers, IEnumerable<string[]> rows, string timestamp) =>
        "[LnF]" + Encode($"[TimeStamp]{timestamp}[\\TimeStamp][Strings]{WriteGameCsv(headers, rows)}[\\Strings]");

    /// <summary>Relit strings.loc comme le jeu (LocalizedFileHelper).</summary>
    public static (string Timestamp, List<string[]> Csv) Read(string loc)
    {
        if (!loc.StartsWith("[LnF]", StringComparison.Ordinal)) throw new InvalidDataException("En-tête [LnF] absent.");
        var content = Decode(loc[5..]);
        string Between(string tag)
        {
            var a = content.IndexOf($"[{tag}]", StringComparison.Ordinal) + tag.Length + 2;
            return content[a..content.IndexOf($"[\\{tag}]", StringComparison.Ordinal)];
        }
        return (Between("TimeStamp"), ReadGameCsv(Between("Strings")));
    }

    /// <summary>« - » est lu comme vide ; une cellule faite uniquement de guillemets perd un guillemet
    /// (le parseur remplace "" par " avant d'ôter les guillemets extérieurs).</summary>
    public static bool Unwritable(string value) => value == "-" || (value.Length > 0 && value.All(c => c == '"'));

    /// <summary>Compare cellule par cellule ce que le jeu importerait avec ce qu'on voulait écrire.</summary>
    public static (List<string> Errors, List<string> Losses) RoundTrip(string loc, IReadOnlyList<string> headers, IReadOnlyList<string[]> rows, string baseVersion)
    {
        var errors = new List<string>();
        var losses = new List<string>();
        var (ts, csv) = Read(loc);
        if (baseVersion.Length > 0
            && DateTime.ParseExact(ts, TimeFormat, CultureInfo.InvariantCulture) <= DateTime.ParseExact(baseVersion, TimeFormat, CultureInfo.InvariantCulture))
            errors.Add($"Horodatage {ts} pas plus récent que la base du jeu {baseVersion} : le jeu ignorerait le fichier.");
        var (gotHeaders, got) = SimulateImport(csv);
        if (!gotHeaders.SequenceEqual(headers)) errors.Add("En-têtes de langues différents.");
        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var r in rows) expected[ValidTerm(r[0])] = r;   // le jeu normalise aussi les clés de sa base
        if (got.Count != expected.Count) errors.Add($"{got.Count} termes relus au lieu de {expected.Count}.");
        foreach (var (key, row) in expected)
        {
            if (!got.TryGetValue(key, out var g)) { errors.Add($"Terme perdu : {row[0]}"); continue; }
            for (var j = 1; j < row.Length; j++)
            {
                if (g[j - 1] == row[j]) continue;
                var col = j == 1 ? "Type" : headers[j - 2];
                (Unwritable(row[j]) ? losses : errors).Add($"{row[0]} / {col} : « {g[j - 1]} » au lieu de « {row[j]} »");
            }
        }
        return (errors, losses);
    }
}
