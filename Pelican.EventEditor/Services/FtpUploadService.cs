using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pelican.Events.Common;
using Pelican.Events.Models;
using System.Net.Http.Headers;
using System.Text;

namespace Pelican.Events.Services;

public class FtpUploadService : IFtpUploadService
{
    private static readonly Dictionary<char, string> TranslitMap = new()
    {
        { 'Щ', "Shch" }, { 'щ', "shch" },
        { 'Х', "Kh" },   { 'х', "kh" },
        { 'Ж', "Zh" },   { 'ж', "zh" },
        { 'Ц', "Ts" },   { 'ц', "ts" },
        { 'Ч', "Ch" },   { 'ч', "ch" },
        { 'Ш', "Sh" },   { 'ш', "sh" },
        { 'А', "A" },    { 'а', "a" },
        { 'Б', "B" },    { 'б', "b" },
        { 'В', "V" },    { 'в', "v" },
        { 'Г', "G" },    { 'г', "g" },
        { 'Д', "D" },    { 'д', "d" },
        { 'Е', "E" },    { 'е', "e" },
        { 'Ё', "Yo" },   { 'ё', "yo" },
        { 'З', "Z" },    { 'з', "z" },
        { 'И', "I" },    { 'и', "i" },
        { 'Й', "Y" },    { 'й', "y" },
        { 'К', "K" },    { 'к', "k" },
        { 'Л', "L" },    { 'л', "l" },
        { 'М', "M" },    { 'м', "m" },
        { 'Н', "N" },    { 'н', "n" },
        { 'О', "O" },    { 'о', "o" },
        { 'П', "P" },    { 'п', "p" },
        { 'Р', "R" },    { 'р', "r" },
        { 'С', "S" },    { 'с', "s" },
        { 'Т', "T" },    { 'т', "t" },
        { 'У', "U" },    { 'у', "u" },
        { 'Ф', "F" },    { 'ф', "f" },
        { 'Э', "E" },    { 'э', "e" },
        { 'Ю', "Yu" },   { 'ю', "yu" },
        { 'Я', "Ya" },   { 'я', "ya" }
    };

    private readonly HttpClient _httpClient;
    private readonly ILogger<FtpUploadService> _logger;
    private readonly string _jwtToken;
    private readonly IProxyExceptionHandler _exceptionHandler;
    private readonly FtpSettings _settings;
    private readonly IHttpContextAccessor _contextAccessor;

    public FtpUploadService(
        IHttpClientFactory httpClientFactory,
        ILogger<FtpUploadService> logger,
        IHttpContextAccessor contextAccessor,
        IProxyExceptionHandler exceptionHandler,
        IOptions<FtpSettings> settings)
    {
        _httpClient = httpClientFactory.CreateClient("ProxyService");
        _logger = logger;
        _contextAccessor = contextAccessor;
        _exceptionHandler = exceptionHandler;
        _settings = settings.Value;

        var authHeader = contextAccessor?.HttpContext?.Request.Headers["Authorization"].ToString();
        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            _jwtToken = authHeader.Substring(7).Trim();
        else
            _jwtToken = string.Empty;
    }

    public async Task<string> UploadFileAsync(byte[] fileBytes, string fileName, DateTime uploadDate)
    {
        var stage = "prepare";
        try
        {
            var normalizedName = NormalizeFileName(fileName);
            var datePath = uploadDate.ToString(_settings.DatePathFormat);
            var uploadId = Guid.NewGuid().ToString("N");
            var remotePath = $"{_settings.BasePath}/{datePath}/{uploadId}/{normalizedName}";

            var url = $"/api/files?path={Uri.EscapeDataString(remotePath)}";

            var content = new ByteArrayContent(fileBytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

            var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
            if (!string.IsNullOrEmpty(_jwtToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _jwtToken);
            }

            stage = "Pelican.Proxy upload";
            using var requestToSend = request;
            using var response = await _httpClient.SendAsync(
                requestToSend,
                _contextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None);
            if (response.IsSuccessStatusCode)
            {
                return remotePath;
            }

            _logger.LogError("{Dependency} failed during {Operation} with HTTP {StatusCode} TraceId={TraceId}",
                "Pelican.Proxy", stage, (int)response.StatusCode, System.Diagnostics.Activity.Current?.TraceId.ToString());
            throw new HttpRequestException("Pelican.Proxy file upload failed.", null, response.StatusCode);
        }
        catch (OperationCanceledException) when (_contextAccessor.HttpContext?.RequestAborted.IsCancellationRequested == true)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            _logger.LogError("{Dependency} timed out during {Operation}; error type {ErrorType} TraceId={TraceId}",
                "Pelican.Proxy", stage, exception.GetType().Name, System.Diagnostics.Activity.Current?.TraceId.ToString());
            throw;
        }
        catch (HttpRequestException exception)
        {
            _logger.LogError("{Dependency} failed during {Operation} with category HttpRequest, type {ErrorType} TraceId={TraceId}",
                "Pelican.Proxy", stage, exception.GetType().Name, System.Diagnostics.Activity.Current?.TraceId.ToString());
            throw;
        }
    }

    public string NormalizeFileName(string fileName)
    {
        var result = new StringBuilder();
        var hasExtension = fileName.Contains('.');
        var extension = string.Empty;
        var nameWithoutExtension = fileName;

        if (hasExtension)
        {
            var lastDotIndex = fileName.LastIndexOf('.');
            extension = fileName.Substring(lastDotIndex);
            nameWithoutExtension = fileName.Substring(0, lastDotIndex);
        }

        foreach (var c in nameWithoutExtension)
        {
            if (TranslitMap.TryGetValue(c, out var translit))
            {
                result.Append(translit);
            }
            else if (char.IsLetterOrDigit(c))
            {
                result.Append(char.ToLowerInvariant(c));
            }
            else
            {
                result.Append('-');
            }
        }

        var normalizedName = result.ToString();
        if (string.IsNullOrEmpty(normalizedName))
        {
            normalizedName = Guid.NewGuid().ToString("N");
        }

        if (normalizedName.Length > _settings.MaxFileNameLength)
        {
            normalizedName = normalizedName[.._settings.MaxFileNameLength];
        }

        normalizedName += extension;
        return normalizedName;
    }
}
