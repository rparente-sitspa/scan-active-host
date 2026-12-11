using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace IpMonitor.Service.Web;

/// <summary>Finché l'utente deve cambiare password, ogni pagina porta al cambio password (spec accesso-utenti).</summary>
public sealed class MustChangePasswordFilter : IAsyncPageFilter
{
    private static readonly HashSet<string> s_allowed = ["/Account/Password", "/Account/Uscita", "/Account/Accesso", "/Errore"];

    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;

    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        if (context.HttpContext.User.MustChangePasswordNow() && !s_allowed.Contains(context.ActionDescriptor.ViewEnginePath))
        {
            context.Result = new RedirectResult("/password");
            return;
        }

        await next();
    }
}
