using Microsoft.CommandPalette.Extensions;
using Shmuelie.WinRTServer;
using Shmuelie.WinRTServer.CsWinRT;

namespace AgyCliCompanion;

public static class Program
{
    [MTAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "-RegisterProcessAsComServer")
        {
            ComServer server = new();
            using ManualResetEvent extensionDisposedEvent = new(false);

            AgyExtension extensionInstance = new(extensionDisposedEvent);
            server.RegisterClass<AgyExtension, IExtension>(() => extensionInstance);
            server.Start();

            extensionDisposedEvent.WaitOne();
            server.Stop();
            server.UnsafeDispose();
        }
        else
        {
            Console.WriteLine("AGY CLI Companion must be launched by PowerToys Command Palette.");
        }
    }
}
