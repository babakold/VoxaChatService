
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VoxaChatService.Data;
using VoxaChatService.Domain;

namespace VoxaChatService.Services.Auth;

public interface IUserService
{
    Task<User?> FindByUsernameAsync(string username, CancellationToken ct);
    Task<User> CreateAsync(string username, string password, CancellationToken ct);
    Task<bool> VerifyPasswordAsync(User user, string password);
}

public class UserService : IUserService
{
    private readonly VoxaChatDbContext _db;
    private readonly IPasswordHasher<User> _hasher;

    public UserService(VoxaChatDbContext db)
    {
        _db = db;
        _hasher = new PasswordHasher<User>();
    }

    public Task<User?> FindByUsernameAsync(string username, CancellationToken ct) =>
        _db.Users.SingleOrDefaultAsync(u => u.Username == username, ct);

    public async Task<User> CreateAsync(string username, string password, CancellationToken ct)
    {
        var user = new User { Id = Guid.NewGuid(), Username = username };
        user.PasswordHash = _hasher.HashPassword(user, password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync(ct);
        return user;
    }

    public Task<bool> VerifyPasswordAsync(User user, string password)
    {
        var res = _hasher.VerifyHashedPassword(user, user.PasswordHash, password);
        return Task.FromResult(res == PasswordVerificationResult.Success);
    }
}
