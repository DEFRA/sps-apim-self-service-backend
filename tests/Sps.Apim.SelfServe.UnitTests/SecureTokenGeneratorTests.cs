using Sps.Apim.SelfServe.Infrastructure.AccountManagement;
using Xunit;

namespace Sps.Apim.SelfServe.UnitTests;

public sealed class SecureTokenGeneratorTests
{
    [Fact]
    public void Generate_returns_a_cryptographically_sized_base64url_token()
    {
        var token = SecureTokenGenerator.Generate();

        Assert.Equal(43, token.Length);
        Assert.DoesNotContain("=", token);
        Assert.All(token, character =>
            Assert.True(
                char.IsAsciiLetterOrDigit(character) || character is '-' or '_',
                $"Unexpected token character: {character}"));
        Assert.NotEqual(token, SecureTokenGenerator.Generate());
    }

    [Fact]
    public void Hash_returns_a_stable_sha256_hex_digest()
    {
        var hash = SecureTokenGenerator.Hash("activation-token");

        Assert.Equal(
            "B165BFEA92D50D0F92E08C97CF96FDC411C8FF16A4750C0D4D9A4096C88D8153",
            hash);
        Assert.Equal(hash, SecureTokenGenerator.Hash("activation-token"));
        Assert.NotEqual(hash, SecureTokenGenerator.Hash("different-token"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Hash_rejects_null_or_whitespace_tokens(string? token)
    {
        Assert.Throws<ArgumentException>(() => SecureTokenGenerator.Hash(token!));
    }
}
