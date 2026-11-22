using System.Security.Cryptography;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Configuration;
using Pelican.Proxy.Email;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class EmailSettingsTests
{
    [Theory]
    [InlineData(SmtpErrorCode.SenderNotAccepted, SmtpStatusCode.MailboxUnavailable, "адрес отправителя (код 550)")]
    [InlineData(SmtpErrorCode.RecipientNotAccepted, SmtpStatusCode.MailboxUnavailable, "адрес получателя (код 550)")]
    [InlineData(SmtpErrorCode.MessageNotAccepted, SmtpStatusCode.ExceededStorageAllocation, "ограничения размера или хранилища (код 552)")]
    [InlineData(SmtpErrorCode.MessageNotAccepted, SmtpStatusCode.TransactionFailed, "содержимое письма (код 554)")]
    public void DescribesSmtpRejectionByStageAndStatus(SmtpErrorCode stage, SmtpStatusCode status, string text)
    {
        Assert.Contains(text, EmailSender.DescribeRejection(stage, status), StringComparison.Ordinal);
    }

    [Fact]
    public void EncryptsWithRandomNonceAndRejectsAChangedKeyOrPayload()
    {
        var protector = CreateProtector("first-test-key");
        const string password = " SMTP пароль ";
        var encrypted = protector.Encrypt(password);
        Assert.NotEqual(password, encrypted);
        Assert.NotEqual(encrypted, protector.Encrypt(password));
        Assert.Equal(password, protector.Decrypt(encrypted));
        Assert.ThrowsAny<CryptographicException>(() => CreateProtector("second-test-key").Decrypt(encrypted));

        var changed = Convert.FromBase64String(encrypted);
        changed[^1] ^= 1;
        Assert.ThrowsAny<CryptographicException>(() => protector.Decrypt(Convert.ToBase64String(changed)));
    }

    [Theory]
    [InlineData("SMTP.example.com", 587, false, "sender@example.com", true)]
    [InlineData("relay.example.com", 587, false, "sender@example.com", false)]
    [InlineData("smtp.example.com", 465, false, "sender@example.com", false)]
    [InlineData("smtp.example.com", 587, true, "sender@example.com", false)]
    [InlineData("smtp.example.com", 587, false, "legacy-login", false)]
    [InlineData("smtp.example.com", 587, false, null, false)]
    public void KeepsSavedPasswordOnlyForTheSameConnection(
        string host, int port, bool implicitTls, string? username, bool expected)
    {
        var settings = new EmailSettings
        {
            Host = "smtp.example.com",
            Sender = "sender@example.com",
            Port = port,
            ImplicitTls = implicitTls,
            Username = username,
            EncryptedPassword = "saved"
        };

        Assert.Equal(expected, settings.CanKeepPassword(host, "sender@example.com"));
        Assert.False(settings.CanKeepPassword(host, "different@example.com"));
    }

    [Theory]
    [InlineData("user@example.com", true)]
    [InlineData("User <user@example.com>", false)]
    [InlineData("user@example.com, second@example.com", false)]
    [InlineData("user", false)]
    public void AcceptsOnlyASinglePlainMailbox(string address, bool expected) =>
        Assert.Equal(expected, EmailSettings.IsMailbox(address));

    private static EmailPasswordProtector CreateProtector(string key) => new(
        new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ServiceAuthentication:Key"] = key }).Build());
}
