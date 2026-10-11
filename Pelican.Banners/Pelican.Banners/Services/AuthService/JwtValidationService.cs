using Microsoft.Extensions.Options;
using Pelican.Banners.DTOs;

namespace Pelican.Banners.Services.AuthService;

/// <summary>
/// Опции конфигурации Users-сервиса
/// </summary>
public class UsersServiceOptions
{
    public string BaseUrl { get; set; } = string.Empty;
}

/// <summary>
/// Реализация валидации JWT токена через Users-сервис
/// </summary>
public class JwtValidationService : IJwtValidationService
{
    private readonly HttpClient _httpClient;

    public JwtValidationService(
        IHttpClientFactory httpClientFactory,
        IOptionsMonitor<UsersServiceOptions> options)
    {
        _httpClient = httpClientFactory.CreateClient("UsersService");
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
                return null;
            }

            var userDto = await response.Content.ReadFromJsonAsync<CurrentUserDto>();
            if (userDto == null)
            {
                return null;
            }

            return userDto;
        }
        catch
        {
            return null;
        }
    }
}
