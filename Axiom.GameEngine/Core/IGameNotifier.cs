namespace Axiom.GameEngine.Core;

using Axiom.Domain.GameObjects;

public interface IGameNotifier
{
    void BroadcastMapUpdated(string joinCode, GameSession session);
    void BroadcastQuestionStarted(string joinCode, ActiveQuestion question);
    void BroadcastVotingStarted(string joinCode, ActiveQuestion question);
    void BroadcastQuestionResolved(string joinCode, ActiveQuestion question, string? winnerConnectionId);
    void BroadcastTurnChanged(string joinCode, string activeConnectionId);
    void BroadcastGameEnded(string joinCode, GameSession session);
    void BroadcastMessage(string joinCode, string message);
    void BroadcastMessageToPlayer(string connectionId, string message);
}
