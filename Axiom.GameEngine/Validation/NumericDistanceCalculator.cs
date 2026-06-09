namespace Axiom.GameEngine.Validation;

using System;
using System.Globalization;

public class NumericDistanceCalculator : INumericDistanceCalculator
{
    public double? CalculateDistance(string givenAnswer, string expectedAnswer)
    {
        if (string.IsNullOrWhiteSpace(givenAnswer)) return null;
        
        if (!double.TryParse(givenAnswer.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var given))
            return null;
            
        if (!double.TryParse(expectedAnswer.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var expected))
            return null;
            
        return Math.Abs(given - expected);
    }
}
