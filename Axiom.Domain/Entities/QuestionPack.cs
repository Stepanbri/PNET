namespace Axiom.Domain.Entities;

using System;
using System.Collections.Generic;

public class QuestionPack : EntityBase
{
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    
    // Foreign key and navigation to creator
    public int CreatorId { get; set; }
    public User Creator { get; set; } = null!;
    
    // Navigation to questions
    public ICollection<Question> Questions { get; set; } = new List<Question>();
}
