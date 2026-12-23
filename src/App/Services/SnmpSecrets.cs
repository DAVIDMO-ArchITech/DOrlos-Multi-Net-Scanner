using System.Security.Cryptography;
using System.Text;

namespace MultiNetScanner.Services;

/// <summary>
/// The SNMPv3 user, kept in settings.json with its passwords encrypted for this Windows user (DPAPI): another user,
/// or the same file copied to another PC, can't read them. Never written into scan files or plans.
/// </summary>
public sealed class SnmpV3Settings
{
    public string User { get; set; } = "";
    public SnmpAuth Auth { get; set; } = SnmpAuth.Sha256;
    public SnmpPriv Priv { get; set; } = SnmpPriv.Aes128;
    /// <summary>The v3 context, usually empty.</summary>
    public string Context { get; set; } = "";
    public string AuthSecret { get; set; } = "";
    public string PrivSecret { get; set; } = "";

    public bool IsSet => User.Length > 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public string AuthPassword { get => Unprotect(AuthSecret); set => AuthSecret = Protect(value); }
    [System.Text.Json.Serialization.JsonIgnore]
    public string PrivPassword { get => Unprotect(PrivSecret); set => PrivSecret = Protect(value); }

    public List<SnmpCredential> Credentials() => IsSet
        ? [SnmpCredential.V3(User, Auth, Auth == SnmpAuth.None ? "" : AuthPassword, Auth == SnmpAuth.None ? SnmpPriv.None : Priv, PrivPassword) with { Context = Context }]
        : [];

    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("DOrlos.MultiNetScanner.SnmpV3");

    private static string Protect(string plain) => plain.Length == 0 ? ""
        : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(plain), Entropy, DataProtectionScope.CurrentUser));

    private static string Unprotect(string secret)
    {
        if (secret.Length == 0) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(secret), Entropy, DataProtectionScope.CurrentUser)); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return ""; }
    }
}
