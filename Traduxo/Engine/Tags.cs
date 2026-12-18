using System.Text.RegularExpressions;

namespace Traduxo.Engine;

/// <summary>Balises à préserver telles quelles entre la langue source et la traduction.</summary>
public static partial class Tags
{
    [GeneratedRegex(
        @"<[^<>\n]+>"               // balises riches : <waitfor=0.3>, <color=#f00>, </style>, <br>
        + @"|\{\[[^{}\]]*\]\}"      // paramètres I2 : {[COMPANYNAME]}
        + @"|\{\d+(?::[^{}]*)?\}"   // paramètres de format : {0}, {1:N0}
        + @"|\[i2s_[^\]]*\]"        // spécialisations I2
        + @"|^@[\w$]+:",            // orateur en début de ligne : @kit:, @npc$tourist:
        RegexOptions.Multiline)]
    private static partial Regex TagRegex();

    public static List<string> Find(string text, string langCode = "")
    {
        var found = TagRegex().Matches(text).Select(m => m.Value);
        // <style="Instapix_en"> et <style="Instapix_de"> désignent le même style dans deux langues.
        if (langCode.Length > 0)
            found = found.Select(t => Regex.Replace(t, "_" + Regex.Escape(langCode) + "([\"'])", "$1"));
        return found.ToList();
    }

    /// <summary>(manquantes, en trop) ; deux listes vides = balises identiques.</summary>
    public static (List<string> Missing, List<string> Extra) Diff(string source, string translation, string srcCode, string dstCode)
    {
        var a = Find(source, srcCode);
        var b = Find(translation, dstCode);
        var missing = new List<string>(a);
        var extra = new List<string>();
        foreach (var t in b)
            if (!missing.Remove(t)) extra.Add(t);
        missing.Sort(StringComparer.Ordinal);
        extra.Sort(StringComparer.Ordinal);
        return (missing, extra);
    }
}
