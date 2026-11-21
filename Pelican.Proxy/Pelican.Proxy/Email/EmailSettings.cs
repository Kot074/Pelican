using System.ComponentModel.DataAnnotations;
using System.Net.Mail;

namespace Pelican.Proxy.Email;

public sealed class EmailSettings
{
    public const int SharedId = 1;

    public int Id { get; set; } = SharedId;
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool ImplicitTls { get; set; }
    public string? Sender { get; set; }
    public string? Username { get; set; }
    public string? EncryptedPassword { get; set; }

    internal bool CanKeepPassword(string host, int port, bool implicitTls, string? username) =>
        EncryptedPassword is not null &&
        string.Equals(Host, host, StringComparison.OrdinalIgnoreCase) &&
        Port == port && ImplicitTls == implicitTls &&
        string.Equals(Username, username, StringComparison.Ordinal);

    internal static bool IsMailbox(string address) =>
        MailAddress.TryCreate(address, out var mailbox) &&
        string.Equals(mailbox.Address, address, StringComparison.Ordinal);
}

public sealed class EmailSettingsUpdate
{
    [Required, StringLength(253)]
    public string Host { get; init; } = "";

    [Range(1, 65535)]
    public int Port { get; init; }

    public bool ImplicitTls { get; init; }

    [Required, StringLength(254)]
    public string Sender { get; init; } = "";

    [StringLength(254)]
    public string? Username { get; init; }

    [StringLength(1024)]
    public string? Password { get; init; }
}

public sealed record EmailSettingsView(string? Host, int Port, bool ImplicitTls,
    string? Sender, string? Username, bool HasPassword);

public sealed record EmailTestRequest([Required, StringLength(254)] string Recipient);
