using IpMonitor.Core.Web;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Web;

public class ServerTimeTests
{
    private static readonly TimeZoneInfo s_roma = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    [Fact]
    public void Converte_da_utc_al_fuso_del_server_con_l_ora_legale()
    {
        var ora = new ServerTime(s_roma, new FakeTimeProvider());

        Assert.Equal("15/07/2026 14:00", ora.Format(new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc)));
        Assert.Equal("15/01/2026 13:00", ora.Format(new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public void Un_orario_mancante_diventa_vuoto()
    {
        Assert.Equal(string.Empty, new ServerTime(s_roma, new FakeTimeProvider()).Format(null));
    }

    [Fact]
    public void Oggi_e_il_giorno_nel_fuso_del_server()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 23, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateOnly(2026, 12, 11), new ServerTime(s_roma, time).Today);
    }

    [Fact]
    public void Formatta_anche_solo_la_data_e_solo_l_ora()
    {
        var ora = new ServerTime(s_roma, new FakeTimeProvider());
        var momento = new DateTime(2026, 12, 10, 19, 5, 0, DateTimeKind.Utc);

        Assert.Equal("10/12/2026", ora.FormatDate(momento));
        Assert.Equal("20:05", ora.FormatTime(momento));
        Assert.Equal("10/12/2026", ServerTime.FormatDay(new DateOnly(2026, 12, 10)));
    }
}
