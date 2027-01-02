using EventServiceApi.Application.Interfaces;
using EventServiceApi.Domain.Models;
using EventServiceApi.Infrastructure.Data;

using Microsoft.EntityFrameworkCore;

namespace EventServiceApi.Infrastructure.Repositories;

/// <summary>
/// Репозитарий для работы с пользователями
/// </summary>
/// <param name="context"></param>
public class UserRepository(AppDbContext context) : IUserRepository
{
    private readonly AppDbContext _context = context;
    
    /// <inheritdoc/>
    public async Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await _context.Users.FirstOrDefaultAsync(u => u.Id == id, ct);

    /// <inheritdoc/>
    public async Task<User?> GetByLoginAsync(string login, CancellationToken ct = default)
        => await _context.Users.FirstOrDefaultAsync(u => u.Login == login, ct);

    /// <inheritdoc/>
    public async Task<bool> ExistsByLoginAsync(string login, CancellationToken ct = default)
        => await _context.Users.AnyAsync(u => u.Login == login, ct);

    /// <inheritdoc/>
    public async Task AddAsync(User user, CancellationToken ct = default)
    { 
        await _context.Users.AddAsync(user, ct);
        await _context.SaveChangesAsync(ct);
    }
}