namespace Axiom.Client.Services;

using Microsoft.AspNetCore.SignalR.Client;
using Axiom.Domain.GameObjects;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public class GameClientService
{
    private HubConnection? _hubConnection;
    private GameSession? _cachedSession;
    
    public event Action<string>? OnPlayerJoined;
    public event Action<string>? OnPlayerDisconnected;
    public event Action<GameSession>? OnGameStarted;
    public event Action<GameSession>? OnLobbyUpdated;
    
    public event Action<GameSession>? OnMapUpdated;
    public event Action<ActiveQuestion>? OnQuestionStarted;
    public event Action<ActiveQuestion>? OnVotingStarted;
    public event Action<ActiveQuestion, string?>? OnQuestionResolved;
    public event Action<string>? OnTurnChanged;
    public event Action<GameSession>? OnGameEnded;
    public event Action<string>? OnReceiveMessage;
    public event Action? OnKicked;

    public string? ConnectionId => _hubConnection?.ConnectionId;

    public async Task InitializeAsync(string hubUrl)
    {
        if (_hubConnection != null) return;

        _hubConnection = new HubConnectionBuilder()
            .WithUrl(hubUrl)
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<string>("PlayerJoined", nickname => OnPlayerJoined?.Invoke(nickname));
        _hubConnection.On<string>("PlayerDisconnected", connectionId => OnPlayerDisconnected?.Invoke(connectionId));
        _hubConnection.On<GameSession>("GameStarted", session => { _cachedSession = session; OnGameStarted?.Invoke(session); });
        
        _hubConnection.On<GameSession>("MapUpdated", session => { _cachedSession = session; OnMapUpdated?.Invoke(session); });
        _hubConnection.On<GameSession>("LobbyUpdated", session => { _cachedSession = session; OnLobbyUpdated?.Invoke(session); });
        _hubConnection.On<ActiveQuestion>("QuestionStarted", q => OnQuestionStarted?.Invoke(q));
        _hubConnection.On<ActiveQuestion>("VotingStarted", q => OnVotingStarted?.Invoke(q));
        _hubConnection.On<ActiveQuestion, string?>("QuestionResolved", (q, w) => OnQuestionResolved?.Invoke(q, w));
        _hubConnection.On<string>("TurnChanged", connId => OnTurnChanged?.Invoke(connId));
        _hubConnection.On<GameSession>("GameEnded", session => { _cachedSession = session; OnGameEnded?.Invoke(session); });
        _hubConnection.On<string>("ReceiveMessage", msg => OnReceiveMessage?.Invoke(msg));
        _hubConnection.On("Kicked", () => OnKicked?.Invoke());

        await _hubConnection.StartAsync();
    }

    public GameSession? GetCachedSession() => _cachedSession;

    public async Task<string> CreateLobbyAsync(string nickname, string color)
    {
        if (_hubConnection == null) throw new InvalidOperationException("Not initialized");
        return await _hubConnection.InvokeAsync<string>("CreateLobby", nickname, color);
    }

    public async Task<bool> JoinLobbyAsync(string joinCode, string nickname, string color)
    {
        if (_hubConnection == null) throw new InvalidOperationException("Not initialized");
        return await _hubConnection.InvokeAsync<bool>("JoinLobby", joinCode, nickname, color);
    }

    public async Task StartGameAsync(string joinCode)
    {
        if (_hubConnection == null) throw new InvalidOperationException("Not initialized");
        await _hubConnection.InvokeAsync("StartGame", joinCode);
    }

    public async Task AddQuestionPackAsync(string joinCode, int packId)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("AddQuestionPack", joinCode, packId);
    }

    public async Task RemoveQuestionPackAsync(string joinCode, int packId)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("RemoveQuestionPack", joinCode, packId);
    }

    public async Task KickPlayerAsync(string targetConnectionId)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("KickPlayer", targetConnectionId);
    }

    public async Task VoteAsync(string votedForConnectionId)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("Vote", votedForConnectionId);
    }

    public async Task SubmitStemAnswerAsync(string text, List<string> photoUrls)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("SubmitStemAnswer", text, photoUrls);
    }

    public async Task SubmitAnswerAsync(string answerText)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("SubmitAnswer", answerText);
    }

    public async Task SelectTerritoryAsync(string polygonId)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("SelectTerritory", polygonId);
    }

    public async Task AttackTerritoryAsync(string polygonId)
    {
        if (_hubConnection == null) return;
        await _hubConnection.InvokeAsync("AttackTerritory", polygonId);
    }
}
