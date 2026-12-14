using System.Security.Cryptography;
using System.Text;

namespace StreamOverlayController;

internal static class SecretStore
{
    public static string Protect(string? plain)
    {
        if (string.IsNullOrEmpty(plain))
            return "";

        byte[] enc = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(plain), null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(enc);
    }

    public static string Unprotect(string? protectedBase64)
    {
        if (string.IsNullOrWhiteSpace(protectedBase64))
            return "";

        try
        {
            byte[] dec = ProtectedData.Unprotect(
                Convert.FromBase64String(protectedBase64), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(dec);
        }
        catch
        {
            return "";   // más Windows-felhasználó / sérült adat
        }
    }
}