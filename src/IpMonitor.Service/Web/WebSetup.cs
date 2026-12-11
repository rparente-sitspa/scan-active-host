using System.Text.Encodings.Web;
using System.Text.Unicode;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.WebEncoders;

namespace IpMonitor.Service.Web;

/// <summary>Configurazione del sito: pagine, autenticazione, autorizzazione e pipeline.</summary>
public static class WebSetup
{
    public const string AdminPolicy = "Amministratore";

    public static readonly TimeSpan SessionTimeout = TimeSpan.FromHours(8);

    public static IServiceCollection AddIpMonitorWeb(this IServiceCollection services)
    {
        // Le lettere accentate restano tali nell'HTML invece di diventare entità come &#xE8;.
        // I caratteri pericolosi (<, >, &, virgolette) vengono codificati comunque.
        services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
        services.AddScoped<SessionValidator>();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.LoginPath = "/accesso";
                options.LogoutPath = "/uscita";
                options.AccessDeniedPath = "/errore/403";
                options.ReturnUrlParameter = "ReturnUrl";
                options.ExpireTimeSpan = SessionTimeout;
                options.SlidingExpiration = true;
                options.Cookie.Name = "IpMonitor";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;

                // Con HTTPS il cookie diventa Secure da solo: il passaggio è solo configurazione.
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.EventsType = typeof(SessionValidator);
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(AdminPolicy, p => p.RequireRole(Roles.Amministratore));

        services.AddRazorPages(options =>
        {
            options.Conventions.AuthorizeFolder("/Amministrazione", AdminPolicy);
        }).AddMvcOptions(options => options.Filters.Add<MustChangePasswordFilter>());
        return services;
    }

    public static WebApplication UseIpMonitorWeb(this WebApplication app)
    {
        app.UseSecurityHeaders();
        app.UseStatusCodePagesWithReExecute("/errore/{0}");
        app.UseRequestLocalization("it-IT");
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapStaticAssets().AllowAnonymous();
        app.MapRazorPages();
        app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        return app;
    }
}
