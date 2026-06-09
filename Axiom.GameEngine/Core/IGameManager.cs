namespace Axiom.GameEngine.Core;

using System.Collections.Generic;
using Axiom.Domain.GameObjects;

public interface IGameManager
{
    // Lobby management
    string CreateLobby(string hostConnectionId, string nickname, string color);
    bool JoinLobby(string joinCode, string connectionId, string nickname, string color);
    void LeaveLobby(string connectionId);
    bool KickPlayer(string hostConnectionId, string targetConnectionId);
    bool AddQuestionPackToLobby(string joinCode, string hostConnectionId, LobbyPack pack, IEnumerable<QuestionDefinition> questions);
    bool RemoveQuestionPackFromLobby(string joinCode, string hostConnectionId, int questionPackId);

    // Core game flow. Vrací null při úspěchu, jinak chybovou hlášku.
    string? StartGame(string joinCode, string hostConnectionId);
    
    // Read operations
    GameSession? GetSession(string joinCode);
    GameSession? GetSessionByConnectionId(string connectionId);
    
    // Real-time state
    void HandleDisconnect(string connectionId);
    bool HandleReconnect(string joinCode, string oldConnectionId, string newConnectionId);
}
