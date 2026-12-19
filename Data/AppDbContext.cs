using LegelisteApp.Data.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LegelisteApp.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; }
    public DbSet<Stall> Stalls { get; set; }
    public DbSet<DailyEntry> DailyEntries { get; set; }
    public DbSet<FeedDelivery> FeedDeliveries { get; set; }
    public DbSet<StallDurchgang> StallDurchgaenge { get; set; }
    public DbSet<OfflineKonflikt> OfflineKonflikte { get; set; }
    public DbSet<Silo> Silos { get; set; }
    public DbSet<LieferZaehlerReset> LieferZaehlerResets { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Unique constraint for StallId and Date (only one entry per stall per day)
        modelBuilder.Entity<DailyEntry>()
            .HasIndex(e => new { e.StallId, e.Date })
            .IsUnique();

        modelBuilder.Entity<OfflineKonflikt>().HasIndex(k => k.OfflineId).IsUnique();
        modelBuilder.Entity<OfflineKonflikt>()
            .HasOne(k => k.Creator).WithMany().HasForeignKey(k => k.CreatorId).OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<OfflineKonflikt>()
            .HasOne(k => k.Stall).WithMany().HasForeignKey(k => k.StallId).OnDelete(DeleteBehavior.Cascade);

        // Ein Silo mit Lieferungen oder Ställen kann nicht gelöscht werden
        modelBuilder.Entity<Stall>()
            .HasOne(s => s.Silo).WithMany(s => s.Staelle).HasForeignKey(s => s.SiloId).OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<FeedDelivery>()
            .HasOne(f => f.Silo).WithMany().HasForeignKey(f => f.SiloId).OnDelete(DeleteBehavior.NoAction);

        // Archivierte Einträge bleiben erhalten, auch wenn ein Durchgang gelöscht würde
        modelBuilder.Entity<DailyEntry>()
            .HasOne(e => e.Durchgang)
            .WithMany(d => d.DailyEntries)
            .HasForeignKey(e => e.DurchgangId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
