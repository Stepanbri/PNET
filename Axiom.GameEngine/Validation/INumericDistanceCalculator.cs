namespace Axiom.GameEngine.Validation;

public interface INumericDistanceCalculator
{
    double? CalculateDistance(string givenAnswer, string expectedAnswer);
}
