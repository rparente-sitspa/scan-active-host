using IpMonitor.Core;
using IpMonitor.Service.Web;

var builder = WebApplication.CreateBuilder(args);

// Come servizio Windows: avvio e arresto gestiti dal Service Control Manager, log anche nel registro eventi.
builder.Services.AddWindowsService(options => options.ServiceName = "IpMonitor");

var connectionString = IpMonitorServices.ResolveConnectionString(
    builder.Configuration.GetConnectionString("IpMonitor")
        ?? throw new InvalidOperationException("Manca ConnectionStrings:IpMonitor in appsettings.json"),
    builder.Environment.ContentRootPath);
builder.Services.AddIpMonitorCore(connectionString);
builder.Services.AddIpMonitorWeb();

var app = builder.Build();

// Le reti di prova si caricano solo in sviluppo e solo con la tabella vuota.
var seed = app.Environment.IsDevelopment()
    ? app.Configuration.GetSection("IpMonitor:SeedNetworks").Get<List<SeedNetwork>>()
    : null;
await app.Services.InitializeIpMonitorAsync(seed);

app.UseIpMonitorWeb();

await app.RunAsync();

/// <summary>Visibile ai test di integrazione (WebApplicationFactory).</summary>
public partial class Program;
