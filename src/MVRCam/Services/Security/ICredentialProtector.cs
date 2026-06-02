namespace MVRCam.Services.Security;

public interface ICredentialProtector
{
    /// <summary>Protege um texto e devolve string Base64 segura para persistir.</summary>
    string Protect(string plainText);

    /// <summary>Reverte o Protect. Lanca em entrada invalida.</summary>
    string Unprotect(string protectedText);
}
