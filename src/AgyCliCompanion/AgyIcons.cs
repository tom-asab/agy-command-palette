using Microsoft.CommandPalette.Extensions.Toolkit;

namespace AgyCliCompanion;

internal static class AgyIcons
{
    public static IconInfo Logo { get; } = IconHelpers.FromRelativePath("Assets\\AppIcon.png");
    public static IconInfo Ask { get; } = new("\uE8BD");
    public static IconInfo History { get; } = new("\uE81C");
    public static IconInfo Quota { get; } = new("\uE9D9");
    public static IconInfo Terminal { get; } = new("\uE756");
    public static IconInfo Continue { get; } = new("\uE768");
    public static IconInfo AgentView { get; } = new("\uE80A");
    public static IconInfo WebHub { get; } = new("\uE774");
    public static IconInfo Copy { get; } = new("\uE8C8");
    public static IconInfo Refresh { get; } = new("\uE72C");
    public static IconInfo Model { get; } = new("\uE945");
    public static IconInfo Check { get; } = new("\uE73E");
    public static IconInfo Delete { get; } = new("\uE74D");
    public static IconInfo Warning { get; } = new("\uE7BA");
}
