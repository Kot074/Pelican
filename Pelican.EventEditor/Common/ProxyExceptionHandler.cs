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

        _logger.LogError(
            "Downstream dependency {Dependency} failed with status {StatusCode} TraceId={TraceId}",
            serviceName,
            (int)response.StatusCode,
            System.Diagnostics.Activity.Current?.TraceId.ToString());

        return ((int)response.StatusCode, message);
    }

    /// <summary>
    /// Обработка исключения при обращении к проксируемому сервису
    /// </summary>
    public (int StatusCode, string Message) HandleException(string serviceName, Exception ex)
    {
        var message = $"Ошибка обращения к сервису {serviceName}: {GetUserFriendlyMessage(ex)}";

        _logger.LogError(
            "Downstream dependency {Dependency} failed with category {ErrorCategory} TraceId={TraceId}",
            serviceName,
            GetErrorCategory(ex),
            System.Diagnostics.Activity.Current?.TraceId.ToString());
        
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
            OperationCanceledException { InnerException: TimeoutException } => "Превышено время ожидания ответа от сервиса",
            OperationCanceledException => "Запрос отменён",
            _ => "Произошла ошибка при обращении к сервису"
        };
    }

    private static string GetErrorCategory(Exception exception) => exception switch
    {
        TimeoutException => "Timeout",
        OperationCanceledException { InnerException: TimeoutException } => "Timeout",
        OperationCanceledException => "Canceled",
        HttpRequestException => "HttpRequest",
        System.Net.Sockets.SocketException => "Network",
        _ => "Unexpected"
    };
}
