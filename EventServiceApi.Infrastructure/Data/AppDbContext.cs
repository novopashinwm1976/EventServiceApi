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

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Связь Booking -> Event (FK bookings.event_id -> events.id).
        // При удалении события его брони удаляются каскадно (OnDelete: Cascade).
        modelBuilder.Entity<Booking>()
            .HasOne(b => b.Event)
            .WithMany(e => e.Bookings)
            .HasForeignKey(b => b.EventId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}