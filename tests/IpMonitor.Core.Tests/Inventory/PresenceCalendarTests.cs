using IpMonitor.Core.Inventory;

namespace IpMonitor.Core.Tests.Inventory;

public class PresenceCalendarTests
{
    // Giovedì.
    private static readonly DateOnly s_oggi = new(2026, 12, 10);

    [Fact]
    public void Copre_180_giorni_fino_a_oggi_compreso()
    {
        var calendario = PresenceCalendar.Build(s_oggi, []);

        Assert.Equal(180, calendario.Giorni.Count);
        Assert.Equal(new DateOnly(2026, 6, 14), calendario.Giorni[0].Data);
        Assert.Equal(s_oggi, calendario.Giorni[^1].Data);
    }

    [Fact]
    public void Le_colonne_partono_dal_lunedi()
    {
        // Il 14/06/2026 è una domenica: sei celle vuote da lunedì a sabato.
        Assert.Equal(6, PresenceCalendar.Build(s_oggi, []).CelleVuoteIniziali);
        // Con oggi venerdì 11/12 il primo giorno è lunedì 15/06: nessuna cella vuota.
        Assert.Equal(0, PresenceCalendar.Build(new DateOnly(2026, 12, 11), []).CelleVuoteIniziali);
    }

    [Fact]
    public void Distingue_presente_assente_e_non_scansionato()
    {
        var lunedi = new DateOnly(2026, 12, 7);
        var calendario = PresenceCalendar.Build(s_oggi, [(lunedi, 24, 8), (lunedi.AddDays(1), 24, 0)]);

        var giorni = calendario.Giorni.ToDictionary(g => g.Data);
        Assert.Equal(PresenceKind.Presente, giorni[lunedi].Tipo);
        Assert.Equal("presente", giorni[lunedi].Classe);
        Assert.Equal("07/12/2026: 8 risposte su 24 scansioni", giorni[lunedi].Descrizione);

        Assert.Equal(PresenceKind.Assente, giorni[lunedi.AddDays(1)].Tipo);
        Assert.Equal("08/12/2026: 0 risposte su 24 scansioni", giorni[lunedi.AddDays(1)].Descrizione);

        Assert.Equal(PresenceKind.NonScansionato, giorni[lunedi.AddDays(2)].Tipo);
        Assert.Equal("non-scansionato", giorni[lunedi.AddDays(2)].Classe);
        Assert.Equal("09/12/2026: non scansionato", giorni[lunedi.AddDays(2)].Descrizione);
    }

    [Fact]
    public void Usa_il_singolare_per_una_risposta_e_una_scansione() =>
        Assert.Equal(
            "10/12/2026: 1 risposta su 1 scansione",
            PresenceCalendar.Build(s_oggi, [(s_oggi, 1, 1)]).Giorni[^1].Descrizione);

    [Fact]
    public void I_giorni_prima_della_creazione_non_sono_scansionati()
    {
        var creato = s_oggi.AddDays(-9);
        var presenza = Enumerable.Range(0, 10).Select(g => (creato.AddDays(g), 24, 24));

        var calendario = PresenceCalendar.Build(s_oggi, presenza);

        Assert.All(calendario.Giorni.Where(g => g.Data < creato), g => Assert.Equal(PresenceKind.NonScansionato, g.Tipo));
        Assert.All(calendario.Giorni.Where(g => g.Data >= creato), g => Assert.Equal(PresenceKind.Presente, g.Tipo));
    }

    [Fact]
    public void Ignora_i_giorni_fuori_dalla_finestra()
    {
        var calendario = PresenceCalendar.Build(s_oggi, [(s_oggi.AddDays(-180), 24, 24), (s_oggi.AddDays(1), 24, 24)]);

        Assert.All(calendario.Giorni, g => Assert.Equal(PresenceKind.NonScansionato, g.Tipo));
    }
}
