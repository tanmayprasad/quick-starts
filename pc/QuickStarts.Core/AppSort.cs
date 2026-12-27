namespace QuickStarts.Core;

public enum SortKey { Added, Name, Source }

/// <summary>How the manager's app list is ordered. Only the list on the PC: the phone keeps its own order.</summary>
public static class AppSort
{
    public const string FileName = "apps-sort.txt";

    /// <summary>The default: the newest app first.</summary>
    public static (SortKey Key, bool Descending) Default => (SortKey.Added, true);

    /// <summary>Orders by the key; equal values (and apps with no date, which come last) are ordered by name, so the list never shuffles.</summary>
    public static List<T> Order<T>(IEnumerable<T> items, SortKey key, bool descending, Func<T, string> name, Func<T, string> source, Func<T, long> created)
    {
        var byName = StringComparer.CurrentCultureIgnoreCase;
        IEnumerable<T> ordered = key switch
        {
            SortKey.Name => descending ? items.OrderByDescending(name, byName) : items.OrderBy(name, byName),
            SortKey.Source => (descending ? items.OrderByDescending(source, byName) : items.OrderBy(source, byName)).ThenBy(name, byName),
            // Unknown dates (0) are last in either direction.
            _ => (descending ? items.OrderByDescending(i => created(i) == 0 ? long.MinValue : created(i)) : items.OrderBy(i => created(i) == 0 ? long.MaxValue : created(i))).ThenBy(name, byName),
        };
        return ordered.ToList();
    }

    public static (SortKey Key, bool Descending) Load(string dir)
    {
        try
        {
            var parts = File.ReadAllText(Path.Combine(dir, FileName)).Trim().Split(' ');
            if (parts.Length == 2 && Enum.TryParse<SortKey>(parts[0], true, out var key)) return (key, parts[1] == "desc");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Default;
    }

    public static void Save(string dir, SortKey key, bool descending)
    {
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, FileName), $"{key} {(descending ? "desc" : "asc")}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
