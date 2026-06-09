namespace Axiom.Tests;

using System.Collections.Generic;
using Axiom.Domain.GameObjects;
using Axiom.GameEngine.Core;

/// <summary>Zaznamenává notifikace z enginu pro ověření v testech.</summary>
public class FakeNotifier : IGameNotifier
{
    public List<string> Messages { get; } = new();
    public string? LastWinner { get; private set; }
    public bool LastWinnerWasSet { get; private set; }
    public bool GameEnded { get; private set; }
    public string? LastQuestionType { get; private set; }
    public bool VotingStarted { get; private set; }

    public void BroadcastMapUpdated(string joinCode, GameSession session) { }
    public void BroadcastQuestionStarted(string joinCode, ActiveQuestion question) => LastQuestionType = question.QuestionType;
    public void BroadcastVotingStarted(string joinCode, ActiveQuestion question) => VotingStarted = true;
    public void BroadcastQuestionResolved(string joinCode, ActiveQuestion question, string? winnerConnectionId)
    {
        LastWinner = winnerConnectionId;
        LastWinnerWasSet = true;
    }
    public void BroadcastTurnChanged(string joinCode, string activeConnectionId) { }
    public void BroadcastGameEnded(string joinCode, GameSession session) => GameEnded = true;
    public void BroadcastMessage(string joinCode, string message) => Messages.Add(message);
    public void BroadcastMessageToPlayer(string connectionId, string message) => Messages.Add(message);
}

/// <summary>Jednoduchý fallback zdroj otázek pro testy (když je zásobník prázdný).</summary>
public class FakeQuestionService : IQuestionService
{
    public ActiveQuestion GetRandomRozstrelQuestion() => new()
    {
        QuestionType = "Numeric",
        QuestionText = "fallback rozstrel",
        CorrectAnswer = "0",
        TimeLimitSeconds = 10
    };

    public ActiveQuestion GetRandomChoiceQuestion() => new()
    {
        QuestionType = "Choice",
        QuestionText = "fallback choice",
        CorrectAnswer = "A",
        Options = new List<string> { "A", "B" },
        TimeLimitSeconds = 10
    };
}
