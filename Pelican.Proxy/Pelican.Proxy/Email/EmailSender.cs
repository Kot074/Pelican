using System.Net.Sockets;
using System.Security.Cryptography;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using MimeKit;
using Pelican.Proxy.PelicanData;

namespace Pelican.Proxy.Email;

public sealed class EmailSender(PelicanDataDbContext database, EmailPasswordProtector protector)
{
    public async Task SendAsync(string recipient, string subject, string text, CancellationToken cancellationToken)
    {
        var settings = await database.Set<EmailSettings>().AsNoTracking()
            .SingleAsync(item => item.Id == EmailSettings.SharedId, cancellationToken);

        if (settings.Host is null || settings.Sender is null)
            throw new EmailDeliveryException("Сначала сохраните настройки SMTP.");

        string? password = null;
        if (settings.Username is not null)
        {
            try
            {
                password = protector.Decrypt(settings.EncryptedPassword ?? "");
            }
            catch (Exception exception) when (exception is CryptographicException or FormatException)
            {
                throw new EmailDeliveryException("Не удалось прочитать SMTP-пароль. Введите и сохраните его заново.");
            }
        }

        var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = text } };
        message.From.Add(MailboxAddress.Parse(settings.Sender));
        message.To.Add(MailboxAddress.Parse(recipient));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        using var client = new SmtpClient();
        var encryption = settings.ImplicitTls ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

        try
        {
            await client.ConnectAsync(settings.Host, settings.Port, encryption, timeout.Token);
            if (settings.Username is not null)
                await client.AuthenticateAsync(settings.Username, password!, timeout.Token);

            await client.SendAsync(message, timeout.Token);
        }
        catch (MailKit.Security.AuthenticationException)
        {
            throw new EmailDeliveryException("SMTP-сервер отклонил логин или пароль.");
        }
        catch (SslHandshakeException)
        {
            throw new EmailDeliveryException("Не удалось установить защищённое SMTP-соединение.");
        }
        catch (SmtpCommandException)
        {
            throw new EmailDeliveryException("SMTP-сервер отклонил команду или письмо. Проверьте настройки и адрес получателя.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new EmailDeliveryException("Истекло время ожидания ответа SMTP-сервера.");
        }
        catch (Exception exception) when (exception is IOException or SocketException or ProtocolException or NotSupportedException)
        {
            throw new EmailDeliveryException("Не удалось связаться с SMTP-сервером. Проверьте адрес, порт и режим TLS.");
        }
    }
}

public sealed class EmailDeliveryException(string message) : Exception(message);
