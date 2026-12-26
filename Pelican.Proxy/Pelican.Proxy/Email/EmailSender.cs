using System.Net.Sockets;
using System.Security.Cryptography;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Pelican.Proxy.PelicanData;

namespace Pelican.Proxy.Email;

public interface IEmailSender
{
    Task SendAsync(string recipient, string subject, MimeEntity body, CancellationToken cancellationToken);
}

public sealed class EmailSender(PelicanDataDbContext database, EmailPasswordProtector protector, ILogger<EmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string recipient, string subject, MimeEntity body, CancellationToken cancellationToken)
    {
        var settings = await database.Set<EmailSettings>().AsNoTracking()
            .SingleAsync(item => item.Id == EmailSettings.SharedId, cancellationToken);

        if (settings.Host is null || settings.Sender is null)
            throw new EmailDeliveryException("Сначала сохраните настройки SMTP.");

        if (!settings.CanKeepPassword(settings.Host, settings.Sender))
            throw new EmailDeliveryException("Введите пароль и сохраните настройки SMTP.");

        string password;
        try
        {
            password = protector.Decrypt(settings.EncryptedPassword ?? "");
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            throw new EmailDeliveryException("Не удалось прочитать пароль. Введите и сохраните его заново.");
        }

        var message = new MimeMessage { Subject = subject, Body = body };
        message.From.Add(new MailboxAddress(settings.SenderDisplayName ?? string.Empty, settings.Sender));
        message.To.Add(MailboxAddress.Parse(recipient));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var client = new SmtpClient();
        var transferStarted = false;
        try
        {
            await client.ConnectAsync(settings.Host, EmailSettings.DefaultPort, SecureSocketOptions.StartTls, timeout.Token);
            await client.AuthenticateAsync(settings.Sender, password, timeout.Token);
            transferStarted = true;
            await client.SendAsync(message, timeout.Token);
        }
        catch (MailKit.Security.AuthenticationException)
        {
            throw new EmailDeliveryException("SMTP-сервер отклонил адрес отправителя или пароль.");
        }
        catch (SslHandshakeException)
        {
            throw new EmailDeliveryException("Не удалось установить защищённое SMTP-соединение.");
        }
        catch (SmtpCommandException error)
        {
            logger.LogWarning("SMTP rejected delivery at {Stage} with status {StatusCode}.", error.ErrorCode, (int)error.StatusCode);
            throw new EmailDeliveryException(DescribeRejection(error.ErrorCode, error.StatusCode), (int)error.StatusCode < 500);
        }
        catch (Exception exception) when (transferStarted &&
            exception is OperationCanceledException or IOException or SocketException or ProtocolException)
        {
            throw new EmailDeliveryUncertainException();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EmailDeliveryException("Истекло время ожидания ответа SMTP-сервера.");
        }
        catch (Exception exception) when (exception is IOException or SocketException or ProtocolException or NotSupportedException)
        {
            throw new EmailDeliveryException("Не удалось связаться с SMTP-сервером по STARTTLS на порту 587.");
        }
    }

    internal static string DescribeRejection(SmtpErrorCode stage, SmtpStatusCode status)
    {
        var code = (int)status;
        return stage switch
        {
            SmtpErrorCode.SenderNotAccepted => $"SMTP-сервер отклонил адрес отправителя (код {code}). Проверьте настройки отправителя.",
            SmtpErrorCode.RecipientNotAccepted => $"SMTP-сервер отклонил адрес получателя (код {code}). Проверьте адрес в карточке автора.",
            SmtpErrorCode.MessageNotAccepted when status is SmtpStatusCode.ExceededStorageAllocation =>
                $"SMTP-сервер отклонил письмо из-за ограничения размера или хранилища (код {code}).",
            SmtpErrorCode.MessageNotAccepted => $"SMTP-сервер отклонил содержимое письма (код {code}).",
            _ => $"SMTP-сервер отклонил команду отправки (код {code})."
        };
    }
}

public class EmailDeliveryException(string message, bool retryable = true) : Exception(message)
{
    internal bool Retryable { get; } = retryable;
}

public sealed class EmailDeliveryUncertainException()
    : EmailDeliveryException("Ответ SMTP не получен. Письмо могло быть принято сервером.");
