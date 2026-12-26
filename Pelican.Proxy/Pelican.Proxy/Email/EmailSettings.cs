using System.ComponentModel.DataAnnotations;
using System.Net.Mail;

namespace Pelican.Proxy.Email;

public sealed class EmailSettings
{
    public const int SharedId = 1;
    public const int DefaultPort = 587;

    public int Id { get; set; } = SharedId;
    public string? Host { get; set; }
    public int Port { get; set; } = DefaultPort;
    public bool ImplicitTls { get; set; }
    public string? Sender { get; set; }
    public string? SenderDisplayName { get; set; }
    public string? Username { get; set; }
    public string? EncryptedPassword { get; set; }

    internal bool CanKeepPassword(string? host, string? sender) =>
        host is not null && sender is not null &&
        EncryptedPassword is not null &&
        string.Equals(Host, host, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Sender, sender, StringComparison.Ordinal) &&
        Port == DefaultPort && !ImplicitTls &&
        string.Equals(Username, sender, StringComparison.Ordinal);

    internal static bool IsMailbox(string address) =>
        MailAddress.TryCreate(address, out var mailbox) &&
        string.Equals(mailbox.Address, address, StringComparison.Ordinal);
}

public sealed class EmailSettingsUpdate
{
    [Required, StringLength(253)]
    public string Host { get; init; } = "";

    [Required, StringLength(254)]
    public string Sender { get; init; } = "";

    [StringLength(254)]
    public string? SenderDisplayName { get; init; }

    [StringLength(1024)]
    public string? Password { get; init; }
}

public sealed record EmailSettingsView(string? Host, string? Sender, string? SenderDisplayName, bool HasPassword);

public sealed record EmailTestRequest([Required, StringLength(254)] string Recipient);
