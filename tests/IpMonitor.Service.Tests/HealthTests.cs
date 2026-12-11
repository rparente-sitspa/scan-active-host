using System.Net;

namespace IpMonitor.Service.Tests;

public class HealthTests
{
    [Fact]
    public async Task Health_risponde_senza_login()
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var client = app.CreateClient();

        var risposta = await client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, risposta.StatusCode);
    }
}
