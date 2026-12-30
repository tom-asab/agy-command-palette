using AgyCliCompanion.Commands;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.System;

namespace AgyCliCompanion.Pages;

internal sealed partial class ConversationsPage : ListPage
{
    private AgyConversationsSummary? _currentSummary;
    private IListItem[] _items = [];
    private bool _loading;

    public ConversationsPage()
    {
        Id = "agy.conversations";
        Name = "Conversations";
        Title = "AGY Conversations";
        PlaceholderText = "Search conversations...";
        Icon = AgyIcons.History;

        if (AgyCliService.CachedConversations is { Error: null } cached)
        {
            ApplySummary(cached);
        }
    }

    public override IListItem[] GetItems()
    {
        var cached = AgyCliService.CachedConversations;
        if (cached is { Error: null })
        {
            if (_items.Length == 0)
            {
                ApplySummary(cached);
            }

            if ((DateTime.Now - cached.FetchedAt).TotalMinutes >= 2 && !_loading)
            {
                _ = LoadConversationsAsync(forceRefresh: true);
            }
        }
        else if (!_loading)
        {
            _ = LoadConversationsAsync(forceRefresh: true);
        }

        return _items;
    }

    private async Task LoadConversationsAsync(bool forceRefresh)
    {
        if (_loading)
        {
            return;
        }

        _loading = true;
        IsLoading = true;

        try
        {
            var summary = await AgyCliService.ListConversationsAsync(forceRefresh).ConfigureAwait(false);
            ApplySummary(summary);
        }
        catch (Exception ex)
        {
            _items =
            [
                new ListItem(new NoOpCommand())
                {
                    Title = "Failed to list conversations",
                    Subtitle = ex.Message,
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

    private void DeleteConversationFromList(AgyConversation conv)
    {
        if (_currentSummary is not null)
        {
            var remaining = _currentSummary.Items
                .Where(c => !string.Equals(c.Id, conv.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var updated = _currentSummary with
            {
                TotalCount = Math.Max(0, _currentSummary.TotalCount - 1),
                Items = remaining,
            };
            ApplySummary(updated);
            RaiseItemsChanged(_items.Length);
        }

        _ = Task.Run(async () =>
        {
            await AgyCliService.DeleteConversationAsync(conv.Id).ConfigureAwait(false);
        });
    }

    private void ApplySummary(AgyConversationsSummary summary)
    {
        _currentSummary = summary;

        if (!string.IsNullOrWhiteSpace(summary.Error))
        {
            _items =
            [
                new ListItem(new AnonymousCommand(() => _ = LoadConversationsAsync(true))
                {
                    Name = "Retry",
                    Icon = AgyIcons.Refresh,
                    Result = CommandResult.KeepOpen(),
                })
                {
                    Title = "Could not load conversations",
                    Subtitle = summary.Error,
                    Icon = AgyIcons.History,
                },
            ];
            return;
        }

        Title = $"Conversations ({summary.TotalCount})";
        var list = new List<IListItem>(summary.Items.Count + 1)
        {
            new ListItem(new AnonymousCommand(() => _ = LoadConversationsAsync(true))
            {
                Name = "Refresh",
                Icon = AgyIcons.Refresh,
                Result = CommandResult.KeepOpen(),
            })
            {
                Title = "Refresh list",
                Subtitle = $"{summary.TotalCount} saved · {summary.TotalSize}",
                Icon = AgyIcons.Refresh,
            },
        };

        foreach (var conv in summary.Items)
        {
            var captured = conv;
            var shortId = captured.Id[..8];
            var openCmd = new TerminalLaunchCommand(
                name: "Open in Terminal",
                agyArguments: $"-r {captured.Id}",
                tabTitle: captured.Title,
                icon: AgyIcons.Terminal);

            var continueInline = new AskAgyFollowUpPage(captured.Id, captured.Title);

            var copyId = new AnonymousCommand(() => ClipboardHelper.SetText(captured.Id))
            {
                Name = "Copy ID",
                Icon = AgyIcons.Copy,
                Result = CommandResult.ShowToast(new ToastArgs
                {
                    Message = "ID copied",
                    Result = CommandResult.KeepOpen(),
                }),
            };

            var confirmDeleteAction = new AnonymousCommand(() => DeleteConversationFromList(captured))
            {
                Name = "Delete",
                Icon = AgyIcons.Delete,
                Result = CommandResult.ShowToast(new ToastArgs
                {
                    Message = $"Deleted: {captured.Title}",
                    Result = CommandResult.KeepOpen(),
                }),
            };

            var deleteCmd = new AnonymousCommand(() => { })
            {
                Name = "Delete Conversation",
                Icon = AgyIcons.Delete,
                Result = CommandResult.Confirm(new ConfirmationArgs
                {
                    Title = "Delete Conversation",
                    Description = $"Permanently delete \"{captured.Title}\" ({captured.Size}) from agy history?",
                    PrimaryCommand = confirmDeleteAction,
                    IsPrimaryCommandCritical = true,
                }),
            };

            list.Add(new ListItem(openCmd)
            {
                Title = captured.Title,
                Subtitle = $"{captured.ModifiedText} · {shortId}",
                Icon = AgyIcons.History,
                Tags =
                [
                    new Tag(captured.Size),
                ],
                MoreCommands =
                [
                    new CommandContextItem(continueInline)
                    {
                        Title = "Follow Up Inline",
                        Icon = AgyIcons.Ask,
                    },
                    new CommandContextItem(deleteCmd)
                    {
                        Title = "Delete Conversation",
                        Icon = AgyIcons.Delete,
                        IsCritical = true,
                        RequestedShortcut = KeyChordHelpers.FromModifiers(ctrl: true, vkey: VirtualKey.Delete),
                    },
                    new CommandContextItem(copyId),
                ],
            });
        }

        _items = [.. list];
    }
}
