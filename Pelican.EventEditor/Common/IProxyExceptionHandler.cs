using System.Net;

namespace Pelican.Events.Common;

/// <summary>
/// Интерфейс для обработки ошибок при проксировании запросов к другим сервисам
/// </summary>
public interface IProxyExceptionHandler
{
    /// <summary>
    /// Обработка ошибки ответа от проксируемого сервиса
    /// </summary>
    (int StatusCode, string Message) HandleProxyError(string serviceName, HttpResponseMessage response);
    
    /// <summary>
    /// Обработка исключения при обращении к проксируемому сервису
    /// </summary>
    (int StatusCode, string Message) HandleException(string serviceName, Exception ex);
}
