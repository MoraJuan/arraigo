using Arraigo.Domain.Common;

using FluentAssertions;

namespace Arraigo.Domain.Tests;

public class CuitTests
{
    [Theory]
    [InlineData("20123456786")]
    [InlineData("20-12345678-6")]
    [InlineData("30-71234567-1")]
    [InlineData(" 30712345671 ")]
    public void TryParse_accepts_cuits_with_valid_check_digit(string input)
    {
        Cuit.TryParse(input, out var cuit).Should().BeTrue();
        cuit!.Value.Should().MatchRegex("^[0-9]{11}$");
    }

    [Theory]
    [InlineData("20123456787")] // wrong check digit
    [InlineData("30712345670")]
    [InlineData("2012345678")]  // 10 digits
    [InlineData("201234567861")]
    [InlineData("20-1234567A-6")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_rejects_invalid_input(string? input)
    {
        Cuit.TryParse(input, out var cuit).Should().BeFalse();
        cuit.Should().BeNull();
    }

    [Fact]
    public void Check_digit_is_zero_when_modulus_gives_eleven()
    {
        // 2*5 + 3*4 = 22 -> 22 % 11 = 0 -> 11 - 0 = 11 -> 0
        Cuit.ComputeCheckDigit("2300000000").Should().Be(0);
        Cuit.TryParse("23000000000", out _).Should().BeTrue();
    }

    [Fact]
    public void Prefix_whose_check_digit_would_be_ten_has_no_valid_cuit()
    {
        // 20-00000001-?: sum = 10+2 = 12 -> 12 % 11 = 1 -> 11 - 1 = 10 (not a single digit)
        Cuit.ComputeCheckDigit("2000000001").Should().BeNull();
    }

    [Fact]
    public void Create_throws_domain_exception_on_invalid_cuit()
    {
        var act = () => Cuit.Create("20123456787");
        act.Should().Throw<DomainException>().WithMessage("*CUIT*");
    }

    [Fact]
    public void Formatted_uses_dashes()
    {
        Cuit.Create("20123456786").Formatted.Should().Be("20-12345678-6");
    }

    [Fact]
    public void Equal_values_are_equal()
    {
        Cuit.Create("20-12345678-6").Should().Be(Cuit.Create("20123456786"));
    }
}
