namespace Axiom.Domain.GameObjects;

using System.Collections.Generic;

public class ActiveQuestion
{
    public string QuestionText { get; set; } = string.Empty;
    public string CorrectAnswer { get; set; } = string.Empty;
    public string QuestionType { get; set; } = string.Empty; // "Choice", "Numeric" nebo "Stem"
    public List<string> Options { get; set; } = new(); // For "Choice"
    public int TimeLimitSeconds { get; set; } = 15;

    // Who is answering? ConnectionId -> Answer string
    public Dictionary<string, string> SubmittedAnswers { get; set; } = new();
    public Dictionary<string, long> SubmissionTimes { get; set; } = new(); // Used for tie-breakers

    public bool IsResolved { get; set; }

    // ---- STEM duel ----
    // Nahrané fotky duelistů: ConnectionId -> seznam URL (max 2).
    public Dictionary<string, List<string>> SubmittedPhotos { get; set; } = new();
    // Probíhá fáze hlasování poroty?
    public bool VotingOpen { get; set; }
    // Hlasy poroty: voterConnectionId -> votedForConnectionId (nebo "NONE").
    public Dictionary<string, string> Votes { get; set; } = new();

    public const string VoteNone = "NONE";
}
