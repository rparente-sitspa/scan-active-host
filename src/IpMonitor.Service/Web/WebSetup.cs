namespace IpMonitor.Service.Web;

/// <summary>Configurazione del sito: pagine, autenticazione, autorizzazione e pipeline.</summary>
public static class WebSetup
{
    public static IServiceCollection AddIpMonitorWeb(this IServiceCollection services)
    {
        services.AddRazorPages();
        return services;
    }

    public static WebApplication UseIpMonitorWeb(this WebApplication app)
    {
        app.UseSecurityHeaders();
        app.UseStatusCodePagesWithReExecute("/errore/{0}");
        app.UseRequestLocalization("it-IT");
        app.UseRouting();
        app.MapStaticAssets().AllowAnonymous();
        app.MapRazorPages();
        app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        return app;
    }
}
