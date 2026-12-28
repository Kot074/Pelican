using Pelican.Users.Common;
using Xunit;

namespace Pelican.Users.Tests.Common;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_ReturnsConsistentHash_ForSameInput()
    {
        var hash1 = PasswordHasher.Hash("synthetic-hasher-input");
        var hash2 = PasswordHasher.Hash("synthetic-hasher-input");
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void Hash_ReturnsDifferentHash_ForDifferentInput()
    {
        var hash1 = PasswordHasher.Hash("synthetic-hasher-input");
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
