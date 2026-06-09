namespace Axiom.Domain.Entities;

using System.Collections.Generic;

public class User : EntityBase
{
    public string Username { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty; // simple auth as requested
    
    // Navigation property
    public ICollection<QuestionPack> QuestionPacks { get; set; } = new List<QuestionPack>();
}
