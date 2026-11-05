using Microsoft.Extensions.Configuration;
using Pelican.Users.Common;
using Pelican.Users.Data;
using Pelican.Users.Services.ProxyDataService;
using Moq;
using Xunit;

namespace Pelican.Users.Tests.Data;

public sealed class InitialAdminSettingsTests
{
    [Fact]
    public async Task Bootstrap_CreatesAdminWhenProxyReportsNoAdmin()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        proxy.Setup(item => item.HasAdminAsync(default)).ReturnsAsync(false);
        proxy.Setup(item => item.BootstrapAdminAsync(It.Is<ProxyCreateUserRequest>(admin =>
            admin.Email == "first.admin@example.test" && admin.Phone == "2025550198" &&
            admin.PasswordHash == PasswordHasher.Hash("operator-supplied-test-password") && admin.Role == "Admin"), default))
            .ReturnsAsync(true);
        await new DatabaseInitializer(proxy.Object, BuildConfiguration()).InitializeAsync();
    }

    [Fact]
    public async Task Bootstrap_DoesNotRequireSettingsWhenProxyAlreadyHasAdmin()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        proxy.Setup(item => item.HasAdminAsync(default)).ReturnsAsync(true);
        await new DatabaseInitializer(proxy.Object, new ConfigurationBuilder().Build()).InitializeAsync();
    }

    [Fact]
    public async Task Bootstrap_FailsStartupWhenProxyReportsFailure()
    {
        var proxy = new Mock<IProxyDataService>(MockBehavior.Strict);
        proxy.Setup(item => item.HasAdminAsync(default)).ThrowsAsync(new HttpRequestException("unavailable"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new DatabaseInitializer(proxy.Object, BuildConfiguration()).InitializeAsync());
    }

    [Fact]
    public void LoadRequired_ReadsOperatorProvidedSettings()
    {
        var configuration = BuildConfiguration();

        var settings = Pelican.Users.Data.InitialAdminSettings.LoadRequired(configuration);

        Assert.Equal("First", settings.Name);
        Assert.Equal("Administrator", settings.LastName);
        Assert.Equal("first.admin@example.test", settings.Email);
        Assert.Equal("202-555-0198", settings.Phone);
        Assert.Equal("operator-supplied-test-password", settings.Password);
    }

    [Fact]
    public void LoadRequired_RejectsMissingPasswordInsteadOfUsingDefault()
    {
        var configuration = BuildConfiguration(includePassword: false);

        var exception = Assert.Throws<InvalidOperationException>(
            () => Pelican.Users.Data.InitialAdminSettings.LoadRequired(configuration));

        Assert.Contains("InitialAdmin__Password", exception.Message);
    }

    [Theory]
    [InlineData("not-an-email", "202-555-0198", "InitialAdmin__Email")]
    [InlineData("first.admin@example.test", "555", "InitialAdmin__Phone")]
    public void LoadRequired_RejectsInvalidContactSettings(string email, string phone, string expectedSetting)
    {
        var configuration = BuildConfiguration(email: email, phone: phone);

        var exception = Assert.Throws<InvalidOperationException>(
            () => Pelican.Users.Data.InitialAdminSettings.LoadRequired(configuration));

        Assert.Contains(expectedSetting, exception.Message);
    }

    private static IConfiguration BuildConfiguration(
        bool includePassword = true,
        string email = "first.admin@example.test",
        string phone = "202-555-0198")
    {
        var settings = new Dictionary<string, string?>
        {
            ["InitialAdmin:Name"] = "First",
            ["InitialAdmin:LastName"] = "Administrator",
            ["InitialAdmin:Email"] = email,
            ["InitialAdmin:Phone"] = phone
        };
        if (includePassword) settings["InitialAdmin:Password"] = "operator-supplied-test-password";

        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

}