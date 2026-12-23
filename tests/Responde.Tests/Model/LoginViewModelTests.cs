using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Models;

public class LoginViewModelTests
{
    [Fact]
    public void ValidLogin_HasNoErrors()
    {
        var model = new LoginViewModel { Email = "dispatcher@responde.com", Password = "anything" };

        Assert.Empty(ValidationHelper.Validate(model));
    }

    [Fact]
    public void MissingEmail_IsRejected()
    {
        var model = new LoginViewModel { Email = "", Password = "x" };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Email)));
    }

    [Fact]
    public void MalformedEmail_IsRejected()
    {
        var model = new LoginViewModel { Email = "not-an-email", Password = "x" };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Email)));
    }

    [Fact]
    public void MissingPassword_IsRejected()
    {
        var model = new LoginViewModel { Email = "a@b.com", Password = "" };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Password)));
    }

    [Fact]
    public void RememberMe_DefaultsToFalse()
    {
        Assert.False(new LoginViewModel().RememberMe);
    }
}
