using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QuickStarts.App;

/// <summary>Lock, restart and shut down. Sleep is left out: the phone could not wake the PC again.</summary>
public static partial class Power
{
    [LibraryImport("user32.dll")] private static partial int LockWorkStation();

    /// <returns>Whether Windows accepted it.</returns>
    public static bool Run(string action) => action switch
    {
        "lock" => LockWorkStation() != 0,
        "restart" => Shutdown("/r"),
        "shutdown" => Shutdown("/s"),
        _ => false,
    };

    private static bool Shutdown(string what)
    {
        // Zero delay on purpose: any delay makes Windows force apps closed, which loses unsaved work.
        var program = Path.Combine(Environment.SystemDirectory, "shutdown.exe");
        using var process = Process.Start(new ProcessStartInfo(program, $"{what} /t 0") { UseShellExecute = false, CreateNoWindow = true });
        // Still busy after a few seconds means it is under way.
        return process != null && (!process.WaitForExit(5000) || process.ExitCode == 0);
    }
}
