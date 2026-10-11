using Pelican.Users.Common;
using Xunit;

namespace Pelican.Users.Tests.Common;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_ReturnsConsistentHash_ForSameInput()
    {
        var hash1 = PasswordHasher.Hash("123456");
        var hash2 = PasswordHasher.Hash("123456");
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void Hash_ReturnsDifferentHash_ForDifferentInput()
    {
        var hash1 = PasswordHasher.Hash("123456");
        var hash2 = PasswordHasher.Hash("abcdef");
        Assert.NotEqual(hash1, hash2);
    }

    [Fact]
    public void Hash_IsBase64Encoded()
    {
        var hash = PasswordHasher.Hash("test");
        Assert.NotNull(Convert.FromBase64String(hash));
    }
}
