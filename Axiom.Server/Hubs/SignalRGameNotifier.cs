namespace Axiom.Server.Hubs;

using Microsoft.AspNetCore.SignalR;
using Axiom.GameEngine.Core;
using Axiom.Domain.GameObjects;

public class SignalRGameNotifier : IGameNotifier
{
    private readonly IHubContext<GameHub> _hubContext;

    public SignalRGameNotifier(IHubContext<GameHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public void BroadcastMapUpdated(string joinCode, GameSession session)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("MapUpdated", session);
    }

    public void BroadcastQuestionStarted(string joinCode, ActiveQuestion question)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("QuestionStarted", question);
    }

    public void BroadcastVotingStarted(string joinCode, ActiveQuestion question)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("VotingStarted", question);
    }

    public void BroadcastQuestionResolved(string joinCode, ActiveQuestion question, string? winnerConnectionId)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("QuestionResolved", question, winnerConnectionId);
    }

    public void BroadcastTurnChanged(string joinCode, string activeConnectionId)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("TurnChanged", activeConnectionId);
    }

    public void BroadcastGameEnded(string joinCode, GameSession session)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("GameEnded", session);
    }

    public void BroadcastMessage(string joinCode, string message)
    {
        _hubContext.Clients.Group(joinCode).SendAsync("ReceiveMessage", message);
    }

    public void BroadcastMessageToPlayer(string connectionId, string message)
    {
        _hubContext.Clients.Client(connectionId).SendAsync("ReceiveMessage", message);
    }
}
