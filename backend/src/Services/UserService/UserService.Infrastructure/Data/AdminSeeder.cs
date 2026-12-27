using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using UserService.Application.Common.Interfaces;
using UserService.Domain.Entities;
using UserService.Domain.Enums;

namespace UserService.Infrastructure.Data;

/// <summary>
/// Creates the first admin from the SeedAdmin settings. Registration only creates normal users,
/// so without this nobody could open the admin pages.
/// </summary>
public class AdminSeeder(
    UserDbContext db, IPasswordService passwords, IConfiguration config, ILogger<AdminSeeder> logger)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin, ct)) return;

        var password = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("There is no admin user. Set SeedAdmin:Password to create one.");
            return;
        }

        var username = config["SeedAdmin:Username"] ?? "admin";
        var email = config["SeedAdmin:Email"] ?? "admin@localhost";
        db.Users.Add(new User(username, email, "Administrator", passwords.Hash(password), UserRole.Admin));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Created the first admin user {Username}", username);
    }
}
