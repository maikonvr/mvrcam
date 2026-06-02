using System.Security.Cryptography;
using System.Text;

namespace MVRCam.Services.Security;

/// <summary>Protege credenciais com Windows DPAPI no escopo do usuario atual.</summary>
public sealed class DpapiCredentialProtector : ICredentialProtector
{
    public string Protect(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);
        var bytes = Encoding.UTF8.GetBytes(plainText);
        var encrypted = ProtectedData.Protect(bytes, optionalEntropy: null, DataProtectionScope.CurrentUser);
        return Convert.ToBase64String(encrypted);
    }

    public string Unprotect(string protectedText)
    {
        ArgumentNullException.ThrowIfNull(protectedText);
        if (protectedText.Length == 0) return string.Empty;
        var encrypted = Convert.FromBase64String(protectedText);
        var bytes = ProtectedData.Unprotect(encrypted, optionalEntropy: null, DataProtectionScope.CurrentUser);
        return Encoding.UTF8.GetString(bytes);
    }
}
