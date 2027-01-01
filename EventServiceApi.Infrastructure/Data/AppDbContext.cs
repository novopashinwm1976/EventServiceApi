using EventServiceApi.Domain.Models;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.Infrastructure.Data;

/// <summary>
/// Контекст базы данных приложения
/// </summary>
/// <param name="options"></param>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary>
    /// DbSet для работы с событиями
    /// </summary>
    public DbSet<Event> Events { get; set; }

    /// <summary>
    /// DbSet для работы с бронированиями
    /// </summary>
    public DbSet<Booking> Bookings { get; set; }

    /// <summary>
    /// DbSet для работы с пользователями
    /// </summary>
    public DbSet<User> Users { get; set; }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(b =>
        {
            b.HasIndex(u => u.Login).IsUnique();
            b.Property(u => u.Login).IsRequired();
            b.Property(u => u.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<Booking>()
            .HasOne(b => b.Event)
            .WithMany(e => e.Bookings)
            .HasForeignKey(b => b.EventId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Booking>()
            .HasOne(b => b.User)
            .WithMany(u => u.Bookings)
            .HasForeignKey(b => b.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}