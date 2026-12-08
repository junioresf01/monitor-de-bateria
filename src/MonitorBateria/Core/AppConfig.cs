using System.Text.Json;
using System.Text.Json.Serialization;

namespace MonitorBateria.Core;

/// <summary>Configuração do usuário, lida de <c>config.json</c> ao lado do executável.</summary>
/// <param name="Fone">Nome (ou parte do nome) do fone Bluetooth; <c>null</c> esconde o fone da faixa.</param>
/// <param name="Mouse"><c>false</c> esconde o mouse da faixa.</param>
public sealed record AppConfig(
    [property: JsonPropertyName("limiteVermelho")] int LimiteVermelho,
    [property: JsonPropertyName("atualizarACadaSegundos")] int AtualizarACadaSegundos,
    [property: JsonPropertyName("fone")] string? Fone,
    [property: JsonPropertyName("mouse")] bool Mouse)
{
    public static readonly AppConfig Default = new(StripPresenter.LowThreshold, 60, "Baseus AeQur GH02", true);
}

public static class AppConfigLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    /// <summary>
    /// Lê a configuração. Sem arquivo: cria um com os padrões. Arquivo com erro: usa os padrões sem tocar no arquivo.
    /// Campo ausente ou fora da faixa: usa o padrão daquele campo.
    /// </summary>
    public static AppConfig Load(string path)
    {
        if (!File.Exists(path))
        {
            TryWriteDefaults(path);
            return AppConfig.Default;
        }
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions
            {
                CommentHandling = JsonCommentHandling.Skip,
                AllowTrailingCommas = true,
            });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return AppConfig.Default;
            var d = AppConfig.Default;
            return new AppConfig(
                IntIn(root, "limiteVermelho", 1, 99, d.LimiteVermelho),
                IntIn(root, "atualizarACadaSegundos", 10, 3600, d.AtualizarACadaSegundos),
                root.TryGetProperty("fone", out var f) ? f.ValueKind == JsonValueKind.Null ? null : f.GetString() : d.Fone,
                root.TryGetProperty("mouse", out var m) ? m.GetBoolean() : d.Mouse);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or IOException or UnauthorizedAccessException)
        {
            return AppConfig.Default;
        }
    }

    private static int IntIn(JsonElement root, string name, int min, int max, int fallback)
    {
        if (!root.TryGetProperty(name, out var v)) return fallback;
        int value = v.GetInt32();
        return value >= min && value <= max ? value : fallback;
    }

    private static void TryWriteDefaults(string path)
    {
        try { File.WriteAllText(path, JsonSerializer.Serialize(AppConfig.Default, Options)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
