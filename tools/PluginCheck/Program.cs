using QuickStarts.Core.Plugins;

// Checks a plugin package against the contract without a phone:
//   dotnet run --project tools/PluginCheck -- <file.qsplugin>
// With --into <data folder> it only installs, for scripts/e2e.ps1.
if (args is [var package, "--into", var dataDir])
{
    var problem = new PluginStore(dataDir).Install(Path.GetFullPath(package));
    Console.WriteLine(problem ?? "installed");
    return problem == null ? 0 : 1;
}
if (args.Length != 1) { Console.WriteLine("usage: PluginCheck <file.qsplugin>"); return 2; }

var temp = Directory.CreateTempSubdirectory("qs-check").FullName;
try
{
    var store = new PluginStore(temp);
    if (store.Install(Path.GetFullPath(args[0])) is { } problem) { Console.WriteLine("FAIL  " + problem); return 1; }
    var plugin = store.List().Single();
    var m = plugin.Manifest;
    Console.WriteLine($"OK    manifest: {m.Name} {m.Version} by {m.Publisher}");

    var first = m.Matches[0];
    var sample = new PluginApp("Sample", first.AppId ?? (first.Scheme is { } s ? s + "://sample" : "Sample.App"), first.Program ?? "");
    var panel = await new PluginHost(store).PanelAsync("sample", sample, PluginStore.ApiVersion);
    if (panel == null) { Console.WriteLine("FAIL  no panel for an app the manifest matches"); return 1; }
    Console.WriteLine($"OK    panel.get: \"{panel.Title}\" with {panel.Items.Count} items");
    return 0;
}
catch (PluginException e) { Console.WriteLine("FAIL  " + e.Message); return 1; }
finally { Directory.Delete(temp, true); }
