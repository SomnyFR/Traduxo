using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Traduxo.Engine;

namespace Traduxo.Services;

/// <summary>
/// Traduction optionnelle par l'API Claude. La clé vient de l'environnement (ANTHROPIC_API_KEY ou `ant auth login`),
/// jamais du code ni des réglages. Chaque traduction reçue repasse par le contrôle des balises.
/// </summary>
public static class ClaudeTranslator
{
    private const string Model = "claude-opus-5-5";
    private const int Batch = 40;

    private static string SystemPrompt(string sourceName, string targetName) => $$"""
        Tu traduis les textes d'un jeu vidéo. Langue source : {{sourceName}}. Langue cible : {{targetName}}.
        La traduction sera publiée telle quelle dans la version du jeu dans la langue cible.
        Style naturel et vivant, registre cohérent avec le contexte, typographie et usages propres à la langue cible.
        Règle absolue : conserve à l'identique, sans les traduire ni les déplacer hors de leur phrase, toutes les balises et marqueurs :
        <...> (ex. <waitfor=0.3>, <w=0.5>, <style="X">, </style>, <br>, <sprite name="X">), {[PARAM]}, {0}, [i2s_...],
        et le préfixe d'orateur en début de ligne (ex. « @kit: », « @npc$tourist: »). Garde les retours à la ligne.
        Réponds uniquement avec le JSON demandé, une traduction par clé reçue.
        """;

    public static bool HasKey => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY"));

    public sealed record Result(int Done, List<string> Rejected);

    /// <summary>Remplit la colonne cible des lignes données (sur place). Les en-têtes sont ceux du jeu : « Nom [code] ».</summary>
    public static async Task<Result> TranslateAsync(List<string[]> rows, int src, int dst, string sourceHeader, string targetHeader,
        IProgress<string> progress, CancellationToken cancel)
    {
        var client = new AnthropicClient();
        string srcCode = WorkCsv.Code(sourceHeader), dstCode = WorkCsv.Code(targetHeader);
        string sourceName = $"{WorkCsv.Name(sourceHeader)} [{srcCode}]", targetName = $"{WorkCsv.Name(targetHeader)} [{dstCode}]";
        var schema = new Dictionary<string, JsonElement>
        {
            ["type"] = JsonSerializer.SerializeToElement("object"),
            ["properties"] = JsonSerializer.SerializeToElement(new
            {
                traductions = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        properties = new { key = new { type = "string" }, traduction = new { type = "string" } },
                        required = new[] { "key", "traduction" },
                        additionalProperties = false,
                    },
                },
            }),
            ["required"] = JsonSerializer.SerializeToElement(new[] { "traductions" }),
            ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
        };
        var done = 0;
        var rejected = new List<string>();
        for (var start = 0; start < rows.Count; start += Batch)
        {
            cancel.ThrowIfCancellationRequested();
            var batch = rows.Skip(start).Take(Batch).ToList();
            progress.Report($"Traduction : {start} / {rows.Count}…");
            var payload = JsonSerializer.Serialize(batch.ToDictionary(r => r[0], r => r[src]),
                new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            BetaMessage response;
            try
            {
                response = await client.Beta.Messages.Create(new MessageCreateParams
                {
                    Model = Model,
                    MaxTokens = 16000,
                    System = SystemPrompt(sourceName, targetName),
                    Betas = ["server-side-fallback-2026-07-01"],
                    Fallbacks = new Default(),
                    OutputConfig = new BetaOutputConfig { Effort = Effort.Medium, Format = new BetaJsonOutputFormat { Schema = schema } },
                    Messages = [new BetaUserMessageParam { Content = $"Langue source : {sourceName}. Langue cible : {targetName}. Textes (clé → texte source) :\n{payload}" }],
                }, cancel);
            }
            catch (AnthropicUnauthorizedException) { throw new InvalidOperationException("Clé API refusée : vérifiez la variable ANTHROPIC_API_KEY."); }
            catch (AnthropicRateLimitException) { throw new InvalidOperationException("Limite de requêtes atteinte : réessayez dans quelques minutes."); }
            catch (AnthropicApiException e) { throw new InvalidOperationException($"Erreur de l'API Claude : {e.Message}"); }

            if (response.StopReason == "refusal" || response.StopReason == "max_tokens")
            {
                rejected.AddRange(batch.Select(r => $"{r[0]} (lot refusé : {response.StopReason})"));
                continue;
            }
            var text = response.Content.Select(b => b.Value).OfType<BetaTextBlock>().FirstOrDefault()?.Text ?? "{}";
            var got = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var json = JsonDocument.Parse(text))
                foreach (var t in json.RootElement.GetProperty("traductions").EnumerateArray())
                    got[t.GetProperty("key").GetString() ?? ""] = t.GetProperty("traduction").GetString() ?? "";
            foreach (var r in batch)
            {
                var translated = got.GetValueOrDefault(r[0], "");
                var (missing, extra) = Tags.Diff(r[src], translated, srcCode, dstCode);
                if (translated.Length > 0 && missing.Count == 0 && extra.Count == 0) { r[dst] = translated; done++; }
                else rejected.Add(r[0]);
            }
        }
        return new Result(done, rejected);
    }
}
