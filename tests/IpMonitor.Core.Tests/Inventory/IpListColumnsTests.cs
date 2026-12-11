using System.Text;
using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;

namespace IpMonitor.Core.Tests.Inventory;

public class IpListColumnsTests
{
    private static IpRow Riga(string indirizzo, long num) => new()
    {
        Id = (int)num,
        Indirizzo = indirizzo,
        IndirizzoNum = num,
        NetworkId = 1,
        Rete = "Uffici",
        ReteAttiva = true,
    };

    [Fact]
    public void Le_colonne_seguono_la_spec()
    {
        Assert.Equal(
            ["Indirizzo", "Rete", "Nome", "MAC", "Ultimo collegamento", "Giorni fa", "Giorni di presenza", "Tasso di risposta", "Stato"],
            IpListColumns.All.Select(c => c.Titolo));
        Assert.Equal(Enum.GetValues<IpListSort>(), IpListColumns.All.Select(c => c.Ordina));
    }

    [Fact]
    public void Un_ip_attivo_mostra_i_suoi_valori()
    {
        var riga = Riga("10.100.2.15", 15) with
        {
            Nome = "pc-015.sit.local",
            Mac = "00-11-22-33-44-55",
            // 09/12 16:30 UTC sono le 17:30 nel fuso +1 dello scenario.
            UltimoVisto = new DateTime(2026, 12, 9, 16, 30, 0, DateTimeKind.Utc),
            GiorniFa = 1,
            GiorniPresenza = 18,
            GiorniScansionati = 30,
            Tasso = 41.2,
            Stato = IpState.InUso,
        };

        Assert.Equal(
            ["10.100.2.15", "Uffici", "pc-015.sit.local", "00-11-22-33-44-55", "09/12/2026 17:30", "1", "18 su 30", "41%", "In uso"],
            IpListColumns.Values(riga, Scenario.OraFerma));
    }

    [Fact]
    public void I_valori_mancanti_non_sono_zero()
    {
        Assert.Equal(
            ["10.100.2.200", "Uffici", "", "", "mai visto", "", "n.d.", "n.d.", ""],
            IpListColumns.Values(Riga("10.100.2.200", 200), Scenario.OraFerma));
    }

    [Fact]
    public void Il_csv_ha_le_stesse_righe_colonne_e_ordine_della_vista()
    {
        IpRow[] vista =
        [
            Riga("10.100.2.9", 9),
            Riga("10.100.2.10", 10) with { Nome = "=cmd.sit.local", NomeDns = "=cmd.sit.local" },
            Riga("10.100.2.100", 100) with { Nome = "PC Rossi", NomeDns = "pc-100.sit.local" },
        ];

        var righe = Encoding.UTF8.GetString(IpListColumns.ToCsv(vista, Scenario.OraFerma)[3..])
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(4, righe.Length);
        Assert.Equal(
            "Indirizzo;Rete;Nome;Nome DNS;MAC;Ultimo collegamento;Giorni fa;Giorni di presenza;Tasso di risposta;Stato",
            righe[0]);
        Assert.Equal(["10.100.2.9", "10.100.2.10", "10.100.2.100"], righe[1..].Select(r => r.Split(';')[0]));
        Assert.Equal(["'=cmd.sit.local", "'=cmd.sit.local"], righe[2].Split(';')[2..4]);
        Assert.Equal(["PC Rossi", "pc-100.sit.local"], righe[3].Split(';')[2..4]);
        Assert.Equal(["", ""], righe[1].Split(';')[2..4]);
    }

    [Fact]
    public void Il_nome_del_file_usa_l_ora_del_server() =>
        Assert.Equal("ip-monitor-20261210-1300.csv", IpListColumns.ExportFileName(Scenario.OraFerma));
}
