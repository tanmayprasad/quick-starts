using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;
using QuickStarts.Core;

namespace QuickStarts.App;

/// <summary>
/// A cheap fingerprint of everything the app list is built from. It is compared when the list is asked for, so nothing
/// has to watch the disk while the PC is idle.
/// </summary>
public static class Stamp
{
    private const string Packages = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

    public static string Compute(string dataDir)
    {
        // The first character is bumped when the scan records something new, so an old scan is made again.
        var text = new StringBuilder("3");
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        foreach (var special in new[] { Environment.SpecialFolder.StartMenu, Environment.SpecialFolder.CommonStartMenu })
        {
            var folder = Environment.GetFolderPath(special);
            if (!Directory.Exists(folder)) continue;
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
                text.Append(file.FullName).Append(file.LastWriteTimeUtc.Ticks).Append('|');
        }
        using (var key = Registry.CurrentUser.OpenSubKey(Packages))
            text.AppendJoin('|', key?.GetSubKeyNames() ?? []);
        text.Append(File.GetLastWriteTimeUtc(Path.Combine(dataDir, Customizations.FileName)).Ticks);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
