using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion;

internal sealed class AgySettingsManager : JsonSettingsManager
{
    private const string CliDefaultValue = "cli-default";

    private static readonly List<ChoiceSetSetting.Choice> ModelChoices =
    [
        new("CLI Default (from agy settings)", CliDefaultValue),
        new("Gemini Helium (Low)", "gemini-helium-low"),
        new("Gemini Helium (Medium)", "gemini-helium-medium"),
        new("Gemini Helium (High)", "gemini-helium-high"),
        new("Gemini Neon (Medium)", "gemini-4-neon-medium"),
        new("Gemini Neon (High)", "gemini-4-neon-high"),
        new("Gemini Carbon (High)", "gemini-4-carbon-high"),
        new("Claude Sonnet 5.5 (Medium)", "claude-sonnet-5-5-medium"),
        new("Claude Opus 5.5 (Medium)", "claude-opus-5-5-medium"),
    ];

    private readonly ChoiceSetSetting _defaultModel = new(
        "defaultModel",
        "Default Model",
        "Default model used for inline prompts in Command Palette (does not modify your terminal agy settings)",
        ModelChoices);

    private readonly TextSetting _customModelId = new(
        "customModelId",
        "Custom Model ID (optional)",
        "Optional model ID from 'agy models' (e.g. gemini-4-neon-xhigh). Overrides the dropdown above when set.",
        string.Empty)
    {
        Placeholder = "e.g. gemini-helium-medium",
    };

    public AgySettingsManager()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AgyCliCompanion");
        Directory.CreateDirectory(dir);
        FilePath = Path.Combine(dir, "cmdpal-settings.json");

        Settings.Add(_defaultModel);
        Settings.Add(_customModelId);

        LoadSettings();
        ApplyToService();

        Settings.SettingsChanged += (_, _) =>
        {
            SaveSettings();
            ApplyToService();
        };
    }

    public void ApplyToService()
    {
        var custom = _customModelId.Value?.Trim();
        if (!string.IsNullOrWhiteSpace(custom))
        {
            AgyCliService.SetSelectedModel(custom, custom);
            return;
        }

        var selected = _defaultModel.Value?.Trim();
        if (string.IsNullOrWhiteSpace(selected) || selected == CliDefaultValue)
        {
            AgyCliService.SetSelectedModel(null, null);
            return;
        }

        var match = ModelChoices.FirstOrDefault(c => string.Equals(c.Value, selected, StringComparison.OrdinalIgnoreCase));
        AgyCliService.SetSelectedModel(selected, match?.Title ?? selected);
    }
}
