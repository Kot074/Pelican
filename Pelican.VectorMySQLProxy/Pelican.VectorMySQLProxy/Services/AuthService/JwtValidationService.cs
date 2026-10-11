using Microsoft.Extensions.Options;
using Pelican.VectorMySQLProxy.DTOs;
using ILogger = Serilog.ILogger;

namespace Pelican.VectorMySQLProxy.Services.AuthService;

/// <summary>
/// Реализация валидации JWT токена через Users-сервис
/// </summary>
public class JwtValidationService : IJwtValidationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger _logger;
    private readonly string _baseUrl;

    public JwtValidationService(
        IHttpClientFactory httpClientFactory,
        ILogger logger,
        IOptionsMonitor<UsersServiceOptions> options)
    {
        _httpClient = httpClientFactory.CreateClient("UsersService");
        _logger = logger.ForContext<JwtValidationService>();
        _baseUrl = options.CurrentValue.BaseUrl;
    }

    public async Task<CurrentUserDto?> ValidateTokenAsync(string token)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/Login/me");
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

            var response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
            {
                _logger.Warning("JWT validation failed with status: {StatusCode}", response.StatusCode);
                return null;
            }

            var userDto = await response.Content.ReadFromJsonAsync<CurrentUserDto>();
            if (userDto == null)
            {
                _logger.Warning("Failed to deserialize CurrentUserDto from Users service");
                return null;
            }

            _logger.Information("JWT validated successfully for user: {UserId} ({Name})", userDto.UserId, userDto.Name);
            return userDto;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error validating JWT token");
            return null;
        }
    }
}

/// <summary>
/// Опции конфигурации Users-сервиса
/// </summary>
public class UsersServiceOptions
{
    public string BaseUrl { get; set; } = string.Empty;
}
