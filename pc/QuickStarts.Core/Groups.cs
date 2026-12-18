using QuickStarts.Core.Plugins;

namespace QuickStarts.Core;

/// <summary>One app of a group. With <see cref="ActionId"/> the app's plugin is told that choice first.</summary>
/// <param name="DelaySeconds">How long to wait before starting it.</param>
/// <param name="ActionLabel">What the choice was called, so the PC can name it without asking the plugin.</param>
public sealed record GroupItem(string AppId, int DelaySeconds = 0, string? ActionId = null, string? ActionLabel = null);

/// <summary>Apps started or closed together, in order. Made on the PC only.</summary>
public sealed record AppGroup(string Id, string Name, List<GroupItem> Items)
{
    public const string FileName = "groups.json";
    public const int MaxItems = 12;
    public const int MaxDelaySeconds = 30;

    public static List<AppGroup> Load(string dir)
    {
        try { return DataDir.Load(Path.Combine(dir, FileName), Json.Default.ListAppGroup) ?? []; }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException) { return []; }
    }

    public static void Save(string dir, List<AppGroup> groups)
    {
        Directory.CreateDirectory(dir);
        DataDir.Save(Path.Combine(dir, FileName), groups, Json.Default.ListAppGroup);
    }
}

/// <summary>A group as the phone sees it.</summary>
public sealed record GroupInfo(string Id, string Name, List<string> AppIds);

/// <summary>What happened to one app of a group.</summary>
public sealed record GroupResult(string AppId, string Name, string Result, string? Message = null);

/// <summary>What a group needs from the PC. Apps are named by catalogue id only.</summary>
public interface IGroupActions
{
    /// <summary>Null when the app is hidden or gone.</summary>
    string? Name(string appId);
    bool IsOpen(string appId);
    string? Start(string appId);
    string? Close(string appId);
    /// <summary>Null when the plugin no longer offers this choice.</summary>
    Task<ActionOutcome?> ChooseAsync(string appId, string actionId);
}

public sealed class GroupRunner(IGroupActions actions, Func<TimeSpan, Task>? wait = null)
{
    private const string Gone = "An app no longer on the list";
    private static readonly TimeSpan SlowClose = TimeSpan.FromSeconds(3);
    private readonly HashSet<string> _busy = [];
    private readonly Func<TimeSpan, Task> _wait = wait ?? (t => Task.Delay(t));

    /// <returns>Null when this group is already being started or closed.</returns>
    public async Task<List<GroupResult>?> RunAsync(AppGroup group, bool close)
    {
        lock (_busy)
        {
            if (!_busy.Add(group.Id)) return null;   // a second tap must not start everything twice
        }
        try
        {
            var results = new List<GroupResult>();
            var items = group.Items.Take(AppGroup.MaxItems);
            // Closed in reverse, so what was started on top of something goes first.
            foreach (var item in close ? items.Reverse() : items)
                results.Add(close ? Close(item) : await StartAsync(item));
            if (results.Any(r => r.Result == "stillOpen"))
            {
                // Some apps, Store apps among them, take longer to go than a close waits. Look once more.
                await _wait(SlowClose);
                results = results.Select(r => r.Result == "stillOpen" && !actions.IsOpen(r.AppId) ? r with { Result = "closed" } : r).ToList();
            }
            return results;
        }
        finally
        {
            lock (_busy) _busy.Remove(group.Id);
        }
    }

    private async Task<GroupResult> StartAsync(GroupItem item)
    {
        if (actions.Name(item.AppId) is not { } name) return new GroupResult(item.AppId, Gone, "missing");
        GroupResult Done(string result, string? message = null) => new(item.AppId, name, result, message);
        try
        {
            var choice = item.ActionId is { Length: > 0 } id ? id : null;
            // Already open and nothing to choose: leave its window where it is.
            if (choice == null && actions.IsOpen(item.AppId)) return Done("alreadyOpen");
            if (item.DelaySeconds > 0) await _wait(TimeSpan.FromSeconds(Math.Min(item.DelaySeconds, AppGroup.MaxDelaySeconds)));

            string? message = null;
            if (choice != null)
            {
                if (await actions.ChooseAsync(item.AppId, choice) is not { } outcome)
                    return Done("failed", $"“{item.ActionLabel ?? "The saved choice"}” is no longer offered. Edit the group on the PC.");
                if (!outcome.Launch) return Done("done", outcome.Message);
                message = outcome.Message;
            }
            return actions.Start(item.AppId) switch
            {
                "started" => Done("started", message),
                null => Done("failed", message),
                _ => Done("alreadyOpen", message),
            };
        }
        catch (PluginException e) { return Done("failed", e.Message); }
        catch (Exception e)
        {
            Console.WriteLine($"group start failed: {e.Message}");
            return Done("failed");   // one app failing does not stop the rest
        }
    }

    private GroupResult Close(GroupItem item)
    {
        if (actions.Name(item.AppId) is not { } name) return new GroupResult(item.AppId, Gone, "missing");
        try { return new GroupResult(item.AppId, name, actions.Close(item.AppId) ?? "failed"); }
        catch (Exception e)
        {
            Console.WriteLine($"group close failed: {e.Message}");
            return new GroupResult(item.AppId, name, "failed");
        }
    }
}
