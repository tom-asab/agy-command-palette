using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion;

internal sealed class AgySettingsManager : JsonSettingsManager
{
    private const string CliDefaultValue = "cli-default";

    private readonly List<ChoiceSetSetting.Choice> _modelChoices;
    private readonly ChoiceSetSetting _defaultModel;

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
        _modelChoices = BuildModelChoices();
        _defaultModel = new ChoiceSetSetting(
            "defaultModel",
            "Default Model",
            "Default model used for inline prompts in Command Palette (does not modify your terminal agy settings)",
            _modelChoices);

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

    private static List<ChoiceSetSetting.Choice> BuildModelChoices()
    {
        var list = new List<ChoiceSetSetting.Choice>
        {
            new("CLI Default (from agy settings)", CliDefaultValue),
        };

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { CliDefaultValue };
        foreach (var model in AgyCliService.CachedOrFallbackModels)
        {
            if (seen.Add(model.Id))
            {
                list.Add(new ChoiceSetSetting.Choice(model.Label, model.Id));
            }
        }

        return list;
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

        var match = _modelChoices.FirstOrDefault(c => string.Equals(c.Value, selected, StringComparison.OrdinalIgnoreCase));
        AgyCliService.SetSelectedModel(selected, match?.Title ?? selected);
    }
}
