using System.Net;
using System.Net.Http.Json;
using Pelican.Users.Models;

namespace Pelican.Users.Services.ProxyDataService;

public sealed class ProxyDataService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IHttpContextAccessor httpContextAccessor) : IProxyDataService
{
    private const string BasePath = "/api/pelican-data";
    private const string ServiceKeyHeader = "X-Pelican-Service-Key";
    private HttpClient Client => httpClientFactory.CreateClient("ProxyService");

    public async Task<IReadOnlyList<ProxyUserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Get, $"{BasePath}/users");
        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<ProxyUserDto>>(cancellationToken: cancellationToken) ?? [];
    }

    public async Task<ProxyUserDto?> GetUserAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Get, $"{BasePath}/users/{id}");
        return await SendUserLookupAsync(request, cancellationToken);
    }

    public async Task<ProxyUserDto?> GetUserAsync(Guid id, string bearerToken, CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Get, $"{BasePath}/users/{id}", bearerToken);
        return await SendUserLookupAsync(request, cancellationToken);
    }

    private async Task<ProxyUserDto?> SendUserLookupAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProxyUserDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty user response.");
    }

    public async Task<ProxyUserDto?> GetUserByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Get, $"{BasePath}/users/by-email?email={Uri.EscapeDataString(email)}");
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProxyUserDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty user response.");
    }

    public async Task<ProxyUserCredentialDto?> GetCredentialsAsync(string phone, CancellationToken cancellationToken = default)
    {
        using var request = CreateServiceRequest(HttpMethod.Post, $"{BasePath}/users/credentials", new ProxyCredentialLookupRequest(phone));
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProxyUserCredentialDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty credential response.");
    }

    public async Task<bool> HasAdminAsync(CancellationToken cancellationToken = default)
    {
        using var request = CreateServiceRequest(HttpMethod.Post, $"{BasePath}/users/admin-exists");
        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<bool>(cancellationToken: cancellationToken);
    }

    public async Task<ProxyUserDto> CreateUserAsync(ProxyCreateUserRequest user, CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Post, $"{BasePath}/users", user);
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw await CreateUserConflictAsync(response, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProxyUserDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty user response.");
    }

    public async Task<ProxyUserDto> UpdateUserAsync(Guid id, ProxyUpdateUserRequest update, CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Put, $"{BasePath}/users/{id}", update);
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) throw new KeyNotFoundException("User not found.");
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw await CreateUserConflictAsync(response, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProxyUserDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty user response.");
    }

    public async Task<bool> DeleteUserAsync(Guid id, CancellationToken cancellationToken = default)
    {
        using var request = CreateUserRequest(HttpMethod.Delete, $"{BasePath}/users/{id}");
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        if (response.StatusCode == HttpStatusCode.Conflict)
            throw new InvalidOperationException(await ReadProblemDetailAsync(response, cancellationToken));
        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task<bool> BootstrapAdminAsync(ProxyCreateUserRequest admin, CancellationToken cancellationToken = default)
    {
        using var request = CreateServiceRequest(HttpMethod.Post, $"{BasePath}/users/bootstrap-admin", new ProxyBootstrapAdminRequest(admin));
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NoContent) return false;
        if (response.StatusCode == HttpStatusCode.Created) return true;
        response.EnsureSuccessStatusCode();
        return false;
    }

    public async Task<ProxyRefreshTokenDto> CreateRefreshTokenAsync(ProxyCreateRefreshTokenRequest refreshToken, CancellationToken cancellationToken = default)
    {
        using var request = CreateServiceRequest(HttpMethod.Post, $"{BasePath}/refresh-tokens", refreshToken);
        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ProxyRefreshTokenDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty refresh token response.");
    }

    public async Task RevokeRefreshTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        var payload = new ProxyRefreshTokenRevokeRequest(token, DateTime.UtcNow);
        using var request = CreateServiceRequest(HttpMethod.Post, $"{BasePath}/refresh-tokens/revoke", payload);
        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task<ProxyRefreshRotationResult> RotateRefreshTokenAsync(ProxyRefreshRotationRequest rotation, CancellationToken cancellationToken = default)
    {
        using var request = CreateServiceRequest(HttpMethod.Post, $"{BasePath}/refresh-tokens/rotate", rotation);
        using var response = await Client.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized) throw new UnauthorizedAccessException("Invalid refresh token");
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ProxyRefreshRotationResult>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty refresh rotation response.");
        if (result.RoleChanged) throw new UnauthorizedAccessException("Role changed, please login again");
        if (result.UserMismatch) throw new UnauthorizedAccessException("Refresh token does not match user");
        if (!result.Rotated || result.RefreshToken is null) throw new UnauthorizedAccessException("Invalid refresh token");
        return result;
    }

    private HttpRequestMessage CreateUserRequest(HttpMethod method, string uri, object? body = null) =>
        CreateUserRequest(method, uri, null, body, true);

    private HttpRequestMessage CreateUserRequest(HttpMethod method, string uri, string authorizationOverride) =>
        CreateUserRequest(method, uri, authorizationOverride, null, false);

    private HttpRequestMessage CreateUserRequest(HttpMethod method, string uri, string? authorizationOverride, object? body, bool useIncomingAuthorization)
    {
        var request = new HttpRequestMessage(method, uri);
        var authorization = useIncomingAuthorization
            ? httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString()
            : authorizationOverride;
        if (string.IsNullOrWhiteSpace(authorization))
        {
            request.Dispose();
            throw new InvalidOperationException("An authenticated user bearer token is required for Proxy user CRUD.");
        }
        request.Headers.TryAddWithoutValidation("Authorization", authorization);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    private static async Task<string> ReadProblemDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProxyProblemDetails>(cancellationToken: cancellationToken);
        return problem?.Detail ?? "Proxy rejected the user operation.";
    }

    private sealed record ProxyProblemDetails(string? Detail);

    private static async Task<InvalidOperationException> CreateUserConflictAsync(
        HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var problem = await response.Content.ReadFromJsonAsync<ProxyProblemDetails>(cancellationToken: cancellationToken);
        var detail = problem?.Detail ?? string.Empty;
        if (detail.Contains("Phone", StringComparison.OrdinalIgnoreCase))
            detail = "Phone number already exists.";
        else if (detail.Contains("Email", StringComparison.OrdinalIgnoreCase))
            detail = "Email address already exists.";
        else if (string.IsNullOrWhiteSpace(detail))
            detail = "A user with the supplied phone or email already exists.";
        return new InvalidOperationException(detail);
    }

    private HttpRequestMessage CreateServiceRequest(HttpMethod method, string uri, object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        var serviceKey = configuration["ServiceAuthentication:Key"];
        if (string.IsNullOrWhiteSpace(serviceKey))
        {
            request.Dispose();
            throw new InvalidOperationException("ServiceAuthentication:Key must be configured for Users-to-Proxy calls.");
        }
        request.Headers.Add(ServiceKeyHeader, serviceKey);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }
}