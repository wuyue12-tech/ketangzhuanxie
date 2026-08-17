using System.Security.Cryptography;
using System.Text;

namespace ClassroomOverlay.App.Security;

internal static class VolcengineCredentialStore
{
    private const string DevelopmentEnvironmentVariable = "CLASSROOM_VOLCENGINE_API_KEY";

    public static string ReadApiKey()
    {
        var encryptedPath = GetEncryptedPath();
        if (File.Exists(encryptedPath))
        {
            try
            {
                var encrypted = File.ReadAllBytes(encryptedPath);
                var clear = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                try
                {
                    return Encoding.UTF8.GetString(clear).Trim();
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(clear);
                }
            }
            catch (Exception ex) when (ex is CryptographicException or IOException or UnauthorizedAccessException)
            {
                return string.Empty;
            }
        }

        // Development-only fallback; the installer/configuration flow uses DPAPI.
        return Environment.GetEnvironmentVariable(DevelopmentEnvironmentVariable)?.Trim() ?? string.Empty;
    }

    public static bool HasSavedApiKey()
    {
        return !string.IsNullOrWhiteSpace(ReadApiKey());
    }

    public static void SaveApiKey(string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("API Key 不能为空。", nameof(apiKey));
        }

        var clear = Encoding.UTF8.GetBytes(apiKey.Trim());
        try
        {
            var encrypted = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
            var path = GetEncryptedPath();
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, encrypted);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clear);
        }
    }

    public static void DeleteApiKey()
    {
        var path = GetEncryptedPath();
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public static string GetEncryptedPath()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ClassroomOverlay",
            "secrets",
            "volcengine-api-key.bin");
    }
}
