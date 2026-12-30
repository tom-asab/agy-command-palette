using AgyCliCompanion.Pages;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion;

public sealed partial class AgyCommandsProvider : CommandProvider
{
    private readonly ICommandItem[] _topLevelCommands;
    private readonly CommandItem _quotaItem;
    private readonly AgySettingsManager _settingsManager = new();

    public AgyCommandsProvider()
    {
        Id = "Community.AgyCliCompanion";
        DisplayName = "AGY CLI Companion (Unofficial)";
        Icon = AgyIcons.Logo;
        Settings = _settingsManager.Settings;

        var usagePage = new UsagePage();

        _quotaItem = new CommandItem(usagePage)
        {
            Title = "AGY Quota",
            Subtitle = AgyCliService.CachedUsage?.CompactSubtitle ?? "Check 5-hour and weekly quota",
            Icon = AgyIcons.Quota,
        };

        AgyCliService.UsageUpdated += result =>
        {
            if (result.Success && !string.IsNullOrWhiteSpace(result.CompactSubtitle))
            {
                _quotaItem.Subtitle = result.CompactSubtitle;
            }
        };

        _topLevelCommands =
        [
            new CommandItem(new AgyMainPage(usagePage))
            {
                Title = "AGY",
                Subtitle = "Unofficial companion for AGY CLI",
                Icon = AgyIcons.Logo,
            },
            _quotaItem,
        ];

        AgyCliService.RefreshUsageIfStaleInBackground(TimeSpan.FromMinutes(3));
    }

    public override ICommandItem[] TopLevelCommands()
    {
        AgyCliService.RefreshUsageIfStaleInBackground(TimeSpan.FromMinutes(3));
        return _topLevelCommands;
    }

    public override IFallbackCommandItem[] FallbackCommands() => [];
}
