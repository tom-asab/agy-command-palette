using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion.Pages;

internal sealed partial class UsagePage : ListPage
{
    private IListItem[] _items = [];
    private bool _loading;

    public UsagePage()
    {
        Id = "agy.quota";
        Name = "Quota";
        Title = "AGY Quota";
        PlaceholderText = "Filter quota...";
        Icon = AgyIcons.Quota;

        if (AgyCliService.CachedUsage is { Success: true } cached)
        {
            ApplyResult(cached);
        }

        AgyCliService.UsageUpdated += OnUsageUpdated;
    }

    public override IListItem[] GetItems()
    {
        var cached = AgyCliService.CachedUsage;
        if (cached is { Success: true })
        {
            if (_items.Length == 0)
            {
                ApplyResult(cached);
            }

            if ((DateTime.Now - cached.FetchedAt).TotalMinutes >= 5 && !_loading)
            {
                _ = RefreshAsync(forceRefresh: true);
            }
        }
        else if (!_loading)
        {
            _ = RefreshAsync(forceRefresh: true);
        }

        return _items;
    }

    private void OnUsageUpdated(AgyUsageResult result)
    {
        ApplyResult(result);
        RaiseItemsChanged(_items.Length);
    }

    private async Task RefreshAsync(bool forceRefresh)
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        IsLoading = true;

        try
        {
            var result = await AgyCliService.GetUsageAsync(forceRefresh).ConfigureAwait(false);
            ApplyResult(result);
        }
        catch (Exception ex)
        {
            _items =
            [
                new ListItem(new AnonymousCommand(() => _ = RefreshAsync(true))
                {
                    Name = "Retry",
                    Icon = AgyIcons.Refresh,
                    Result = CommandResult.KeepOpen(),
                })
                {
                    Title = "Failed to fetch quota",
                    Subtitle = ex.Message,
                    Icon = AgyIcons.Quota,
                },
            ];
        }
        finally
        {
            IsLoading = false;
            _loading = false;
            RaiseItemsChanged(_items.Length);
        }
    }

    private void ApplyResult(AgyUsageResult result)
    {
        if (!result.Success || result.Buckets.Count == 0)
        {
            _items =
            [
                new ListItem(new AnonymousCommand(() => _ = RefreshAsync(true))
                {
                    Name = "Retry",
                    Icon = AgyIcons.Refresh,
                    Result = CommandResult.KeepOpen(),
                })
                {
                    Title = "Could not load quota",
                    Subtitle = result.Error ?? "No data returned",
                    Icon = AgyIcons.Quota,
                },
            ];
            return;
        }

        var refreshCmd = new AnonymousCommand(() => _ = RefreshAsync(true))
        {
            Name = "Refresh",
            Icon = AgyIcons.Refresh,
            Result = CommandResult.KeepOpen(),
        };

        var copyCmd = new AnonymousCommand(() => ClipboardHelper.SetText(result.PlainSummary))
        {
            Name = "Copy Summary",
            Icon = AgyIcons.Copy,
            Result = CommandResult.ShowToast(new ToastArgs
            {
                Message = "Quota summary copied",
                Result = CommandResult.KeepOpen(),
            }),
        };

        var list = new List<IListItem>(result.Buckets.Count + 1);
        foreach (var b in result.Buckets)
        {
            var (fg, bg) = GetPercentColors(b.Percent);

            list.Add(new ListItem(refreshCmd)
            {
                Title = $"{b.GroupShort} · {b.WindowLabel}",
                Subtitle = b.ResetSummary,
                Icon = b.GroupShort == "Gemini" ? AgyIcons.Logo : AgyIcons.Quota,
                Tags =
                [
                    new Tag($"{b.Bar}  {b.Percent}%")
                    {
                        Foreground = fg,
                        Background = bg,
                        ToolTip = string.IsNullOrWhiteSpace(b.ModelsHint)
                            ? $"{b.Percent}% remaining · {b.ResetSummary}"
                            : $"{b.Percent}% remaining · {b.ModelsHint}",
                    },
                ],
                MoreCommands =
                [
                    new CommandContextItem(copyCmd),
                    new CommandContextItem(refreshCmd),
                ],
            });
        }

        list.Add(new ListItem(refreshCmd)
        {
            Title = "Refresh quota",
            Subtitle = $"Last updated: {result.FetchedAt:HH:mm:ss}",
            Icon = AgyIcons.Refresh,
            MoreCommands = [new CommandContextItem(copyCmd)],
        });

        _items = [.. list];
    }

    private static (OptionalColor Foreground, OptionalColor Background) GetPercentColors(int percent)
    {
        if (percent >= 60)
        {
            return (ColorHelpers.FromRgb(110, 231, 160), ColorHelpers.FromArgb(42, 46, 204, 113));
        }

        if (percent >= 25)
        {
            return (ColorHelpers.FromRgb(252, 211, 77), ColorHelpers.FromArgb(48, 245, 158, 11));
        }

        return (ColorHelpers.FromRgb(252, 165, 165), ColorHelpers.FromArgb(52, 239, 68, 68));
    }
}
