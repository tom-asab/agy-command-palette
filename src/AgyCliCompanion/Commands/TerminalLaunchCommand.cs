using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion.Commands;

internal sealed partial class TerminalLaunchCommand : InvokableCommand
{
    private readonly string _agyArguments;
    private readonly string _tabTitle;

    public TerminalLaunchCommand(string name, string agyArguments, string tabTitle = "AGY", IconInfo? icon = null)
    {
        Name = name;
        _agyArguments = agyArguments;
        _tabTitle = tabTitle;
        Icon = icon ?? AgyIcons.Terminal;
    }

    public override ICommandResult Invoke()
    {
        if (!AgyCliService.IsAgyAvailable())
        {
            return CommandResult.ShowToast("agy.exe not found. Install the official AGY CLI first.");
        }

        var ok = AgyCliService.LaunchInTerminal(_agyArguments, _tabTitle);
        return ok
            ? CommandResult.Dismiss()
            : CommandResult.ShowToast("Could not launch Windows Terminal with agy.");
    }
}
