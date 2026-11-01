using Microsoft.Extensions.Logging;
using System.Net;

namespace Pelican.Events.Common;

/// <summary>
/// Middleware для обработки ошибок при проксировании запросов к другим сервисам
/// </summary>
public class ProxyExceptionHandler : IProxyExceptionHandler
{
    private readonly ILogger<ProxyExceptionHandler> _logger;

    public ProxyExceptionHandler(ILogger<ProxyExceptionHandler> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Обработка ошибки ответа от проксируемого сервиса
    /// </summary>
    public (int StatusCode, string Message) HandleProxyError(string serviceName, HttpResponseMessage response)
    {
        var statusDescriptions = new Dictionary<HttpStatusCode, string>
        {
            { HttpStatusCode.BadRequest, "Неверный запрос" },
            { HttpStatusCode.Unauthorized, "Проблемы с авторизацией в сервисе {Service}" },
            { HttpStatusCode.Forbidden, "Доступ запрещён в сервисе {Service}" },
            { HttpStatusCode.NotFound, "Ресурс не найден в сервисе {Service}" },
            { HttpStatusCode.Conflict, "Конфликт данных в сервисе {Service}" },
            { HttpStatusCode.InternalServerError, "Внутренняя ошибка сервиса {Service}" }
        };

        var message = statusDescriptions.TryGetValue(response.StatusCode, out var desc)
            ? desc.Replace("{Service}", serviceName)
            : $"Ошибка сервиса {serviceName} (код {response.StatusCode})";

        _logger.LogError("Proxy error from {Service}: {StatusCode} - {Message}", serviceName, response.StatusCode, message);

        return ((int)response.StatusCode, message);
    }

    /// <summary>
    /// Обработка исключения при обращении к проксируемому сервису
    /// </summary>
    public (int StatusCode, string Message) HandleException(string serviceName, Exception ex)
    {
        var message = $"Ошибка обращения к сервису {serviceName}: {GetUserFriendlyMessage(ex)}";
        
        _logger.LogError(ex, "Exception calling {Service}", serviceName);
        
        return (500, message);
    }

    /// <summary>
    /// Получение понятного сообщения об ошибке для пользователя
    /// </summary>
    private string GetUserFriendlyMessage(Exception ex)
    {
        return ex switch
        {
            HttpRequestException => "Не удалось подключиться к сервису. Проверьте доступность сервиса",
            TimeoutException => "Превышено время ожидания ответа от сервиса",
            System.Net.Sockets.SocketException => "Ошибка сети при обращении к сервису",
            OperationCanceledException => "Запрос отменён (таймаут)",
            _ => ex.Message
        };
    }
}
