using LlamaApp.Common;

namespace LlamaApp.Llama;

/// <summary>
/// One-time (idempotent) migration from legacy <c>settings.json</c>
/// <c>ModelServeArguments</c> entries to <see cref="UserModelOverrides"/>.
/// </summary>
public static class ModelServeArgumentsMigration
{
    /// <summary>
    /// Imports every parseable legacy entry into <paramref name="overrides"/>,
    /// then removes those keys from <paramref name="legacy"/>. Returns how many
    /// model ids were imported.
    /// </summary>
    public static int Migrate(
        Dictionary<string, string> legacy,
        UserModelOverrides overrides)
    {
        if (legacy.Count == 0) return 0;

        var toImport = new Dictionary<string, string>(StringComparer.Ordinal);
        var invalid = new List<string>();

        foreach (var (modelId, text) in legacy)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                invalid.Add(modelId);
                continue;
            }

            if (!ModelPresetArguments.TryParseForLegacyMigration(text, out var lines, out _) || lines.Count == 0)
            {
                invalid.Add(modelId);
                continue;
            }

            if (!LlamaManager.IsSafeSectionId(modelId))
            {
                invalid.Add(modelId);
                continue;
            }

            toImport[modelId] = text;
        }

        var imported = overrides.ImportLegacyServeArguments(toImport);

        foreach (var id in toImport.Keys)
            legacy.Remove(id);
        foreach (var id in invalid)
            legacy.Remove(id);

        return imported;
    }
}