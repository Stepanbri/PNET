namespace Axiom.Tests;

using System.Collections.Generic;
using System.Linq;
using Axiom.Domain.Enums;
using Axiom.Domain.GameObjects;
using Axiom.GameEngine.Core;
using Axiom.GameEngine.Validation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

public class GameStateMachineTests
{
    private static GameStateMachine CreateMachine(FakeNotifier notifier) =>
        new(new ChoiceValidator(), new NumericDistanceCalculator(),
            new FakeQuestionService(), notifier, NullLogger<GameStateMachine>.Instance);

    private static Player P(string conn) => new() { ConnectionId = conn, Nickname = conn };

    private static TerritoryState T(string region, string owner = "", bool capital = false, int conquerCount = 0) =>
        new() { MapPolygonId = region, OwnerConnectionId = owner, IsCapital = capital, ConquerCount = conquerCount };

    private static List<QuestionDefinition> RozstrelPool(string answer, int count = 5) =>
        Enumerable.Range(0, count).Select(_ => new QuestionDefinition
        {
            Type = QuestionType.Rozstrel,
            Text = "Q",
            CorrectAnswer = answer,
            TimeLimitSeconds = 60
        }).ToList();

    private static QuestionDefinition VyberDef() => new()
    {
        Type = QuestionType.Vyber,
        Text = "Q",
        CorrectAnswer = "A",
        Options = new List<string> { "A", "B" },
        TimeLimitSeconds = 60
    };

    [Fact]
    public void InitializeGame_AssignsNonAdjacentCapitals_OnePerPlayer()
    {
        var session = new GameSession { JoinCode = "ABC123" };
        session.Players.AddRange(new[] { P("c1"), P("c2"), P("c3") });
        session.RozstrelPool.AddRange(RozstrelPool("10"));

        var notifier = new FakeNotifier();
        CreateMachine(notifier).InitializeGame(session);

        var capitals = session.Territories.Where(t => t.IsCapital).ToList();
        Assert.Equal(3, capitals.Count);

        // Každý hráč má právě jedno hlavní město
        foreach (var p in session.Players)
            Assert.Equal(1, session.Territories.Count(t => t.IsCapital && t.OwnerConnectionId == p.ConnectionId));

        // Žádná dvě hlavní města spolu nesousedí
        foreach (var a in capitals)
            foreach (var b in capitals)
                if (a != b)
                    Assert.False(MapGraph.AreNeighbors(a.MapPolygonId, b.MapPolygonId));

        Assert.Equal(GameState.TerritoryDistribution, session.State);
        Assert.Equal("Numeric", notifier.LastQuestionType); // položen rozstřel
    }

    [Fact]
    public void Distribution_WinnerGetsTwoPicks_SecondGetsOne()
    {
        var session = new GameSession { JoinCode = "ABC123" };
        session.Players.AddRange(new[] { P("c1"), P("c2") });
        session.RozstrelPool.AddRange(RozstrelPool("10"));

        var notifier = new FakeNotifier();
        var machine = CreateMachine(notifier);
        machine.InitializeGame(session);

        // c1 odpoví přesně (vzdálenost 0), c2 dál (vzdálenost 5) -> c1 vyhrává
        machine.ProcessAnswer(session, "c1", "10");
        machine.ProcessAnswer(session, "c2", "5");

        Assert.Equal("c1", notifier.LastWinner);
        Assert.Equal("c1", session.ActivePlayerConnectionId);
        Assert.Equal(1, session.PendingTerritoryPicks);
        // Fronta zbývajících výběrů: druhý pick vítěze + jeden pick druhého hráče
        Assert.Equal(2, session.TerritoryPickQueue.Count);
    }

    [Fact]
    public void Attack_OnAdjacentEnemyTerritory_StartsQuestion()
    {
        var session = new GameSession { JoinCode = "ABC123", State = GameState.MainPhase };
        session.Players.AddRange(new[] { P("c1"), P("c2") });
        session.Territories.AddRange(new[] { T("MSK", "c1"), T("OLK", "c2") }); // MSK a OLK sousedí
        session.TurnOrderConnectionIds = new List<string> { "c1", "c2" };
        session.ActivePlayerConnectionId = "c1";
        session.CurrentRound = 1;
        session.VyberPool.Add(VyberDef());

        var notifier = new FakeNotifier();
        CreateMachine(notifier).ProcessAttack(session, "c1", "OLK");

        Assert.Equal("c1", session.AttackerConnectionId);
        Assert.Equal("c2", session.DefenderConnectionId);
        Assert.NotNull(session.CurrentQuestion);
        Assert.Equal("Choice", notifier.LastQuestionType);
    }

    [Fact]
    public void Attack_OnNonAdjacentTerritory_IsRejected()
    {
        var session = new GameSession { JoinCode = "ABC123", State = GameState.MainPhase };
        session.Players.AddRange(new[] { P("c1"), P("c2") });
        session.Territories.AddRange(new[] { T("MSK", "c1"), T("PHA", "c2") }); // nesousedí
        session.TurnOrderConnectionIds = new List<string> { "c1", "c2" };
        session.ActivePlayerConnectionId = "c1";
        session.CurrentRound = 1;
        session.MaxRounds = 5;
        session.VyberPool.Add(VyberDef());

        var notifier = new FakeNotifier();
        CreateMachine(notifier).ProcessAttack(session, "c1", "PHA");

        Assert.Equal(string.Empty, session.AttackerConnectionId);
        Assert.Null(session.CurrentQuestion);
    }

    [Fact]
    public void Attack_OnNonAdjacentCapital_AllowedInLastRound()
    {
        var session = new GameSession { JoinCode = "ABC123", State = GameState.MainPhase };
        session.Players.AddRange(new[] { P("c1"), P("c2") });
        session.Territories.AddRange(new[] { T("MSK", "c1"), T("PHA", "c2", capital: true) }); // nesousedí
        session.TurnOrderConnectionIds = new List<string> { "c1", "c2" };
        session.ActivePlayerConnectionId = "c1";
        session.CurrentRound = 5;
        session.MaxRounds = 5; // poslední kolo
        session.VyberPool.Add(VyberDef());

        var notifier = new FakeNotifier();
        CreateMachine(notifier).ProcessAttack(session, "c1", "PHA");

        Assert.Equal("c1", session.AttackerConnectionId);
        Assert.NotNull(session.CurrentQuestion);
    }

    [Fact]
    public void ConqueringCapital_KillsPlayer_TransfersTerritoriesAndTurns_ThenEndsGame()
    {
        var session = new GameSession { JoinCode = "ABC123", State = GameState.MainPhase };
        session.Players.AddRange(new[] { P("c1"), P("c2") });
        session.Territories.AddRange(new[]
        {
            T("MSK", "c1", capital: true),  // hlavní město c1
            T("OLK", "c2", capital: true),  // hlavní město c2 (cíl útoku)
            T("ZLK", "c2")                  // další území c2
        });
        session.TurnOrderConnectionIds = new List<string> { "c1", "c2" };
        session.CurrentTurnIndex = 0;
        session.ActivePlayerConnectionId = "c1";
        session.CurrentRound = 1;
        session.MaxRounds = 5;

        // Připrav duel ručně (jako by útok již proběhl)
        session.AttackerConnectionId = "c1";
        session.DefenderConnectionId = "c2";
        session.TargetTerritoryId = "OLK";
        session.CurrentQuestion = new ActiveQuestion
        {
            QuestionType = "Choice",
            CorrectAnswer = "A",
            Options = new List<string> { "A", "B" },
            TimeLimitSeconds = 60
        };

        var notifier = new FakeNotifier();
        var machine = CreateMachine(notifier);

        machine.ProcessAnswer(session, "c1", "A"); // útočník správně
        machine.ProcessAnswer(session, "c2", "B"); // obránce špatně

        Assert.Equal("c1", notifier.LastWinner);

        var c2 = session.Players.First(p => p.ConnectionId == "c2");
        Assert.True(c2.IsDead);

        // Veškeré území poraženého přešlo na dobyvatele
        Assert.All(session.Territories, t => Assert.Equal("c1", t.OwnerConnectionId));

        // Dobyvatel převzal i tahy poraženého (v pořadí už není c2)
        Assert.DoesNotContain("c2", session.TurnOrderConnectionIds);

        // Hra skončila (zbývá jeden živý hráč) a body se sečetly dle hodnoty území
        Assert.Equal(GameState.EndGame, session.State);
        Assert.True(notifier.GameEnded);

        var c1 = session.Players.First(p => p.ConnectionId == "c1");
        Assert.Equal(1000 + 1000 + 200, c1.Score); // MSK(kapitál) + OLK(kapitál) + ZLK
        Assert.Equal(0, c2.Score);
    }
}
