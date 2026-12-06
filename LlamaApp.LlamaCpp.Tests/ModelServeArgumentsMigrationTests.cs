using LlamaApp.Common;
using LlamaApp.Llama;
using Xunit;

namespace LlamaApp.LlamaCpp.Tests;

public sealed class ModelServeArgumentsMigrationTests
{
    [Fact]
    public void ImportLegacyServeArguments_MergesParseableArgvIntoUserFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "llama-migrate-" + Guid.NewGuid().ToString("N") + ".ini");
        try
        {
            File.WriteAllText(
                path,
                """
                [existing.gguf]
                ctx-size = 8192

                """);

            var overrides = new UserModelOverrides(path);
            var legacy = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["new-model.gguf"] = "--jinja --reasoning-format none",
                ["existing.gguf"] = "-c 4096 --flash-attn on",
            };

            var imported = overrides.ImportLegacyServeArguments(legacy);
            Assert.Equal(2, imported);

            var text = File.ReadAllText(path);
            var sections = UserModelOverrides.Parse(text);
            var existing = sections.Single(s => s.Name == "existing.gguf");
            Assert.Equal("8192", existing.Pairs.Single(p => p.Key == "ctx-size").Value);
            Assert.Equal("on", existing.Pairs.Single(p => p.Key == "flash-attn").Value);

            var added = sections.Single(s => s.Name == "new-model.gguf");
            Assert.Equal("true", added.Pairs.Single(p => p.Key == "jinja").Value);
            Assert.Equal("none", added.Pairs.Single(p => p.Key == "reasoning-format").Value);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void TryParseForLegacyMigration_DropsAppManagedFlags()
    {
        Assert.True(
            ModelPresetArguments.TryParseForLegacyMigration(
                "-c 8192 --jinja",
                out var lines,
                out var error));
        Assert.Null(error);
        Assert.Contains(("jinja", ModelPresetArguments.BareFlagValue), lines);
        Assert.DoesNotContain(lines, p => p.Key == "ctx-size");
    }

    [Fact]
    public void Migrate_ClearsSettingsDictionaryAfterImport()
    {
        var path = Path.Combine(Path.GetTempPath(), "llama-migrate-" + Guid.NewGuid().ToString("N") + ".ini");
        try
        {
            var overrides = new UserModelOverrides(path);
            var legacy = new Dictionary<string, string>
            {
                ["m.gguf"] = "-ncmoe 44",
            };

            var imported = ModelServeArgumentsMigration.Migrate(legacy, overrides);
            Assert.Equal(1, imported);
            Assert.Empty(legacy);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}