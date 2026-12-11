using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace IpMonitor.Core.Data;

public partial class IpMonitorDbContext(DbContextOptions<IpMonitorDbContext> options) : DbContext(options)
{
    public DbSet<Network> Networks => Set<Network>();

    public DbSet<IpAddress> IpAddresses => Set<IpAddress>();

    public DbSet<ScanRun> ScanRuns => Set<ScanRun>();

    public DbSet<PingSample> PingSamples => Set<PingSample>();

    public DbSet<DailyPresence> DailyPresence => Set<DailyPresence>();

    public DbSet<HostnameHistory> HostnameHistory => Set<HostnameHistory>();

    public DbSet<Setting> Settings => Set<Setting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // SQLite non conserva il "Kind": tutto è salvato in UTC e riletto come UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<ScanOutcome>().HaveConversion<ScanOutcomeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.Entity<Network>(e =>
        {
            e.ToTable("networks");
            e.Property(n => n.Nome).HasMaxLength(100);
            e.Property(n => n.Cidr).HasMaxLength(18);
            e.Property(n => n.Descrizione).HasMaxLength(500);
        });

        modelBuilder.Entity<IpAddress>(e =>
        {
            e.ToTable("ip_addresses");
            e.Property(i => i.Indirizzo).HasMaxLength(15);
            e.HasIndex(i => i.Indirizzo).IsUnique();
            e.HasIndex(i => i.NetworkId);
            e.HasOne(i => i.Network).WithMany().HasForeignKey(i => i.NetworkId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ScanRun>(e =>
        {
            e.ToTable("scan_runs");
            e.Property(r => r.Esito).HasMaxLength(20);
            e.HasIndex(r => r.Inizio);
        });

        modelBuilder.Entity<PingSample>(e =>
        {
            e.ToTable("ping_samples");
            e.HasKey(p => new { p.ScanRunId, p.IpId });
            e.HasIndex(p => new { p.IpId, p.ScanRunId });
            e.HasOne<ScanRun>().WithMany().HasForeignKey(p => p.ScanRunId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<IpAddress>().WithMany().HasForeignKey(p => p.IpId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DailyPresence>(e =>
        {
            e.ToTable("daily_presence");
            e.HasKey(d => new { d.IpId, d.Data });
            e.HasOne<IpAddress>().WithMany().HasForeignKey(d => d.IpId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<HostnameHistory>(e =>
        {
            e.ToTable("hostname_history");
            e.Property(h => h.Hostname).HasMaxLength(255);
            e.HasIndex(h => new { h.IpId, h.VistoFinoAl });
            e.HasOne<IpAddress>().WithMany().HasForeignKey(h => h.IpId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Setting>(e =>
        {
            e.ToTable("settings");
            e.HasKey(s => s.Chiave);
            e.Property(s => s.Chiave).HasMaxLength(100);
            e.Property(s => s.Valore).HasMaxLength(500);
        });

        // Colonne in snake_case: CollegataAlServer -> collegata_al_server, IpId -> ip_id.
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }
    }

    internal static string ToSnakeCase(string name) => UpperCase().Replace(name, "_$1").ToLowerInvariant();

    [GeneratedRegex("(?<!^)([A-Z])")]
    private static partial Regex UpperCase();

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class ScanOutcomeConverter() : ValueConverter<ScanOutcome, string>(
        v => v.ToString().ToLowerInvariant(),
        v => Enum.Parse<ScanOutcome>(v, ignoreCase: true));
}
