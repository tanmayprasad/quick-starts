using System.Security.Cryptography;
using System.Text;

namespace QuickStarts.Core;

/// <summary>One pairing secret at a time: short-lived and usable once.</summary>
public sealed class PairingSecrets(Func<DateTimeOffset>? clock = null)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);
    private readonly Func<DateTimeOffset> _now = clock ?? (() => DateTimeOffset.UtcNow);
    private readonly object _gate = new();
    private byte[]? _secret;
    private DateTimeOffset _expires;

    public string Start()
    {
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        lock (_gate)
        {
            _secret = Encoding.ASCII.GetBytes(secret);
            _expires = _now() + Lifetime;
        }
        return secret;
    }

    public bool TryUse(string? secret)
    {
        lock (_gate)
        {
            if (_secret == null || secret == null || _now() > _expires) return false;
            if (!CryptographicOperations.FixedTimeEquals(_secret, Encoding.ASCII.GetBytes(secret))) return false;
            _secret = null;
            return true;
        }
    }
}
