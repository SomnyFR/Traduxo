using System.IO;
using System.Text;

namespace Traduxo.Engine;

/// <summary>CSV de travail : format tableur classique (RFC 4180, UTF-8 avec BOM pour Excel), colonnes Key, Type, langues…</summary>
public static class WorkCsv
{
    private static string Field(string s) =>
        s.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    public static void Write(string path, IReadOnlyList<string> headers, IEnumerable<string[]> rows)
    {
        var sb = new StringBuilder();
        void Line(IEnumerable<string> fields) => sb.Append(string.Join(",", fields.Select(Field))).Append("\r\n");
        Line(new[] { "Key", "Type" }.Concat(headers));
        foreach (var r in rows) Line(r);
        var temp = path + ".tmp";
        File.WriteAllText(temp, sb.ToString(), new UTF8Encoding(true));
        File.Move(temp, path, overwrite: true);   // jamais de fichier à moitié écrit
    }

    public static List<string[]> Parse(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        var any = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            any = true;
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = false;
                }
                else field.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                rows.Add(row.ToArray()); row.Clear();
                any = false;
            }
            else field.Append(c);
        }
        if (any) { row.Add(field.ToString()); rows.Add(row.ToArray()); }
        return rows;
    }

    public static (string[] Headers, List<string[]> Rows) Read(string path)
    {
        var data = Parse(File.ReadAllText(path, Encoding.UTF8));
        if (data.Count == 0 || data[0].Length < 3 || data[0][0] != "Key") throw new InvalidDataException($"{Path.GetFileName(path)} : en-tête Key,Type,… attendu.");
        var headers = data[0][2..];
        var rows = data.Skip(1).Where(r => !(r.Length == 1 && r[0].Length == 0)).ToList();
        foreach (var r in rows)
            if (r.Length != headers.Length + 2)
                throw new InvalidDataException($"{Path.GetFileName(path)} : la ligne « {r[0]} » a {r.Length} colonnes au lieu de {headers.Length + 2}.");
        return (headers, rows);
    }

    /// <summary>Code d'un en-tête de langue « Nom [code] » (préfixe $ = langue désactivée dans le jeu).</summary>
    public static string Code(string header) => header.TrimEnd(']').Split('[').Last();

    /// <summary>Nom lisible d'un en-tête de langue, sans le $ ni le code.</summary>
    public static string Name(string header) => header.TrimStart('$').Split(" [")[0];

    public static int Column(IReadOnlyList<string> headers, string code)
    {
        for (var i = 0; i < headers.Count; i++)
            if (Code(headers[i]) == code) return i + 2;
        throw new InvalidDataException($"Langue « {code} » absente du CSV.");
    }

    /// <summary>« manquant », « identique » ou null (traduit ou hors texte).</summary>
    public static string? Status(string[] row, int src, int dst)
    {
        if (row[1] != "Text" || row[src].Length == 0) return null;
        if (row[dst].Length == 0) return "manquant";
        return row[dst] == row[src] ? "identique" : null;
    }
}
