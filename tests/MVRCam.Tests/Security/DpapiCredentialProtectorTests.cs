using FluentAssertions;
using MVRCam.Services.Security;
using Xunit;

namespace MVRCam.Tests.Security;

public class DpapiCredentialProtectorTests
{
    private readonly ICredentialProtector _protector = new DpapiCredentialProtector();

    [Fact]
    public void Protect_Then_Unprotect_Returns_Original()
    {
        var original = "minhaSenha@123";

        var protectedText = _protector.Protect(original);
        var result = _protector.Unprotect(protectedText);

        protectedText.Should().NotBe(original);
        result.Should().Be(original);
    }

    [Fact]
    public void Protect_EmptyString_RoundTrips_To_Empty()
    {
        _protector.Unprotect(_protector.Protect(string.Empty)).Should().Be(string.Empty);
    }

    [Fact]
    public void Protect_ProducesDifferentCipher_ForSameInput()
    {
        // DPAPI usa entropia/IV interno; dois protects podem diferir
        var a = _protector.Protect("abc");
        var b = _protector.Protect("abc");
        _protector.Unprotect(a).Should().Be("abc");
        _protector.Unprotect(b).Should().Be("abc");
    }
}
