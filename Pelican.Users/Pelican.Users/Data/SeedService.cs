using Pelican.Users.Common;
using Pelican.Users.Models;

namespace Pelican.Users.Data;

public class SeedService
{
    private readonly ApplicationDbContext _context;

    public SeedService(ApplicationDbContext context)
    {
        _context = context;
    }

    public void Seed()
    {
        if (_context.Users.Any()) return;

        var adminUser = new User
        {
            Id = Guid.NewGuid(),
            Phone = PhoneNormalizer.Normalize("1234567890"),
            PasswordHash = PasswordHasher.Hash("123456"),
            Role = "Admin",
            Name = "System",
            LastName = "Admin",
            CreatedAt = DateTime.UtcNow
        };

        _context.Users.Add(adminUser);
        _context.SaveChanges();
    }
}
