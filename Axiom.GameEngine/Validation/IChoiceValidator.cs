namespace Axiom.GameEngine.Validation;

public interface IChoiceValidator
{
    bool IsCorrect(string givenAnswer, string expectedAnswer);
}
