using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;

namespace IpMonitor.Core.Tests.Inventory;

public class IpListFilterTests
{
    private static IpListFilter Parse(string query) =>
        IpListFilter.Parse(query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))
            .Select(p => new KeyValuePair<string, string?>(Uri.UnescapeDataString(p[0]), p.Length > 1 ? Uri.UnescapeDataString(p[1].Replace('+', ' ')) : null)));

    [Fact]
    public void Senza_parametri_non_filtra_e_ordina_per_indirizzo()
    {
        var filtro = Parse(string.Empty);

        Assert.Equal(IpListFilter.Empty, filtro);
        Assert.Equal(IpListSort.Indirizzo, filtro.Ordina);
        Assert.False(filtro.Decrescente);
        Assert.Equal(string.Empty, filtro.ToQuery());
    }

    [Fact]
    public void Legge_tutti_i_parametri()
    {
        var filtro = Parse("rete=2&rete=5&visto=oltre&giorni=30&presenza_sotto=3&q=stamp&senza_nome=1&nome_duplicato=1&stato=da_eliminare&stato=nessuno&ordina=giorni_fa&verso=desc");

        Assert.Equal([2, 5], filtro.Reti);
        Assert.Equal(SeenFilter.Oltre, filtro.Visto);
        Assert.Equal(30, filtro.Giorni);
        Assert.Equal(3, filtro.PresenzaSotto);
        Assert.Equal("stamp", filtro.Testo);
        Assert.True(filtro.SenzaNome);
        Assert.True(filtro.NomeDuplicato);
        Assert.Equal([StatusFilter.Of(IpState.DaEliminare), StatusFilter.Nessuno], filtro.Stati);
        Assert.Equal(IpListSort.GiorniFa, filtro.Ordina);
        Assert.True(filtro.Decrescente);
    }

    [Theory]
    [InlineData("rete=2&rete=5")]
    [InlineData("visto=entro&giorni=7")]
    [InlineData("visto=mai")]
    [InlineData("presenza_sotto=3")]
    [InlineData("q=pc%20uffici")]
    [InlineData("senza_nome=1")]
    [InlineData("nome_duplicato=1")]
    [InlineData("stato=in_uso&stato=nessuno")]
    [InlineData("ordina=rete&verso=desc")]
    [InlineData("rete=1&visto=oltre&giorni=90&presenza_sotto=2&q=x&senza_nome=1&nome_duplicato=1&stato=liberato&ordina=tasso")]
    public void Andata_e_ritorno_dall_indirizzo(string query)
    {
        Assert.Equal(query, Parse(query).ToQuery());
        Assert.Equal(Parse(query), Parse(Parse(query).ToQuery()));
    }

    [Theory]
    [InlineData("rete=abc")]
    [InlineData("rete=-1")]
    [InlineData("visto=oltre&giorni=-5")]
    [InlineData("visto=oltre")]
    [InlineData("visto=ieri&giorni=3")]
    [InlineData("giorni=10")]
    [InlineData("presenza_sotto=0")]
    [InlineData("presenza_sotto=dieci")]
    [InlineData("q=%20%20")]
    [InlineData("senza_nome=forse")]
    [InlineData("stato=boh")]
    [InlineData("ordina=colonna_inesistente")]
    [InlineData("parametro_sconosciuto=1")]
    public void Un_valore_non_valido_viene_ignorato(string query)
    {
        Assert.Equal(IpListFilter.Empty, Parse(query));
    }

    [Fact]
    public void Il_testo_viene_ripulito_e_accorciato()
    {
        Assert.Equal("pc", Parse("q=%20pc%20").Testo);
        Assert.Equal(100, Parse("q=" + new string('a', 300)).Testo!.Length);
    }

    [Fact]
    public void Ordinare_per_la_stessa_colonna_inverte_il_verso()
    {
        var filtro = Parse("rete=1&ordina=rete");

        Assert.Equal("rete=1&ordina=rete&verso=desc", filtro.SortedBy(IpListSort.Rete).ToQuery());
        Assert.Equal("rete=1&ordina=nome", filtro.SortedBy(IpListSort.Nome).ToQuery());
        Assert.Equal("rete=1", filtro.SortedBy(IpListSort.Rete).SortedBy(IpListSort.Rete).SortedBy(IpListSort.Indirizzo).ToQuery());
    }
}
