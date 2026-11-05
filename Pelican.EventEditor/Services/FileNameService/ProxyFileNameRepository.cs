using System.Net;
using System.Net.Http.Json;
using Pelican.Events.Models;

namespace Pelican.Events.Services.FileNameService;

public sealed class ProxyFileNameRepository(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor)
    : IFileNameRepository
{
    private const string Endpoint = "/api/pelican-data/file-names";

    public async Task<IReadOnlyList<FileNameDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, Endpoint);
        using var response = await CreateClient().SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<FileNameDto>>(cancellationToken: cancellationToken) ?? [];
    }

    public async Task<FileNameDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, $"{Endpoint}/{id}");
        using var response = await CreateClient().SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FileNameDto>(cancellationToken: cancellationToken);
    }

    public async Task<FileNameDto> CreateAsync(string name, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Post, Endpoint, new { name });
        using var response = await CreateClient().SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FileNameDto>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Proxy returned an empty FileName response.");
    }

    public async Task<FileNameDto?> UpdateAsync(int id, string? name, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Put, $"{Endpoint}/{id}", new { name });
        using var response = await CreateClient().SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FileNameDto>(cancellationToken: cancellationToken);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Delete, $"{Endpoint}/{id}");
        using var response = await CreateClient().SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    private HttpClient CreateClient() => httpClientFactory.CreateClient("ProxyService");

    private HttpRequestMessage CreateRequest(HttpMethod method, string uri, object? body = null)
    {
        var request = new HttpRequestMessage(method, uri);
        var authorization = httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authorization))
            request.Headers.TryAddWithoutValidation("Authorization", authorization);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }
}