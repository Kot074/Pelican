using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pelican.Proxy.PelicanData;

namespace Pelican.Proxy.Email;

[ApiController]
[Route("api/pelican-data/email-settings")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EmailSettingsController(
    PelicanDataDbContext database,
    EmailPasswordProtector protector,
    EmailSender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(StatusCodes.Status403Forbidden);

        var settings = await ReadSettings(cancellationToken);
        return Ok(ToView(settings));
    }

    [HttpPut]
    [RequestSizeLimit(16 * 1024)]
    public async Task<IActionResult> Save(EmailSettingsUpdate request, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(StatusCodes.Status403Forbidden);

        var host = request.Host.Trim();
        var senderAddress = request.Sender.Trim();
        var username = string.IsNullOrWhiteSpace(request.Username) ? null : request.Username.Trim();
        if (Uri.CheckHostName(host) == UriHostNameType.Unknown || !EmailSettings.IsMailbox(senderAddress))
            return BadRequest(new { message = "Проверьте SMTP-сервер и адрес отправителя." });
        if (username is null && !string.IsNullOrEmpty(request.Password))
            return BadRequest(new { message = "Укажите SMTP-логин или очистите поле пароля." });

        var settings = await ReadSettings(cancellationToken);
        if (username is null)
        {
            settings.EncryptedPassword = null;
        }
        else if (!string.IsNullOrEmpty(request.Password))
        {
            try
            {
                settings.EncryptedPassword = protector.Encrypt(request.Password);
            }
            catch (CryptographicException)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable,
                    new { message = "Шифрование SMTP-пароля недоступно." });
            }
        }
        else if (!settings.CanKeepPassword(host, request.Port, request.ImplicitTls, username))
        {
            return BadRequest(new { message = "Введите SMTP-пароль для этих параметров подключения." });
        }

        settings.Host = host;
        settings.Port = request.Port;
        settings.ImplicitTls = request.ImplicitTls;
        settings.Sender = senderAddress;
        settings.Username = username;

        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Настройки изменил другой администратор. Обновите страницу и повторите сохранение." });
        }

        return Ok(ToView(settings));
    }

    [HttpPost("test")]
    [RequestSizeLimit(4 * 1024)]
    public async Task<IActionResult> SendTest(EmailTestRequest request, CancellationToken cancellationToken)
    {
        if (!User.IsInRole("Admin")) return StatusCode(StatusCodes.Status403Forbidden);

        var recipient = request.Recipient.Trim();
        if (!EmailSettings.IsMailbox(recipient))
            return BadRequest(new { message = "Введите адрес получателя." });

        try
        {
            await sender.SendAsync(recipient, "Pelican · Пробное письмо",
                "Это пробное письмо, отправленное из настроек Email в Pelican.", cancellationToken);
            return NoContent();
        }
        catch (EmailDeliveryException exception)
        {
            return UnprocessableEntity(new { message = exception.Message });
        }
    }

    private Task<EmailSettings> ReadSettings(CancellationToken cancellationToken) =>
        database.Set<EmailSettings>().SingleAsync(item => item.Id == EmailSettings.SharedId, cancellationToken);

    private static EmailSettingsView ToView(EmailSettings settings) =>
        new(settings.Host, settings.Port, settings.ImplicitTls, settings.Sender, settings.Username,
            settings.EncryptedPassword is not null);
}
