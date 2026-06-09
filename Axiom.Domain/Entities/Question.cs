namespace Axiom.Domain.Entities;

using Axiom.Domain.Enums;

public class Question : EntityBase
{
    public QuestionType Type { get; set; }
    public string Text { get; set; } = string.Empty;
    
    // Format depends on type: 
    // Rozstrel: the expected number as string
    // Vyber: the correct answer string (must match one of the choices)
    // STEM: no expected answer
    public string ExpectedAnswer { get; set; } = string.Empty;
    
    // JSON array of strings for multiple choice.
    public string ChoicesJson { get; set; } = "[]";
    
    public int TimeLimitSeconds { get; set; } = 20; // Default between 4-60 seconds
    
    // Foreign key and navigation
    public int QuestionPackId { get; set; }
    public QuestionPack QuestionPack { get; set; } = null!;
}
