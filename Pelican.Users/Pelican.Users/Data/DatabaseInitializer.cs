using Pelican.Users.Common;
using Pelican.Users.Services.ProxyDataService;

namespace Pelican.Users.Data;

public sealed class DatabaseInitializer(IProxyDataService proxyDataService, IConfiguration configuration)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (await proxyDataService.HasAdminAsync(cancellationToken)) return;

            var settings = InitialAdminSettings.LoadRequired(configuration);
            var now = DateTime.UtcNow;
            var admin = new ProxyCreateUserRequest(
                Guid.NewGuid(), settings.Name, settings.LastName, string.Empty, settings.Email,
                PhoneNormalizer.Normalize(settings.Phone), null, PasswordHasher.Hash(settings.Password), "Admin", now);
            await proxyDataService.BootstrapAdminAsync(admin, cancellationToken);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException("Users Proxy storage initialization failed; startup cannot continue.", exception);
        }
    }
}

public sealed record InitialAdminSettings(string Name, string LastName, string Email, string Phone, string Password)
{
    public static InitialAdminSettings LoadRequired(IConfiguration configuration)
    {
        static string Required(IConfiguration configuration, string name)
        {
            var value = configuration[$"InitialAdmin:{name}"];
            if (string.IsNullOrWhiteSpace(value))
                throw new InvalidOperationException($"InitialAdmin__{name} must be configured when no Admin account exists.");
            return value.Trim();
        }

        var settings = new InitialAdminSettings(
            Required(configuration, "Name"), Required(configuration, "LastName"),
            Required(configuration, "Email"), Required(configuration, "Phone"), Required(configuration, "Password"));

        if (!System.Net.Mail.MailAddress.TryCreate(settings.Email, out _))
            throw new InvalidOperationException("InitialAdmin__Email must be a valid email address.");
        try { _ = PhoneNormalizer.Normalize(settings.Phone); }
        catch (ArgumentException exception)
        {
            throw new InvalidOperationException("InitialAdmin__Phone must contain a valid phone number.", exception);
        }
        return settings;
    }
}