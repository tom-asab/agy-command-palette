using AgyCliCompanion.Commands;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion.Pages;

internal sealed partial class AgyMainPage : DynamicListPage
{
    private readonly UsagePage _usagePage;
    private readonly ConversationsPage _conversationsPage = new();
    private string _query = string.Empty;

    public AgyMainPage(UsagePage sharedUsagePage)
    {
        _usagePage = sharedUsagePage;
        Id = "agy.main";
        Name = "AGY";
        Title = "AGY";
        PlaceholderText = "Type a prompt or search Quota, Conversations, Model...";
        Icon = AgyIcons.Logo;

        AgyCliService.UsageUpdated += _ =>
        {
            if (string.IsNullOrWhiteSpace(_query))
            {
                RaiseItemsChanged();
            }
        };

        AgyCliService.ModelChanged += () => RaiseItemsChanged();
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        _query = newSearch?.Trim() ?? string.Empty;
        AgyCliService.CleanupPendingEphemeralInBackground();
        RaiseItemsChanged();
    }

    public override IListItem[] GetItems()
    {
        if (!AgyCliService.IsAgyAvailable())
        {
            return
            [
                new ListItem(new OpenUrlCommand("https://antigravity.google"))
                {
                    Title = "AGY CLI not detected",
                    Subtitle = "Install the official Antigravity CLI (agy) and sign in to use this companion extension",
                    Icon = AgyIcons.Warning,
                },
            ];
        }

        var activeModel = AgyCliService.ActiveModelDisplay;
        var modelTag = AgyCliService.ActiveModelShortTag;

        if (string.IsNullOrWhiteSpace(_query))
        {
            AgyCliService.RefreshUsageIfStaleInBackground(TimeSpan.FromMinutes(3));
            return BuildQuickItems(activeModel, modelTag);
        }

        if (_query.StartsWith("/c ", StringComparison.OrdinalIgnoreCase))
        {
            var followText = _query[3..].Trim();
            if (!string.IsNullOrEmpty(followText))
            {
                return
                [
                    new ListItem(new AskAgyResultPage(followText, AgyCliService.SelectedModelId, activeModel, continueLast: true))
                    {
                        Title = followText,
                        Subtitle = $"Continue latest chat inline · {activeModel}",
                        Icon = AgyIcons.Continue,
                        Tags = [new Tag(modelTag)],
                    },
                    new ListItem(new TerminalLaunchCommand("Open latest chat in Terminal", "-c", "AGY", AgyIcons.Terminal))
                    {
                        Title = "Open latest chat in Terminal",
                        Subtitle = "wt agy -c",
                        Icon = AgyIcons.Terminal,
                    },
                ];
            }
        }

        var prompt = _query;
        var normalized = prompt.TrimStart('/').ToLowerInvariant();
        var items = new List<IListItem>();

        var matchingShortcuts = FindMatchingShortcuts(normalized, activeModel, modelTag);
        var isExactCommand = matchingShortcuts.Count > 0 && !prompt.Contains(' ');

        if (isExactCommand)
        {
            items.AddRange(matchingShortcuts);
        }

        items.Add(new ListItem(new AskAgyResultPage(prompt, AgyCliService.SelectedModelId, activeModel))
        {
            Title = prompt,
            Subtitle = $"Send to AGY · {activeModel}",
            Icon = AgyIcons.Logo,
            Tags = [new Tag(modelTag)],
            MoreCommands =
            [
                new CommandContextItem(new AskAgyResultPage(prompt, AgyCliService.SelectedModelId, activeModel, continueLast: true))
                {
                    Title = "Continue latest chat with this prompt",
                    Icon = AgyIcons.Continue,
                },
            ],
        });

        items.Add(new ListItem(new AnonymousCommand(() => AgyCliService.LaunchInteractivePromptInTerminal(prompt, AgyCliService.SelectedModelId))
        {
            Name = "Open in Terminal",
            Icon = AgyIcons.Terminal,
            Result = CommandResult.Dismiss(),
        })
        {
            Title = "Open in Terminal",
            Subtitle = $"Run \"{prompt}\" in Windows Terminal",
            Icon = AgyIcons.Terminal,
        });

        items.Add(new ListItem(new ModelPickerPage())
        {
            Title = "Change Model",
            Subtitle = $"Current: {activeModel}",
            Icon = AgyIcons.Model,
            Tags = [new Tag(modelTag)],
        });

        return [.. items];
    }

    private IListItem[] BuildQuickItems(string activeModel, string modelTag)
    {
        var quotaSubtitle = AgyCliService.CachedUsage?.CompactSubtitle ?? "Check 5-hour and weekly quota";
        return
        [
            new ListItem(_usagePage)
            {
                Title = "Quota",
                Subtitle = quotaSubtitle,
                Icon = AgyIcons.Quota,
            },
            new ListItem(_conversationsPage)
            {
                Title = "Conversations",
                Subtitle = "Browse, resume, or delete saved chats",
                Icon = AgyIcons.History,
            },
            new ListItem(new TerminalLaunchCommand("Continue Last Chat", "-c", "AGY", AgyIcons.Continue))
            {
                Title = "Continue Last Chat",
                Subtitle = "Resume your latest session in Windows Terminal",
                Icon = AgyIcons.Continue,
            },
            new ListItem(new TerminalLaunchCommand("Agent View", "agentview", "AGY Agent View", AgyIcons.AgentView))
            {
                Title = "Agent View",
                Subtitle = "Monitor parallel sessions in Windows Terminal",
                Icon = AgyIcons.AgentView,
            },
            new ListItem(new ModelPickerPage())
            {
                Title = "Change Model",
                Subtitle = $"Current: {activeModel}",
                Icon = AgyIcons.Model,
                Tags = [new Tag(modelTag)],
            },
        ];
    }

    private List<IListItem> FindMatchingShortcuts(string normalized, string activeModel, string modelTag)
    {
        var quotaSubtitle = AgyCliService.CachedUsage?.CompactSubtitle ?? "Check 5-hour and weekly quota";
        var catalog = new (string[] Keywords, IListItem Item)[]
        {
            (
                ["quota", "usage"],
                new ListItem(_usagePage)
                {
                    Title = "Quota",
                    Subtitle = quotaSubtitle,
                    Icon = AgyIcons.Quota,
                }
            ),
            (
                ["chats", "conversations", "history"],
                new ListItem(_conversationsPage)
                {
                    Title = "Conversations",
                    Subtitle = "Browse, resume, or delete saved chats",
                    Icon = AgyIcons.History,
                }
            ),
            (
                ["continue", "c"],
                new ListItem(new TerminalLaunchCommand("Continue Last Chat", "-c", "AGY", AgyIcons.Continue))
                {
                    Title = "Continue Last Chat",
                    Subtitle = "Resume your latest session in Windows Terminal",
                    Icon = AgyIcons.Continue,
                }
            ),
            (
                ["agentview", "av"],
                new ListItem(new TerminalLaunchCommand("Agent View", "agentview", "AGY Agent View", AgyIcons.AgentView))
                {
                    Title = "Agent View",
                    Subtitle = "Monitor parallel sessions in Windows Terminal",
                    Icon = AgyIcons.AgentView,
                }
            ),
            (
                ["model", "models"],
                new ListItem(new ModelPickerPage())
                {
                    Title = "Change Model",
                    Subtitle = $"Current: {activeModel}",
                    Icon = AgyIcons.Model,
                    Tags = [new Tag(modelTag)],
                }
            ),
            (
                ["web", "hub"],
                new ListItem(new TerminalLaunchCommand("Web UI", "--hub", "AGY Hub", AgyIcons.WebHub))
                {
                    Title = "Web UI",
                    Subtitle = "Launch local web interface (agy --hub)",
                    Icon = AgyIcons.WebHub,
                }
            ),
        };

        var matches = new List<IListItem>();
        foreach (var (keywords, item) in catalog)
        {
            if (keywords.Any(k => k.StartsWith(normalized, StringComparison.OrdinalIgnoreCase) && (normalized.Length >= 2 || k == normalized)))
            {
                matches.Add(item);
            }
        }

        return matches;
    }
}
