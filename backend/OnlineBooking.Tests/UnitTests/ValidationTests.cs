using System.ComponentModel.DataAnnotations;
using OnlineBooking.Api.Contracts;
using OnlineBooking.Api.Validation;
using Xunit;

namespace OnlineBooking.Tests.UnitTests;

/// <summary>
/// Unit tests for the shared input validation rules (KAN-23).
/// </summary>
public class ValidationTests
{
    private static IList<ValidationResult> Validate(object instance)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(instance, new ValidationContext(instance), results, true);
        return results;
    }

    private static IList<ValidationResult> ValidateRegister(
        string name = "Illia Kostiuk",
        string email = "illia@example.com",
        string password = "Password123!")
    {
        var request = new RegisterRequest { Name = name, Email = email, Password = password };
        return Validate(request);
    }

    [Fact]
    public void RegisterRequest_Valid_Data_Has_No_Errors()
    {
        var errors = ValidateRegister();
        Assert.Empty(errors);
    }

    [Fact]
    public void RegisterRequest_Missing_Required_Fields_Is_Invalid()
    {
        var errors = ValidateRegister(name: "", email: "", password: "");

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Name)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Email)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Password)));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-at.example.com")]
    [InlineData("missing-domain@")]
    public void RegisterRequest_Invalid_Email_Format_Is_Rejected(string email)
    {
        var errors = ValidateRegister(email: email);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Email)));
    }

    [Theory]
    [InlineData("Short1!")]           // shorter than 8 characters
    [InlineData("nodigits_here")]     // no digit
    [InlineData("12345678")]          // no letter
    public void RegisterRequest_Weak_Passwords_Are_Rejected(string password)
    {
        var errors = ValidateRegister(password: password);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Password)));
    }

    [Theory]
    [InlineData("Password123!")]
    [InlineData("bookHouse2026")]
    public void RegisterRequest_Strong_Passwords_Are_Accepted(string password)
    {
        var errors = ValidateRegister(password: password);
        Assert.DoesNotContain(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Password)));
    }

    [Theory]
    [InlineData("a")]                 // too short as a name
    [InlineData("A very long name that goes beyond the allowed one hundred characters limit which is quite a lot of text")]
    public void RegisterRequest_Name_Length_Is_Validated(string name)
    {
        var errors = ValidateRegister(name: name);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RegisterRequest.Name)));
    }

    [Fact]
    public void LoginRequest_Valid_Data_Has_No_Errors()
    {
        var request = new LoginRequest { Email = "illia@example.com", Password = "Password123!" };
        Assert.Empty(Validate(request));
    }

    [Fact]
    public void LoginRequest_Missing_Fields_Are_Invalid()
    {
        var request = new LoginRequest { Email = "", Password = "" };
        var errors = Validate(request);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(LoginRequest.Email)));
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(LoginRequest.Password)));
    }

    [Fact]
    public void LoginRequest_Invalid_Email_Is_Rejected()
    {
        var request = new LoginRequest { Email = "not-an-email", Password = "Password123!" };
        var errors = Validate(request);
        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(LoginRequest.Email)));
    }

    [Fact]
    public void PasswordStrength_Null_Value_Is_Valid_So_RequiredAttribute_Reports_It()
    {
        var attribute = new PasswordStrengthAttribute();
        Assert.True(attribute.IsValid(null));
    }
}
