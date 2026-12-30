using AgyCliCompanion.Pages;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion;

public sealed partial class AgyCommandsProvider : CommandProvider
{
    private readonly ICommandItem[] _topLevelCommands;
    private readonly IFallbackCommandItem[] _fallbackCommands;
    private readonly AgySettingsManager _settingsManager = new();

    public AgyCommandsProvider()
    {
        Id = "Community.AgyCliCompanion";
        DisplayName = "AGY CLI Companion (Unofficial)";
        Icon = AgyIcons.Logo;
        Settings = _settingsManager.Settings;

        var usagePage = new UsagePage();

        _topLevelCommands =
        [
            new CommandItem(new AgyMainPage(usagePage))
            {
                Title = "AGY",
                Subtitle = "Unofficial companion for AGY CLI",
                Icon = AgyIcons.Logo,
            },
        ];

        _fallbackCommands = [new QuotaFallbackItem(usagePage)];

        AgyCliService.RefreshUsageIfStaleInBackground(TimeSpan.FromMinutes(3));
    }

    public override ICommandItem[] TopLevelCommands()
    {
        AgyCliService.RefreshUsageIfStaleInBackground(TimeSpan.FromMinutes(3));
        return _topLevelCommands;
    }

    public override IFallbackCommandItem[] FallbackCommands() => _fallbackCommands;
}

internal sealed partial class QuotaFallbackItem : FallbackCommandItem
{
    private static readonly string[] Triggers = ["quota", "usage", "limits", "cuota", "agy"];
    private readonly UsagePage _usagePage;

    public QuotaFallbackItem(UsagePage usagePage)
        : base(usagePage, "AGY Quota", "agy.fallback.quota")
    {
        _usagePage = usagePage;
        Title = string.Empty;
        Subtitle = string.Empty;
        Icon = AgyIcons.Quota;

        AgyCliService.UsageUpdated += _ =>
        {
            if (!string.IsNullOrEmpty(Title))
            {
                Subtitle = AgyCliService.CachedUsage?.CompactSubtitle ?? "Check 5-hour and weekly quota";
            }
        };
    }

    public override void UpdateQuery(string query)
    {
        var trimmed = query?.Trim() ?? string.Empty;
        if (trimmed.Length < 2)
        {
            Title = string.Empty;
            Subtitle = string.Empty;
            return;
        }

        var lower = trimmed.ToLowerInvariant();
        var matches = Triggers.Any(t => t.StartsWith(lower, StringComparison.Ordinal) || lower.StartsWith(t, StringComparison.Ordinal));
        if (!matches)
        {
            Title = string.Empty;
            Subtitle = string.Empty;
            return;
        }

        AgyCliService.RefreshUsageIfStaleInBackground(TimeSpan.FromMinutes(3));
        Title = "AGY Quota";
        Subtitle = AgyCliService.CachedUsage?.CompactSubtitle ?? "Check 5-hour and weekly quota";
        Command = _usagePage;
    }
}
