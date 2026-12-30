using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion.Pages;

internal sealed partial class ModelPickerPage : ListPage
{
    private bool _refreshStarted;

    public ModelPickerPage()
    {
        Name = "Change Model";
        Title = "Select Model";
        PlaceholderText = "Search available models...";
        Icon = AgyIcons.Model;
    }

    public override IListItem[] GetItems()
    {
        if (!_refreshStarted)
        {
            _refreshStarted = true;
            _ = LoadDynamicModelsAsync();
        }

        var defaultName = AgyCliService.DefaultAgyModelName;
        var currentId = AgyCliService.SelectedModelId;

        var items = new List<IListItem>
        {
            new ListItem(new AnonymousCommand(() => AgyCliService.SetSelectedModel(null, null))
            {
                Name = "Use CLI default",
                Icon = AgyIcons.Model,
                Result = CommandResult.GoBack(),
            })
            {
                Title = $"CLI Default ({defaultName})",
                Subtitle = "Uses your configured default model in agy",
                Icon = currentId is null ? AgyIcons.Check : AgyIcons.Model,
                Tags = currentId is null ? [new Tag("Active")] : [],
            },
        };

        foreach (var model in AgyCliService.CachedOrFallbackModels)
        {
            var isActive = string.Equals(currentId, model.Id, StringComparison.OrdinalIgnoreCase);
            var captured = model;

            items.Add(new ListItem(new AnonymousCommand(() => AgyCliService.SetSelectedModel(captured.Id, captured.Label))
            {
                Name = $"Use {captured.Label}",
                Icon = AgyIcons.Model,
                Result = CommandResult.GoBack(),
            })
            {
                Title = captured.Label,
                Subtitle = captured.Id,
                Icon = isActive ? AgyIcons.Check : AgyIcons.Model,
                Tags = isActive ? [new Tag("Active")] : [],
            });
        }

        return [.. items];
    }

    private async Task LoadDynamicModelsAsync()
    {
        IsLoading = true;
        try
        {
            await AgyCliService.GetAvailableModelsAsync(forceRefresh: false).ConfigureAwait(false);
        }
        finally
        {
            IsLoading = false;
            RaiseItemsChanged();
        }
    }
}
