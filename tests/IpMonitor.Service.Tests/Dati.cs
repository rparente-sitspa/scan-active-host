using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;

namespace IpMonitor.Service.Tests;

/// <summary>Reti e IP scritti direttamente nel database del sito, rispetto all'orologio della factory.</summary>
public static class Dati
{
    public static async Task<int> ReteAsync(IpMonitorFactory app, string nome, string cidr, bool attiva = true)
    {
        ArgumentNullException.ThrowIfNull(app);
        await using var db = app.CreateContext();
        var rete = new Network { Nome = nome, Cidr = cidr, Attiva = attiva, CreataIl = app.Time.GetUtcNow().UtcDateTime.AddDays(-200) };
        db.Networks.Add(rete);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return rete.Id;
    }

    public static async Task<int> IpAsync(IpMonitorFactory app, int reteId, string indirizzo, int? vistoGiorniFa, string? nome = null, string? mac = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        await using var db = app.CreateContext();
        DateTime? visto = vistoGiorniFa is { } g ? app.Time.GetUtcNow().UtcDateTime.AddDays(-g) : null;
        var ip = new IpAddress
        {
            NetworkId = reteId,
            Indirizzo = indirizzo,
            IndirizzoNum = Ipv4.Parse(indirizzo),
            PrimoVisto = visto,
            UltimoVisto = visto,
            HostnameCorrente = nome,
            Mac = mac,
        };
        db.IpAddresses.Add(ip);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ip.Id;
    }
}
