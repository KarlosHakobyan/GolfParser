using GolfParser.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace GolfParser.Api.Data;

public class GolfDbContext(DbContextOptions<GolfDbContext> options) : DbContext(options)
{
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<GolfPlayer> Players => Set<GolfPlayer>();
    public DbSet<AppUser> Users => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Tournament>().HasMany(x => x.Players)
            .WithOne().HasForeignKey(x => x.TournamentId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<GolfPlayer>().HasIndex(x => new { x.TournamentId, x.Name });
        modelBuilder.Entity<AppUser>().HasIndex(x => x.Username).IsUnique();
        modelBuilder.Entity<AppUser>().Property(x => x.Username).HasMaxLength(100).IsRequired();
        modelBuilder.Entity<AppUser>().Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
        modelBuilder.Entity<AppUser>().Property(x => x.Role).HasMaxLength(30).IsRequired();
    }
}
