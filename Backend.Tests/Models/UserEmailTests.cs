using Backend.Models;

namespace Backend.Tests.Models;

public sealed class UserEmailTests
{
    [Fact]
    public void Email_IsTrimmedAndStoredInCanonicalLowercase()
    {
        var user = new User
        {
            Email = "  Sales.Manager@Example.COM "
        };

        Assert.Equal("sales.manager@example.com", user.Email);
    }
}
