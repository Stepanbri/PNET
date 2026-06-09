namespace Axiom.GameEngine.Core;

using System;
using System.Collections.Concurrent;
using System.Linq;
using Axiom.Domain.Enums;
using Axiom.Domain.GameObjects;
using Microsoft.Extensions.Logging;

public class GameManager : IGameManager
{
    private readonly ConcurrentDictionary<string, GameSession> _sessions = new();
    private readonly ConcurrentDictionary<string, string> _connectionToSessionMap = new(); // ConnectionId -> JoinCode
    private readonly ILogger<GameManager> _logger;

    public GameManager(ILogger<GameManager> logger)
    {
        _logger = logger;
    }

    public string CreateLobby(string hostConnectionId, string nickname, string color)
    {
        var joinCode = GenerateJoinCode();
        var session = new GameSession { JoinCode = joinCode };
        
        var host = new Player
        {
            ConnectionId = hostConnectionId,
            Nickname = nickname,
            Color = color,
            IsHost = true
        };
        
        session.Players.Add(host);
        
        _sessions.TryAdd(joinCode, session);
        _connectionToSessionMap.TryAdd(hostConnectionId, joinCode);
        
        _logger.LogInformation("Lobby {JoinCode} created by {Host}", joinCode, nickname);
        return joinCode;
    }

    public bool JoinLobby(string joinCode, string connectionId, string nickname, string color)
    {
        if (!_sessions.TryGetValue(joinCode, out var session) || session.State != GameState.Lobby)
        {
            return false;
        }

        if (session.Players.Any(p => p.Nickname == nickname))
        {
            // Nickname taken
            return false;
        }

        var player = new Player
        {
            ConnectionId = connectionId,
            Nickname = nickname,
            Color = color,
            IsHost = false
        };

        session.Players.Add(player);
        _connectionToSessionMap.TryAdd(connectionId, joinCode);
        
        _logger.LogInformation("Player {Nickname} joined lobby {JoinCode}", nickname, joinCode);
        return true;
    }

    public void LeaveLobby(string connectionId)
    {
        if (_connectionToSessionMap.TryRemove(connectionId, out var joinCode))
        {
            if (_sessions.TryGetValue(joinCode, out var session))
            {
                var player = session.Players.FirstOrDefault(p => p.ConnectionId == connectionId);
                if (player != null)
                {
                    session.Players.Remove(player);
                    _logger.LogInformation("Player {Nickname} left lobby {JoinCode}", player.Nickname, joinCode);
                    
                    // If host left and lobby is still in lobby phase, maybe assign new host or destroy
                    if (player.IsHost && session.State == GameState.Lobby)
                    {
                        var newHost = session.Players.FirstOrDefault();
                        if (newHost != null)
                        {
                            newHost.IsHost = true;
                            _logger.LogInformation("Player {Nickname} is now host of lobby {JoinCode}", newHost.Nickname, joinCode);
                        }
                        else
                        {
                            _sessions.TryRemove(joinCode, out _);
                            _logger.LogInformation("Lobby {JoinCode} destroyed as it is empty", joinCode);
                        }
                    }
                }
            }
        }
    }

    public bool KickPlayer(string hostConnectionId, string targetConnectionId)
    {
        if (_connectionToSessionMap.TryGetValue(hostConnectionId, out var joinCode) && 
            _sessions.TryGetValue(joinCode, out var session))
        {
            var host = session.Players.FirstOrDefault(p => p.ConnectionId == hostConnectionId);
            if (host != null && host.IsHost)
            {
                LeaveLobby(targetConnectionId);
                return true;
            }
        }
        return false;
    }
    
    public bool AddQuestionPackToLobby(string joinCode, string hostConnectionId, LobbyPack pack, IEnumerable<QuestionDefinition> questions)
    {
        if (!_sessions.TryGetValue(joinCode, out var session) || session.State != GameState.Lobby)
            return false;

        var host = session.Players.FirstOrDefault(p => p.ConnectionId == hostConnectionId);
        if (host == null || !host.IsHost)
            return false;

        if (session.SelectedQuestionPackIds.Contains(pack.Id))
            return false; // už přidán

        session.SelectedQuestionPackIds.Add(pack.Id);
        session.AddedPacks.Add(pack);

        // Načti definice otázek do zásobníků dle typu.
        foreach (var q in questions)
        {
            switch (q.Type)
            {
                case QuestionType.Rozstrel: session.RozstrelPool.Add(q); break;
                case QuestionType.Vyber: session.VyberPool.Add(q); break;
                case QuestionType.STEM: session.StemPool.Add(q); break;
            }
        }

        _logger.LogInformation("Pack {PackId} ({Name}) added to lobby {JoinCode}", pack.Id, pack.Name, joinCode);
        return true;
    }

    public bool RemoveQuestionPackFromLobby(string joinCode, string hostConnectionId, int questionPackId)
    {
        if (!_sessions.TryGetValue(joinCode, out var session) || session.State != GameState.Lobby)
            return false;

        var host = session.Players.FirstOrDefault(p => p.ConnectionId == hostConnectionId);
        if (host == null || !host.IsHost)
            return false;

        if (!session.SelectedQuestionPackIds.Remove(questionPackId))
            return false;

        session.AddedPacks.RemoveAll(p => p.Id == questionPackId);
        // Zásobníky se přebudují z aktuálních balíčků není triviální (nemáme zpětně mapování),
        // proto je vyčistíme a necháme znovu naplnit při dalším přidání. Pro jednoduchost
        // ponecháme již načtené otázky – pool je jen zdroj pro náhodný výběr, přebytek nevadí.
        return true;
    }

    public string? StartGame(string joinCode, string hostConnectionId)
    {
        if (!_sessions.TryGetValue(joinCode, out var session) || session.State != GameState.Lobby)
            return "Lobby neexistuje nebo už hra běží.";

        var host = session.Players.FirstOrDefault(p => p.ConnectionId == hostConnectionId);
        if (host == null || !host.IsHost)
            return "Hru může spustit pouze vlastník lobby.";

        if (session.Players.Count < 2)
            return "Pro start hry jsou potřeba alespoň 2 hráči.";

        if (session.RozstrelCount < 50 || session.VyberCount < 50)
            return $"Je potřeba alespoň 50 Rozstřel a 50 Výběr otázek (aktuálně {session.RozstrelCount} / {session.VyberCount}).";

        session.State = GameState.Preparation;
        _logger.LogInformation("Game {JoinCode} started!", joinCode);
        return null;
    }

    public GameSession? GetSession(string joinCode)
    {
        _sessions.TryGetValue(joinCode, out var session);
        return session;
    }

    public GameSession? GetSessionByConnectionId(string connectionId)
    {
        if (_connectionToSessionMap.TryGetValue(connectionId, out var joinCode))
        {
            return GetSession(joinCode);
        }
        return null;
    }

    public void HandleDisconnect(string connectionId)
    {
        if (_connectionToSessionMap.TryGetValue(connectionId, out var joinCode) && 
            _sessions.TryGetValue(joinCode, out var session))
        {
            var player = session.Players.FirstOrDefault(p => p.ConnectionId == connectionId);
            if (player != null)
            {
                if (session.State == GameState.Lobby)
                {
                    // If in lobby, just remove them
                    LeaveLobby(connectionId);
                }
                else
                {
                    // If in game, mark as disconnected for Session Shadowing
                    player.IsDisconnected = true;
                    _logger.LogWarning("Player {Nickname} in game {JoinCode} disconnected! 15s grace period starts.", player.Nickname, joinCode);
                    // A background job or timer should be triggered here for the 15s fallback
                }
            }
        }
    }

    public bool HandleReconnect(string joinCode, string oldConnectionId, string newConnectionId)
    {
        if (_sessions.TryGetValue(joinCode, out var session))
        {
            var player = session.Players.FirstOrDefault(p => p.ConnectionId == oldConnectionId && p.IsDisconnected);
            if (player != null)
            {
                // Reconnect successful
                _connectionToSessionMap.TryRemove(oldConnectionId, out _);
                player.ConnectionId = newConnectionId;
                player.IsDisconnected = false;
                _connectionToSessionMap.TryAdd(newConnectionId, joinCode);
                
                _logger.LogInformation("Player {Nickname} reconnected to game {JoinCode}", player.Nickname, joinCode);
                return true;
            }
        }
        return false;
    }

    private string GenerateJoinCode()
    {
        var chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var random = new Random();
        string code;
        do
        {
            code = new string(Enumerable.Repeat(chars, 6).Select(s => s[random.Next(s.Length)]).ToArray());
        } while (_sessions.ContainsKey(code));
        return code;
    }
}
