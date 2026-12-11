using IpMonitor.Core.Networking;

namespace IpMonitor.Core.Tests.Networking;

public class NetworkRulesTests
{
    private static readonly ExistingNetwork[] s_nessuna = [];

    [Fact]
    public void Rete_valida_viene_normalizzata()
    {
        var cidr = NetworkRules.Validate("Uffici", "10.100.2.77/24", s_nessuna);

        Assert.Equal("10.100.2.0/24", cidr.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Il_nome_e_obbligatorio(string? nome)
    {
        var errore = Assert.Throws<NetworkValidationException>(
            () => NetworkRules.Validate(nome, "10.100.2.0/24", s_nessuna));

        Assert.Contains("nome è obbligatorio", errore.Message, StringComparison.Ordinal);
        Assert.Equal(NetworkField.Nome, errore.Field);
    }

    [Theory]
    [InlineData("10.100.300.0/24")]
    [InlineData("10.100.2.0/33")]
    [InlineData("fe80::/64")]
    [InlineData(null)]
    public void Il_cidr_deve_essere_valido(string? cidr)
    {
        var errore = Assert.Throws<NetworkValidationException>(
            () => NetworkRules.Validate("Uffici", cidr, s_nessuna));

        Assert.Contains("CIDR non valido", errore.Message, StringComparison.Ordinal);
        Assert.Equal(NetworkField.Cidr, errore.Field);
    }

    [Fact]
    public void Rifiuta_le_reti_piu_grandi_di_una_20()
    {
        var errore = Assert.Throws<NetworkValidationException>(
            () => NetworkRules.Validate("Tutto", "10.0.0.0/16", s_nessuna));

        Assert.Contains("/20", errore.Message, StringComparison.Ordinal);
        Assert.Equal(NetworkField.Cidr, errore.Field);
    }

    [Fact]
    public void Accetta_una_20()
    {
        Assert.Equal("10.0.0.0/20", NetworkRules.Validate("Grande", "10.0.0.0/20", s_nessuna).ToString());
    }

    [Fact]
    public void Rifiuta_una_rete_contenuta_in_un_altra()
    {
        ExistingNetwork[] esistenti = [new(1, "Sede", Cidr.Parse("10.100.0.0/22"))];

        var errore = Assert.Throws<NetworkValidationException>(
            () => NetworkRules.Validate("Uffici", "10.100.2.0/24", esistenti));

        Assert.Contains("Sede (10.100.0.0/22)", errore.Message, StringComparison.Ordinal);
        Assert.Equal(NetworkField.Cidr, errore.Field);
    }

    [Fact]
    public void Accetta_reti_adiacenti()
    {
        ExistingNetwork[] esistenti = [new(1, "Uffici", Cidr.Parse("10.100.2.0/24"))];

        Assert.Equal("10.100.3.0/24", NetworkRules.Validate("Lab", "10.100.3.0/24", esistenti).ToString());
    }

    [Fact]
    public void In_modifica_ignora_la_rete_stessa()
    {
        ExistingNetwork[] esistenti = [new(1, "Uffici", Cidr.Parse("10.100.2.0/23"))];

        var cidr = NetworkRules.Validate("Uffici", "10.100.2.0/24", esistenti, excludeId: 1);

        Assert.Equal("10.100.2.0/24", cidr.ToString());
    }
}
