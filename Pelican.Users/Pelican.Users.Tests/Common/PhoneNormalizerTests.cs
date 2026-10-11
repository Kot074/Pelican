using Pelican.Users.Common;
using Xunit;

namespace Pelican.Users.Tests.Common;

public class PhoneNormalizerTests
{
    [Fact]
    public void Normalize_RemovesPlusAndSeven_ForRussianNumber()
    {
        var result = PhoneNormalizer.Normalize("+7 (999) 123-45-67");
        Assert.Equal("9991234567", result);
    }

    [Fact]
    public void Normalize_RemovesEightAtStart_ForRussianNumber()
    {
        var result = PhoneNormalizer.Normalize("89991234567");
        Assert.Equal("9991234567", result);
    }

    [Fact]
    public void Normalize_RemovesSpecialChars()
    {
        var result = PhoneNormalizer.Normalize("999-123-45-67");
        Assert.Equal("9991234567", result);
    }

    [Fact]
    public void Normalize_ReturnsOriginal_ForAlreadyNormalized()
    {
        var result = PhoneNormalizer.Normalize("9991234567");
        Assert.Equal("9991234567", result);
    }

    [Fact]
    public void Normalize_Throws_ForInvalidLength()
    {
        Assert.Throws<ArgumentException>(() => PhoneNormalizer.Normalize("12345"));
    }
}
