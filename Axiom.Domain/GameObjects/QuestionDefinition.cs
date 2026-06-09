namespace Axiom.Domain.GameObjects;

using System.Collections.Generic;
using Axiom.Domain.Enums;

/// <summary>
/// In-memory šablona otázky načtená z databázového balíčku do běžící hry.
/// Z této definice se při položení otázky vytvoří <see cref="ActiveQuestion"/>.
/// </summary>
public class QuestionDefinition
{
    public QuestionType Type { get; set; }
    public string Text { get; set; } = string.Empty;
    public string CorrectAnswer { get; set; } = string.Empty;
    public List<string> Options { get; set; } = new();
    public int TimeLimitSeconds { get; set; } = 20;
}
