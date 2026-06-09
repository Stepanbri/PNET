namespace Axiom.Tests;

using Axiom.GameEngine.Validation;
using Xunit;

public class NumericDistanceCalculatorTests
{
    private readonly NumericDistanceCalculator _calc = new();

    [Theory]
    [InlineData("3", "3", 0)]
    [InlineData("2", "3", 1)]
    [InlineData("5", "3", 2)]
    [InlineData("3.5", "3", 0.5)]
    public void CalculateDistance_ReturnsAbsoluteDifference(string given, string expected, double dist)
    {
        var result = _calc.CalculateDistance(given, expected);
        Assert.NotNull(result);
        Assert.Equal(dist, result!.Value, 3);
    }

    [Fact]
    public void CalculateDistance_AcceptsCommaAsDecimalSeparator()
    {
        // Český formát s desetinnou čárkou musí být ekvivalentní tečce
        var result = _calc.CalculateDistance("3,5", "3.5");
        Assert.NotNull(result);
        Assert.Equal(0, result!.Value, 3);
    }

    [Theory]
    [InlineData("abc", "3")]
    [InlineData("", "3")]
    [InlineData("   ", "3")]
    public void CalculateDistance_ReturnsNull_ForInvalidInput(string given, string expected)
    {
        Assert.Null(_calc.CalculateDistance(given, expected));
    }
}

public class ChoiceValidatorTests
{
    private readonly ChoiceValidator _validator = new();

    [Theory]
    [InlineData("Praha", "Praha")]
    [InlineData("praha", "Praha")]     // case-insensitive
    [InlineData("  Praha  ", "Praha")] // trim
    public void IsCorrect_ReturnsTrue_ForMatchingAnswer(string given, string expected)
    {
        Assert.True(_validator.IsCorrect(given, expected));
    }

    [Theory]
    [InlineData("Brno", "Praha")]
    [InlineData("", "Praha")]
    public void IsCorrect_ReturnsFalse_ForNonMatchingAnswer(string given, string expected)
    {
        Assert.False(_validator.IsCorrect(given, expected));
    }
}
