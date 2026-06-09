namespace Axiom.Server.Hubs;

using Microsoft.AspNetCore.SignalR;
using Axiom.GameEngine.Core;
using Axiom.Domain.Enums;
using Axiom.Domain.GameObjects;
using Axiom.Domain.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

public class GameHub : Hub
{
    private readonly IGameManager _gameManager;
    private readonly IGameStateMachine _stateMachine;
    private readonly IUnitOfWork _uow;

    public GameHub(IGameManager gameManager, IGameStateMachine stateMachine, IUnitOfWork uow)
    {
        _gameManager = gameManager;
        _stateMachine = stateMachine;
        _uow = uow;
    }

    public async Task<string> CreateLobby(string nickname, string color)
    {
        var joinCode = _gameManager.CreateLobby(Context.ConnectionId, nickname, color);
        await Groups.AddToGroupAsync(Context.ConnectionId, joinCode);
        var session = _gameManager.GetSession(joinCode);
        await Clients.Group(joinCode).SendAsync("LobbyUpdated", session);
        return joinCode;
    }

    public async Task<bool> JoinLobby(string joinCode, string nickname, string color)
    {
        var success = _gameManager.JoinLobby(joinCode, Context.ConnectionId, nickname, color);
        if (success)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, joinCode);
            var session = _gameManager.GetSession(joinCode);
            await Clients.Group(joinCode).SendAsync("LobbyUpdated", session);
            await Clients.Group(joinCode).SendAsync("PlayerJoined", nickname);
        }
        return success;
    }

    public async Task AddQuestionPack(string joinCode, int packId)
    {
        var pack = await _uow.QuestionPacks.GetByIdAsync(packId);
        if (pack == null) return;

        var questions = (await _uow.Questions.GetAllAsync())
            .Where(q => q.QuestionPackId == packId)
            .ToList();

        var summary = new LobbyPack
        {
            Id = pack.Id,
            Name = pack.Name,
            Category = pack.Category,
            RozstrelCount = questions.Count(q => q.Type == QuestionType.Rozstrel),
            VyberCount = questions.Count(q => q.Type == QuestionType.Vyber),
            StemCount = questions.Count(q => q.Type == QuestionType.STEM),
            TotalCount = questions.Count
        };

        var definitions = questions.Select(q => new QuestionDefinition
        {
            Type = q.Type,
            Text = q.Text,
            CorrectAnswer = q.ExpectedAnswer,
            Options = DeserializeChoices(q.ChoicesJson),
            TimeLimitSeconds = q.TimeLimitSeconds
        });

        if (_gameManager.AddQuestionPackToLobby(joinCode, Context.ConnectionId, summary, definitions))
        {
            await Clients.Group(joinCode).SendAsync("LobbyUpdated", _gameManager.GetSession(joinCode));
        }
    }

    public async Task RemoveQuestionPack(string joinCode, int packId)
    {
        if (_gameManager.RemoveQuestionPackFromLobby(joinCode, Context.ConnectionId, packId))
        {
            await Clients.Group(joinCode).SendAsync("LobbyUpdated", _gameManager.GetSession(joinCode));
        }
    }

    public async Task KickPlayer(string targetConnectionId)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null && _gameManager.KickPlayer(Context.ConnectionId, targetConnectionId))
        {
            await Clients.Client(targetConnectionId).SendAsync("Kicked");
            await Groups.RemoveFromGroupAsync(targetConnectionId, session.JoinCode);
            await Clients.Group(session.JoinCode).SendAsync("LobbyUpdated", _gameManager.GetSession(session.JoinCode));
        }
    }

    public async Task StartGame(string joinCode)
    {
        var error = _gameManager.StartGame(joinCode, Context.ConnectionId);
        if (error == null)
        {
            var session = _gameManager.GetSession(joinCode);
            if (session != null)
            {
                await Clients.Group(joinCode).SendAsync("GameStarted", session);
                _stateMachine.InitializeGame(session);
            }
        }
        else
        {
            await Clients.Caller.SendAsync("ReceiveMessage", error);
        }
    }

    public async Task SubmitAnswer(string answerText)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null)
        {
            _stateMachine.ProcessAnswer(session, Context.ConnectionId, answerText);
        }
        await Task.CompletedTask;
    }

    public async Task SelectTerritory(string polygonId)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null)
        {
            _stateMachine.ProcessTerritorySelection(session, Context.ConnectionId, polygonId);
        }
        await Task.CompletedTask;
    }

    public async Task AttackTerritory(string polygonId)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null)
        {
            _stateMachine.ProcessAttack(session, Context.ConnectionId, polygonId);
        }
        await Task.CompletedTask;
    }

    public async Task SubmitStemAnswer(string text, List<string> photoUrls)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null)
        {
            _stateMachine.ProcessStemAnswer(session, Context.ConnectionId, text, photoUrls ?? new List<string>());
        }
        await Task.CompletedTask;
    }

    public async Task Vote(string votedForConnectionId)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null)
        {
            _stateMachine.ProcessVote(session, Context.ConnectionId, votedForConnectionId);
        }
        await Task.CompletedTask;
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var session = _gameManager.GetSessionByConnectionId(Context.ConnectionId);
        if (session != null)
        {
            _gameManager.HandleDisconnect(Context.ConnectionId);
            await Clients.Group(session.JoinCode).SendAsync("PlayerDisconnected", Context.ConnectionId);
            await Clients.Group(session.JoinCode).SendAsync("LobbyUpdated", _gameManager.GetSession(session.JoinCode));
        }
        await base.OnDisconnectedAsync(exception);
    }

    private static List<string> DeserializeChoices(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
