using System.Globalization;
using System.Text;

namespace QuickStarts.Core;

/// <summary>
/// When each app was last used, as far as this PC has seen: started from the phone, or found open with a window. Kept as
/// plain lines (id, a tab, Unix seconds) in the data folder. Saved at most once a minute, so polling never writes often.
/// </summary>
public sealed class AppUsage
{
    public const string FileName = "usage.txt";
    private readonly string _path;
    private readonly Dictionary<string, long> _seen = [];
    private readonly object _gate = new();
    private bool _dirty;
    private long _savedAt;

    public AppUsage(string dir)
    {
        _path = Path.Combine(dir, FileName);
        try
        {
            if (File.Exists(_path))
                foreach (var line in File.ReadAllLines(_path))
                {
                    var tab = line.IndexOf('\t');
                    if (tab > 0 && long.TryParse(line.AsSpan(tab + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var t)) _seen[line[..tab]] = t;
                }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public long Get(string id)
    {
        lock (_gate) return _seen.GetValueOrDefault(id);
    }

    /// <summary>Notes the app as used at <paramref name="now"/> (Unix seconds); written to disk when a minute has passed since the last write.</summary>
    public void Touch(string id, long now)
    {
        lock (_gate)
        {
            if (_seen.GetValueOrDefault(id) >= now) return;
            _seen[id] = now;
            _dirty = true;
            if (now - _savedAt >= 60) Save(now);
        }
    }

    public void Flush()
    {
        lock (_gate) if (_dirty) Save(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    private void Save(long now)
    {
        try
        {
            var text = new StringBuilder();
            // The newest 2000 are enough; the list is never shown, only compared.
            foreach (var e in _seen.OrderByDescending(e => e.Value).Take(2000)) text.Append(e.Key).Append('\t').Append(e.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            DataDir.Write(_path, Encoding.UTF8.GetBytes(text.ToString()));
            _dirty = false;
            _savedAt = now;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
