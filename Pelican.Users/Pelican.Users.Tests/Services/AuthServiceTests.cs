using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;
using Moq;
using Pelican.Users.Common;
using Pelican.Users.Models;
using Pelican.Users.Services.ProxyDataService;
using Xunit;

namespace Pelican.Users.Tests.Services.AuthService;

public sealed class AuthServiceTests
{
    private static readonly JwtSettings Settings = new()
    {
        Secret = "TestSecretKey123456789012345678901234", Issuer = "Pelican.Users",
        Audience = "Pelican.Users.Client", AccessExpirationMinutes = 60, RefreshExpirationDays = 7
    };

    [Fact]
    public async Task AuthenticateAsync_ReturnsTokenAndRefreshToken_WhenCredentialsValid()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        proxy.Setup(item => item.GetCredentialsAsync("9991234520", default)).ReturnsAsync(
            new ProxyUserCredentialDto(id, "Test", "User", "", "test@mail.ru", "9991234520", null,
                PasswordHasher.Hash("correct"), "Admin", now, null));
        proxy.Setup(item => item.CreateRefreshTokenAsync(It.IsAny<ProxyCreateRefreshTokenRequest>(), default))
            .ReturnsAsync((ProxyCreateRefreshTokenRequest token, CancellationToken _) =>
                new ProxyRefreshTokenDto(token.Id, token.UserId, token.Token, token.UserIdRef, token.ExpiresAt, DateTime.MinValue, token.CreatedAt));
        proxy.Setup(item => item.RevokeRefreshTokenAsync("revoked-token", default)).Returns(Task.CompletedTask);
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));

        var result = await service.AuthenticateAsync("9991234520", "correct");

        Assert.NotNull(result);
        Assert.Equal(id, result.UserId);
        Assert.Equal("Admin", result.Role);
        Assert.NotEmpty(new JwtSecurityTokenHandler().ReadJwtToken(result.Token).Claims);
        Assert.NotEmpty(result.RefreshToken);
    }

    [Fact]
    public async Task RevokeRefreshTokenAsync_DelegatesToProxy()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        proxy.Setup(item => item.RevokeRefreshTokenAsync("revoked-token", default)).Returns(Task.CompletedTask);
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        await service.RevokeRefreshTokenAsync("revoked-token");
        proxy.VerifyAll();
    }

    [Fact]
    public async Task AuthenticateAsync_ReturnsNull_WhenPasswordDoesNotMatch()
    {
        var proxy = new Mock<IProxyDataService>();
        proxy.Setup(item => item.GetCredentialsAsync("9991234521", default)).ReturnsAsync(
            new ProxyUserCredentialDto(Guid.NewGuid(), "Test", "User", "", "test@mail.ru", "9991234521", null,
                PasswordHasher.Hash("correct"), "User", DateTime.UtcNow, null));
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        Assert.Null(await service.AuthenticateAsync("9991234521", "wrong"));
    }

    [Fact]
    public async Task GetCurrentUserAsync_MapsProxyUser()
    {
        var proxy = new Mock<IProxyDataService>();
        var id = Guid.NewGuid();
        proxy.Setup(item => item.GetUserAsync(id, default)).ReturnsAsync(
            new ProxyUserDto(id, "Test", "User", "Petrovich", "test@mail.ru", "9991234523", null,
                "Admin", DateTime.UtcNow, null));
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        var result = await service.GetCurrentUserAsync(id);
        Assert.Equal("Test", result!.Name);
        Assert.Equal("Admin", result.Role);
    }

    [Fact]
    public async Task GenerateTokenAsync_EmitsValidJwt()
    {
        var service = new Pelican.Users.Services.AuthService.AuthService(new Mock<IProxyDataService>().Object, Options.Create(Settings));
        var token = await service.GenerateTokenAsync(new User { Id = Guid.NewGuid(), Phone = "123", Role = "Admin" });
        Assert.NotEmpty(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims);
    }

    [Fact]
    public async Task RefreshTokenAsync_ValidatesJwtAndRotatesForMatchingUser()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        var user = new ProxyUserDto(Guid.NewGuid(), "Test", "User", "", "test@example.test", "1234567890", null,
            "Admin", DateTime.UtcNow, null);
        proxy.Setup(item => item.RotateRefreshTokenAsync(It.Is<ProxyRefreshRotationRequest>(request =>
            request.ExistingToken == "refresh-token" && request.ExpectedUserId == user.Id && request.ExpectedRole == "Admin"), default))
            .ReturnsAsync((ProxyRefreshRotationRequest request, CancellationToken _) =>
                new ProxyRefreshRotationResult(true, false, false, user,
                    new ProxyRefreshTokenDto(request.Replacement.Id, user.Id, request.Replacement.Token,
                        request.Replacement.UserIdRef, request.Replacement.ExpiresAt, DateTime.MinValue, request.Replacement.CreatedAt)));

        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        var token = CreateToken(user.Id, "Admin");

        var response = await service.RefreshTokenAsync(token, "refresh-token");

        Assert.NotEmpty(response.Token);
        Assert.NotEmpty(response.RefreshToken);
        proxy.VerifyAll();
    }

    [Fact]
    public async Task RefreshTokenAsync_AllowsExpiredSignedAccessTokenWhenRefreshTokenIsValid()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        var user = new ProxyUserDto(Guid.NewGuid(), "Test", "User", "", "test@example.test", "1234567890", null,
            "Admin", DateTime.UtcNow, null);
        proxy.Setup(item => item.RotateRefreshTokenAsync(It.Is<ProxyRefreshRotationRequest>(request =>
            request.ExistingToken == "refresh-token" && request.ExpectedUserId == user.Id && request.ExpectedRole == "Admin"), default))
            .ReturnsAsync((ProxyRefreshRotationRequest request, CancellationToken _) =>
                new ProxyRefreshRotationResult(true, false, false, user,
                    new ProxyRefreshTokenDto(request.Replacement.Id, user.Id, request.Replacement.Token,
                        request.Replacement.UserIdRef, request.Replacement.ExpiresAt, DateTime.MinValue, request.Replacement.CreatedAt)));

        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        var expiredToken = CreateToken(user.Id, "Admin", expires: DateTime.UtcNow.AddMinutes(-2));

        var response = await service.RefreshTokenAsync(expiredToken, "refresh-token");

        Assert.NotEmpty(response.Token);
        Assert.NotEmpty(response.RefreshToken);
        proxy.VerifyAll();
    }

    [Fact]
    public async Task RefreshTokenAsync_RejectsInvalidSignatureBeforeProxyCalls()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        var token = CreateToken(Guid.NewGuid(), "Admin", "not-the-configured-signing-key-123456789");

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RefreshTokenAsync(token, "refresh-token"));
        proxy.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RefreshTokenAsync_RejectsFutureNotBeforeBeforeProxyCalls()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));
        var token = CreateToken(Guid.NewGuid(), "Admin", notBefore: DateTime.UtcNow.AddMinutes(2));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.RefreshTokenAsync(token, "refresh-token"));
        proxy.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RefreshTokenAsync_RejectsInvalidRefreshToken()
    {
        var user = new ProxyUserDto(Guid.NewGuid(), "Test", "User", "", "test@example.test", "1234567890", null,
            "Admin", DateTime.UtcNow, null);
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        proxy.Setup(item => item.RotateRefreshTokenAsync(It.Is<ProxyRefreshRotationRequest>(request =>
            request.ExistingToken == "invalid-refresh" && request.ExpectedUserId == user.Id), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProxyRefreshRotationResult(false, false, false, null, null));
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshTokenAsync(CreateToken(user.Id, "Admin", expires: DateTime.UtcNow.AddMinutes(-2)), "invalid-refresh"));
        proxy.VerifyAll();
    }

    [Fact]
    public async Task RefreshTokenAsync_RejectsRotatedTokenForDifferentUser()
    {
        var user = new ProxyUserDto(Guid.NewGuid(), "Test", "User", "", "test@example.test", "1234567890", null,
            "Admin", DateTime.UtcNow, null);
        var otherUser = user with { Id = Guid.NewGuid() };
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        proxy.Setup(item => item.RotateRefreshTokenAsync(It.IsAny<ProxyRefreshRotationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProxyRefreshRotationResult(true, false, false, otherUser,
                new ProxyRefreshTokenDto(Guid.NewGuid(), otherUser.Id, "rotated", otherUser.Id.ToString(),
                    DateTime.UtcNow.AddDays(1), DateTime.MinValue, DateTime.UtcNow)));
        var service = new Pelican.Users.Services.AuthService.AuthService(proxy.Object, Options.Create(Settings));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RefreshTokenAsync(CreateToken(user.Id, "Admin", expires: DateTime.UtcNow.AddMinutes(-2)), "refresh-token"));
        proxy.VerifyAll();
    }

    private static string CreateToken(Guid userId, string role, string? signingSecret = null, DateTime? expires = null, DateTime? notBefore = null)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Name, "1234567890"),
            new Claim(ClaimTypes.Role, role)
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingSecret ?? Settings.Secret));
        var token = new JwtSecurityToken(Settings.Issuer, Settings.Audience, claims, notBefore: notBefore,
            expires: expires ?? DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}