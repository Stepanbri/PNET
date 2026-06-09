namespace Axiom.GameEngine.Validation;

using System;

public class ChoiceValidator : IChoiceValidator
{
    public bool IsCorrect(string givenAnswer, string expectedAnswer)
    {
        if (string.IsNullOrWhiteSpace(givenAnswer) || string.IsNullOrWhiteSpace(expectedAnswer))
            return false;
            
        return string.Equals(givenAnswer.Trim(), expectedAnswer.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
