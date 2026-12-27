using System.Security.Cryptography;
using System.Text;

namespace FrameTrace.Persistence;

/// <summary>
/// Stores the optional AI API key encrypted with Windows DPAPI (CurrentUser scope) in a local file.
/// The key is never written to settings.json, logs, reports or the database.
/// </summary>
public sealed class DpapiSecretStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("FrameTrace.SecretStore.v1");
    private readonly string _filePath;

    public DpapiSecretStore(string? dataDirectory = null)
    {
        string dir = string.IsNullOrWhiteSpace(dataDirectory) ? JsonSettingsStore.DefaultDataDirectory : dataDirectory!;
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "secret.dat");
    }

    public bool HasSecret => !string.IsNullOrEmpty(GetSecret());

    public void SetSecret(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            Clear();
            return;
        }
        byte[] encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), Entropy, DataProtectionScope.CurrentUser);
        File.WriteAllText(_filePath, Convert.ToBase64String(encrypted));
    }

    public string? GetSecret()
    {
        try
        {
            if (!File.Exists(_filePath)) return null;
            byte[] encrypted = Convert.FromBase64String(File.ReadAllText(_filePath).Trim());
            byte[] plain = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain);
        }
        catch
        {
            return null;
        }
    }

    public void Clear()
    {
        try { if (File.Exists(_filePath)) File.Delete(_filePath); } catch { /* ignore */ }
    }
}
