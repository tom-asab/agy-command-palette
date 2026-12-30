using System.Runtime.InteropServices;
using Microsoft.CommandPalette.Extensions;

namespace AgyCliCompanion;

[Guid("4B8E1C92-7A3D-4E56-9F21-8C0D5A3E6B14")]
public sealed partial class AgyExtension : IExtension, IDisposable
{
    private readonly ManualResetEvent _extensionDisposedEvent;
    private readonly AgyCommandsProvider _provider = new();

    public AgyExtension(ManualResetEvent extensionDisposedEvent)
    {
        _extensionDisposedEvent = extensionDisposedEvent;
    }

    public object? GetProvider(ProviderType providerType)
    {
        return providerType switch
        {
            ProviderType.Commands => _provider,
            _ => null,
        };
    }

    public void Dispose()
    {
        AgyCliService.CleanupPendingEphemeralInBackground();
        _extensionDisposedEvent.Set();
    }
}
