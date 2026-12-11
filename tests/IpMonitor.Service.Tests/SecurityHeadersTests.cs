namespace IpMonitor.Service.Tests;

public class SecurityHeadersTests
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/accesso")]
    public async Task Ogni_risposta_ha_le_intestazioni_di_sicurezza(string indirizzo)
    {
        await using var app = await IpMonitorFactory.CreateAsync();
        using var client = app.CreateClient();

        using var risposta = await client.GetAsync(new Uri(indirizzo, UriKind.Relative), TestContext.Current.CancellationToken);

        var csp = Assert.Single(risposta.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("default-src 'self'", csp, StringComparison.Ordinal);
        Assert.Contains("script-src 'none'", csp, StringComparison.Ordinal);
        Assert.Contains("frame-ancestors 'none'", csp, StringComparison.Ordinal);
        Assert.Equal("nosniff", Assert.Single(risposta.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("DENY", Assert.Single(risposta.Headers.GetValues("X-Frame-Options")));
        Assert.Equal("same-origin", Assert.Single(risposta.Headers.GetValues("Referrer-Policy")));
    }
}
