using IpMonitor.Core.Users;

namespace IpMonitor.Core.Tests.Users;

public class PasswordHasherTests
{
    private static readonly PasswordHasher s_hasher = new(new PasswordHashingOptions { Iterations = 1_000 });

    [Fact]
    public void L_hash_ha_il_formato_pbkdf2_con_iterazioni_salt_e_hash()
    {
        var hash = s_hasher.Hash("una-password-lunga");

        var parti = hash.Split('$');
        Assert.Equal(4, parti.Length);
        Assert.Equal("pbkdf2-sha256", parti[0]);
        Assert.Equal("1000", parti[1]);
        Assert.Equal(16, Convert.FromBase64String(parti[2]).Length);
        Assert.Equal(32, Convert.FromBase64String(parti[3]).Length);
        Assert.DoesNotContain("una-password-lunga", hash, StringComparison.Ordinal);
    }

    [Fact]
    public void La_stessa_password_produce_hash_diversi()
    {
        Assert.NotEqual(s_hasher.Hash("stessa-password"), s_hasher.Hash("stessa-password"));
    }

    [Fact]
    public void Verifica_la_password_corretta_e_rifiuta_quella_errata()
    {
        var hash = s_hasher.Hash("password-giusta");

        Assert.True(PasswordHasher.Verify("password-giusta", hash));
        Assert.False(PasswordHasher.Verify("password-sbagliata", hash));
        Assert.False(PasswordHasher.Verify("Password-giusta", hash));
    }

    [Fact]
    public void Verifica_con_le_iterazioni_salvate_nell_hash()
    {
        var vecchio = new PasswordHasher(new PasswordHashingOptions { Iterations = 500 }).Hash("password-giusta");

        Assert.True(PasswordHasher.Verify("password-giusta", vecchio));
    }

    [Theory]
    [InlineData("")]
    [InlineData("non-valido")]
    [InlineData("pbkdf2-sha256$x$AAAA$AAAA")]
    [InlineData("md5$1000$AAAA$AAAA")]
    public void Un_hash_illeggibile_non_verifica_mai(string hash)
    {
        Assert.False(PasswordHasher.Verify("qualsiasi", hash));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("123456789")]
    public void Una_password_sotto_i_10_caratteri_viene_rifiutata(string? password)
    {
        var errore = Assert.Throws<UserValidationException>(() => PasswordHasher.ValidateNewPassword(password));
        Assert.Contains("10 caratteri", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Una_password_di_10_caratteri_e_ammessa()
    {
        PasswordHasher.ValidateNewPassword("1234567890");
    }

    [Fact]
    public void Le_iterazioni_predefinite_sono_quelle_raccomandate_da_owasp()
    {
        Assert.Equal(600_000, new PasswordHashingOptions().Iterations);
    }
}
