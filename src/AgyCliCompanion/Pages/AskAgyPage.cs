using System.Text;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion.Pages;

internal sealed record ChatTurn(
    string Prompt,
    string Response,
    string ModelLabel,
    double DurationSeconds,
    int TotalTokens);

internal sealed partial class AskAgyFollowUpPage : DynamicListPage
{
    private readonly string _conversationId;
    private readonly string _conversationTitle;
    private readonly List<ChatTurn> _history;
    private readonly string _historyMarkdown;
    private readonly bool _isEphemeral;
    private string _query = string.Empty;

    public AskAgyFollowUpPage(
        string conversationId,
        string conversationTitle,
        List<ChatTurn>? history = null,
        bool isEphemeral = false)
    {
        _conversationId = conversationId;
        _conversationTitle = conversationTitle;
        _history = history is not null ? [.. history] : [];
        _isEphemeral = isEphemeral;
        _historyMarkdown = BuildHistoryMarkdown(_history, conversationId);

        Name = "Follow Up";
        Title = $"AGY · {conversationTitle}";
        PlaceholderText = "Type your follow-up and press Enter...";
        Icon = AgyIcons.Logo;
        ShowDetails = _history.Count > 0;

        AgyCliService.ModelChanged += () => RaiseItemsChanged();
    }

    public override void UpdateSearchText(string oldSearch, string newSearch)
    {
        _query = newSearch?.Trim() ?? string.Empty;
        RaiseItemsChanged();
    }

    public override IListItem[] GetItems()
    {
        var activeModel = AgyCliService.ActiveModelDisplay;
        var modelTag = AgyCliService.ActiveModelShortTag;
        var details = _history.Count > 0
            ? new Details { Title = "Current Chat", Body = _historyMarkdown }
            : null;

        var openTerminalItem = new ListItem(new AnonymousCommand(() =>
        {
            AgyCliService.MarkConversationKept(_conversationId);
            AgyCliService.LaunchInTerminal($"-r {_conversationId}", _conversationTitle);
        })
        {
            Name = "Open in Terminal",
            Icon = AgyIcons.Terminal,
            Result = CommandResult.Dismiss(),
        })
        {
            Title = "Open in Terminal",
            Subtitle = $"Keep and resume this chat in Windows Terminal ({_conversationId[..Math.Min(8, _conversationId.Length)]})",
            Icon = AgyIcons.Terminal,
            Details = details,
        };

        var modelItem = new ListItem(new ModelPickerPage())
        {
            Title = "Change Model",
            Subtitle = $"Current: {activeModel}",
            Icon = AgyIcons.Model,
            Tags = [new Tag(modelTag)],
            Details = details,
        };

        if (string.IsNullOrWhiteSpace(_query))
        {
            var items = new List<IListItem> { openTerminalItem, modelItem };
            if (_history.Count > 0)
            {
                var lastResp = _history[^1].Response;
                items.Add(new ListItem(new AnonymousCommand(() => ClipboardHelper.SetText(lastResp))
                {
                    Name = "Copy Last Response",
                    Icon = AgyIcons.Copy,
                    Result = CommandResult.ShowToast(new ToastArgs
                    {
                        Message = "Response copied",
                        Result = CommandResult.KeepOpen(),
                    }),
                })
                {
                    Title = "Copy Last Response",
                    Subtitle = "Copy to clipboard",
                    Icon = AgyIcons.Copy,
                    Details = details,
                });
            }

            items.Add(new ListItem(new AnonymousCommand(() =>
            {
                var id = _conversationId;
                _ = Task.Run(() => AgyCliService.DeleteConversationAsync(id));
            })
            {
                Name = "Clear Chat",
                Icon = AgyIcons.Delete,
                Result = CommandResult.ShowToast(new ToastArgs
                {
                    Message = "Chat cleared",
                    Result = CommandResult.GoHome(),
                }),
            })
            {
                Title = "Clear Chat",
                Subtitle = "Delete this conversation and return home",
                Icon = AgyIcons.Delete,
                Details = details,
            });

            return [.. items];
        }

        var prompt = _query;
        return
        [
            new ListItem(new AskAgyResultPage(
                prompt,
                modelId: AgyCliService.SelectedModelId,
                modelLabel: activeModel,
                existingConversationId: _conversationId,
                existingTitle: _conversationTitle,
                previousTurns: _history,
                isEphemeral: _isEphemeral))
            {
                Title = prompt,
                Subtitle = $"Send follow-up · {activeModel}",
                Icon = AgyIcons.Logo,
                Tags = [new Tag(modelTag)],
                Details = details,
            },
            openTerminalItem,
            modelItem,
        ];
    }

    internal static string BuildHistoryMarkdown(List<ChatTurn> turns, string? conversationId)
    {
        if (turns.Count == 0)
        {
            return string.IsNullOrWhiteSpace(conversationId)
                ? string.Empty
                : $"*Conversation `{conversationId}`*";
        }

        var sb = new StringBuilder();
        for (var i = 0; i < turns.Count; i++)
        {
            if (i > 0)
            {
                sb.AppendLine();
                sb.AppendLine("---");
                sb.AppendLine();
            }

            var t = turns[i];
            sb.AppendLine($"> {t.Prompt}");
            sb.AppendLine();
            sb.AppendLine(t.Response);

            var metaParts = new List<string> { t.ModelLabel };
            if (t.DurationSeconds > 0)
            {
                metaParts.Add($"{t.DurationSeconds:F1}s");
            }

            if (t.TotalTokens > 0)
            {
                metaParts.Add($"{t.TotalTokens:N0} tokens");
            }

            sb.AppendLine();
            sb.AppendLine($"*{string.Join(" · ", metaParts)}*");
        }

        return sb.ToString();
    }
}

internal sealed partial class AskAgyResultPage : ContentPage
{
    private readonly MarkdownContent _markdown = new();
    private readonly string _prompt;
    private readonly string? _modelId;
    private readonly string _modelLabel;
    private readonly bool _continueLast;
    private readonly string? _titleHint;
    private readonly List<ChatTurn> _turns;
    private readonly bool _isEphemeral;
    private string? _conversationId;
    private string _lastResponse = string.Empty;
    private bool _started;

    public AskAgyResultPage(
        string prompt,
        string? modelId = null,
        string? modelLabel = null,
        string? existingConversationId = null,
        string? existingTitle = null,
        bool continueLast = false,
        List<ChatTurn>? previousTurns = null,
        bool? isEphemeral = null)
    {
        _prompt = prompt.Trim();
        _modelId = modelId;
        _modelLabel = string.IsNullOrWhiteSpace(modelLabel) ? AgyCliService.ActiveModelDisplay : modelLabel;
        _conversationId = existingConversationId;
        _titleHint = existingTitle;
        _continueLast = continueLast;
        _turns = previousTurns is not null ? [.. previousTurns] : [];
        _isEphemeral = isEphemeral ?? (string.IsNullOrWhiteSpace(existingConversationId) && !continueLast);

        Name = "Send to AGY";
        Title = _prompt.Length > 52 ? $"{_prompt[..52]}…" : _prompt;
        Icon = AgyIcons.Logo;

        _markdown.Body = RenderPending();
        UpdateCommands();
    }

    public override IContent[] GetContent()
    {
        if (!_started)
        {
            _started = true;
            AgyCliService.CleanupPendingEphemeralInBackground(excludeConversationId: _conversationId);
            _ = RunAsync();
        }

        return [_markdown];
    }

    private string RenderPending()
    {
        var sb = new StringBuilder();
        if (_turns.Count > 0)
        {
            sb.AppendLine(AskAgyFollowUpPage.BuildHistoryMarkdown(_turns, _conversationId));
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
        }
        else if (_continueLast)
        {
            sb.AppendLine("*(continuing latest chat)*");
            sb.AppendLine();
        }

        sb.AppendLine($"> {_prompt}");
        sb.AppendLine();
        sb.AppendLine($"*Thinking with {_modelLabel}...*");
        return sb.ToString();
    }

    private async Task RunAsync()
    {
        IsLoading = true;
        try
        {
            var result = await AgyCliService.AskAsync(
                _prompt,
                model: _modelId,
                conversationId: _conversationId,
                continueLast: _continueLast).ConfigureAwait(false);

            if (result.Success)
            {
                if (!string.IsNullOrWhiteSpace(result.ConversationId))
                {
                    _conversationId = result.ConversationId;
                    if (_isEphemeral)
                    {
                        AgyCliService.RegisterEphemeralConversation(_conversationId);
                    }
                }

                _lastResponse = result.Response;
                _turns.Add(new ChatTurn(_prompt, result.Response, _modelLabel, result.DurationSeconds, result.TotalTokens));
                _markdown.Body = AskAgyFollowUpPage.BuildHistoryMarkdown(_turns, _conversationId);
            }
            else
            {
                var sb = new StringBuilder();
                if (_turns.Count > 0)
                {
                    sb.AppendLine(AskAgyFollowUpPage.BuildHistoryMarkdown(_turns, _conversationId));
                    sb.AppendLine();
                    sb.AppendLine("---");
                    sb.AppendLine();
                }

                sb.AppendLine($"> {_prompt}");
                sb.AppendLine();
                sb.AppendLine($"**Error:** {result.Error}");
                _markdown.Body = sb.ToString();
            }

            UpdateCommands();
        }
        catch (Exception ex)
        {
            _markdown.Body = $"> {_prompt}\n\n**Error:** {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void UpdateCommands()
    {
        var items = new List<IContextItem>();

        if (!string.IsNullOrWhiteSpace(_conversationId))
        {
            var id = _conversationId;
            items.Add(new CommandContextItem(new AskAgyFollowUpPage(id, _titleHint ?? Title, _turns, _isEphemeral))
            {
                Title = "Follow Up",
                Icon = AgyIcons.Ask,
            });

            items.Add(new CommandContextItem(new AnonymousCommand(() =>
            {
                AgyCliService.MarkConversationKept(id);
                AgyCliService.LaunchInTerminal($"-r {id}", _titleHint ?? "AGY Chat");
            })
            {
                Name = "Open in Terminal",
                Icon = AgyIcons.Terminal,
                Result = CommandResult.Dismiss(),
            }));
        }
        else
        {
            items.Add(new CommandContextItem(new AnonymousCommand(() => AgyCliService.LaunchInteractivePromptInTerminal(_prompt, _modelId))
            {
                Name = "Open in Terminal",
                Icon = AgyIcons.Terminal,
                Result = CommandResult.Dismiss(),
            }));
        }

        if (!string.IsNullOrWhiteSpace(_lastResponse))
        {
            items.Add(new CommandContextItem(new AnonymousCommand(() => ClipboardHelper.SetText(_lastResponse))
            {
                Name = "Copy Response",
                Icon = AgyIcons.Copy,
                Result = CommandResult.ShowToast(new ToastArgs
                {
                    Message = "Response copied",
                    Result = CommandResult.KeepOpen(),
                }),
            }));
        }

        if (!string.IsNullOrWhiteSpace(_conversationId))
        {
            var id = _conversationId;
            items.Add(new CommandContextItem(new AnonymousCommand(() =>
            {
                _ = Task.Run(() => AgyCliService.DeleteConversationAsync(id));
            })
            {
                Name = "Clear Chat",
                Icon = AgyIcons.Delete,
                Result = CommandResult.ShowToast(new ToastArgs
                {
                    Message = "Chat cleared",
                    Result = CommandResult.GoHome(),
                }),
            }));
        }

        Commands = [.. items];
    }
}
