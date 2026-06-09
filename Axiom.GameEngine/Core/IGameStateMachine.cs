namespace Axiom.GameEngine.Core;

using System.Collections.Generic;
using Axiom.Domain.GameObjects;

public interface IGameStateMachine
{
    void InitializeGame(GameSession session);
    void ProcessAnswer(GameSession session, string connectionId, string answerText);
    void ProcessTerritorySelection(GameSession session, string connectionId, string mapPolygonId);
    void ProcessAttack(GameSession session, string attackerConnectionId, string targetPolygonId);
    void ProcessStemAnswer(GameSession session, string connectionId, string text, List<string> photoUrls);
    void ProcessVote(GameSession session, string voterConnectionId, string votedForConnectionId);
}
