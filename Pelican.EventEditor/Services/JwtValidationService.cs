using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Pelican.Events.Models;
using System.Net.Http.Headers;

namespace Pelican.Events.Services;

public class JwtValidationService : IJwtValidationService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<JwtValidationService> _logger;

    public JwtValidationService(IHttpClientFactory httpClientFactory, ILogger<JwtValidationService> logger)
    {
        _httpClient = httpClientFactory.CreateClient("UsersService");
        _logger = logger;
    }

    public async Task<CurrentUserDto?> ValidateTokenAsync(string token)
    {
        try
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/api/Login/me");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await _httpClient.SendAsync(request);

            if (response.IsSuccessStatusCode)
            {
                var user = await response.Content.ReadFromJsonAsync<CurrentUserDto>();
                _logger.LogInformation("JWT validated successfully for user {UserId}", user?.UserId);
                return user;
            }

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized ||
                response.StatusCode == System.Net.HttpStatusCode.Forbidden)
            {
                _logger.LogWarning("Invalid JWT token");
                return null;
            }

            _logger.LogError("Unexpected error validating JWT: {StatusCode}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError("Error validating JWT token; error type {ErrorType}", ex.GetType().Name);
            return null;
        }
    }
}
