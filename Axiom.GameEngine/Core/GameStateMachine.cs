namespace Axiom.GameEngine.Core;

using Axiom.Domain.Enums;
using Axiom.Domain.GameObjects;
using Axiom.GameEngine.Validation;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Threading;
using System.Collections.Concurrent;
using System.Collections.Generic;

public class GameStateMachine : IGameStateMachine
{
    private readonly IChoiceValidator _choiceValidator;
    private readonly INumericDistanceCalculator _numericDistanceCalculator;
    private readonly IQuestionService _questionService;
    private readonly IGameNotifier _notifier;
    private readonly ILogger<GameStateMachine> _logger;
    private readonly Random _rnd = new();

    // Časovače jednotlivých otázek (klíč = JoinCode). Po vypršení limitu se otázka
    // vyhodnotí s tím, co stihli hráči odeslat.
    private readonly ConcurrentDictionary<string, Timer> _questionTimers = new();

    public GameStateMachine(
        IChoiceValidator choiceValidator,
        INumericDistanceCalculator numericDistanceCalculator,
        IQuestionService questionService,
        IGameNotifier notifier,
        ILogger<GameStateMachine> logger)
    {
        _choiceValidator = choiceValidator;
        _numericDistanceCalculator = numericDistanceCalculator;
        _questionService = questionService;
        _notifier = notifier;
        _logger = logger;
    }

    public void InitializeGame(GameSession session)
    {
        lock (session.SyncRoot)
        {
            _logger.LogInformation("Initializing Game Loop for {JoinCode}", session.JoinCode);
            session.State = GameState.Preparation;

            // 1. Setup území dle MapGraph
            session.Territories.Clear();
            foreach (var r in MapGraph.AllRegions)
            {
                session.Territories.Add(new TerritoryState { MapPolygonId = r });
            }

            // 2. Náhodné přidělení hlavních měst tak, aby spolu nesousedila
            var availableRegions = MapGraph.AllRegions.ToList();
            foreach (var player in session.Players)
            {
                string? selectedCapital = null;
                availableRegions = availableRegions.OrderBy(x => _rnd.Next()).ToList();

                foreach (var candidate in availableRegions)
                {
                    bool touching = session.Territories
                        .Where(t => t.IsCapital)
                        .Any(t => MapGraph.AreNeighbors(candidate, t.MapPolygonId));

                    if (!touching) { selectedCapital = candidate; break; }
                }

                selectedCapital ??= availableRegions.First(); // fallback při přeplněné mapě

                availableRegions.Remove(selectedCapital);
                var tState = session.Territories.First(x => x.MapPolygonId == selectedCapital);
                tState.IsCapital = true;
                tState.OwnerConnectionId = player.ConnectionId;

                _logger.LogInformation("Player {Nickname} got capital {Region}", player.Nickname, selectedCapital);
            }

            // 3. Pořadí tahů (první kolo náhodně)
            session.TurnOrderConnectionIds = session.Players.Select(p => p.ConnectionId).OrderBy(x => _rnd.Next()).ToList();
            session.CurrentTurnIndex = 0;

            _notifier.BroadcastMapUpdated(session.JoinCode, session);

            StartTerritoryDistributionRound(session);
        }
    }

    // ---------------------------------------------------------------- Distribuce území

    private void StartTerritoryDistributionRound(GameSession session)
    {
        if (!HasFreeTerritory(session))
        {
            StartMainPhase(session);
            return;
        }

        session.State = GameState.TerritoryDistribution;
        session.ActivePlayerConnectionId = string.Empty; // odpovídají všichni
        session.PendingTerritoryPicks = 0;
        session.CurrentQuestion = null;
        // Sync fáze klientům (bez otázky → neunikne správná odpověď).
        _notifier.BroadcastMapUpdated(session.JoinCode, session);
        AskQuestion(session, DrawQuestion(session, QuestionType.Rozstrel));
        _logger.LogInformation("Game {JoinCode} asked Rozstrel (distribuce)", session.JoinCode);
    }

    private void SetupDistributionPicks(GameSession session, List<string> ranked)
    {
        session.TerritoryPickQueue.Clear();
        if (ranked.Count >= 1)
        {
            // 1. místo vybírá 2 území
            session.TerritoryPickQueue.Enqueue(ranked[0]);
            session.TerritoryPickQueue.Enqueue(ranked[0]);
        }
        if (ranked.Count >= 2)
        {
            // 2. místo vybírá 1 území
            session.TerritoryPickQueue.Enqueue(ranked[1]);
        }
        AdvanceTerritoryPick(session);
    }

    private void AdvanceTerritoryPick(GameSession session)
    {
        while (session.TerritoryPickQueue.Count > 0)
        {
            if (!HasFreeTerritory(session))
            {
                break; // už není co rozdělovat – přeskoč zbylé výběry
            }

            var next = session.TerritoryPickQueue.Dequeue();
            session.ActivePlayerConnectionId = next;
            session.PendingTerritoryPicks = 1;
            session.CurrentQuestion = null;
            _notifier.BroadcastMapUpdated(session.JoinCode, session); // sync stavu (fáze + aktivní hráč)
            _notifier.BroadcastTurnChanged(session.JoinCode, next);
            return;
        }

        // Fronta vyčerpaná (nebo došla volná území) -> další kolo / hlavní fáze
        session.ActivePlayerConnectionId = string.Empty;
        session.PendingTerritoryPicks = 0;
        StartTerritoryDistributionRound(session);
    }

    public void ProcessTerritorySelection(GameSession session, string connectionId, string mapPolygonId)
    {
        lock (session.SyncRoot)
        {
            if (session.State != GameState.TerritoryDistribution) return;
            if (session.ActivePlayerConnectionId != connectionId || session.PendingTerritoryPicks <= 0)
            {
                _notifier.BroadcastMessageToPlayer(connectionId, "Nejsi na řadě.");
                return;
            }

            var t = session.Territories.FirstOrDefault(x => x.MapPolygonId == mapPolygonId);
            if (t == null || !string.IsNullOrEmpty(t.OwnerConnectionId))
            {
                _notifier.BroadcastMessageToPlayer(connectionId, "Toto území je už obsazené.");
                return;
            }

            if (!IsValidTerritoryPick(session, connectionId, mapPolygonId))
            {
                _notifier.BroadcastMessageToPlayer(connectionId, "Musíš vybrat volné území sousedící s tvým.");
                return;
            }

            t.OwnerConnectionId = connectionId;
            session.PendingTerritoryPicks = 0;
            _notifier.BroadcastMapUpdated(session.JoinCode, session);

            AdvanceTerritoryPick(session);
        }
    }

    /// <summary>Výběr je platný, pokud sousedí s vlastním územím; pokud žádné volné
    /// sousedící neexistuje, lze vybrat libovolné volné území.</summary>
    private bool IsValidTerritoryPick(GameSession session, string connectionId, string mapPolygonId)
    {
        var owned = session.Territories
            .Where(x => x.OwnerConnectionId == connectionId)
            .Select(x => x.MapPolygonId)
            .ToList();

        bool hasFreeNeighbor = owned.Any(own =>
            session.Territories.Any(x => string.IsNullOrEmpty(x.OwnerConnectionId) && MapGraph.AreNeighbors(own, x.MapPolygonId)));

        if (!hasFreeNeighbor) return true; // pravidlo padá – lze vybrat kdekoliv

        return owned.Any(own => MapGraph.AreNeighbors(own, mapPolygonId));
    }

    // ---------------------------------------------------------------- Hlavní fáze

    private void StartMainPhase(GameSession session)
    {
        session.State = GameState.MainPhase;
        session.CurrentRound = 1;
        session.CurrentTurnIndex = 0;
        SetNextPlayerTurn(session, true);
    }

    private void SetNextPlayerTurn(GameSession session, bool firstTurnOfRound = false)
    {
        if (!firstTurnOfRound)
        {
            session.CurrentTurnIndex++;
        }

        if (session.CurrentTurnIndex >= session.TurnOrderConnectionIds.Count)
        {
            // Nové kolo – posun pořadí o jedno
            session.CurrentRound++;
            if (session.CurrentRound > session.MaxRounds)
            {
                EndGame(session);
                return;
            }

            if (session.TurnOrderConnectionIds.Count > 0)
            {
                var first = session.TurnOrderConnectionIds[0];
                session.TurnOrderConnectionIds.RemoveAt(0);
                session.TurnOrderConnectionIds.Add(first);
            }
            session.CurrentTurnIndex = 0;
        }

        session.ActivePlayerConnectionId = session.TurnOrderConnectionIds[session.CurrentTurnIndex];

        // Přeskoč mrtvé hráče
        var player = session.Players.FirstOrDefault(p => p.ConnectionId == session.ActivePlayerConnectionId);
        if (player == null || player.IsDead)
        {
            SetNextPlayerTurn(session);
            return;
        }

        bool lastRound = session.CurrentRound >= session.MaxRounds;

        // Pokud hráč nemá žádný platný cíl útoku a není poslední kolo -> tah přeskočit
        if (!lastRound && !HasValidAttackTarget(session, session.ActivePlayerConnectionId, lastRound))
        {
            _notifier.BroadcastMessage(session.JoinCode, $"{player.Nickname} nemá na koho zaútočit a tah se přeskakuje.");
            SetNextPlayerTurn(session);
            return;
        }

        session.CurrentQuestion = null;
        session.AttackerConnectionId = string.Empty;
        session.DefenderConnectionId = string.Empty;
        session.TargetTerritoryId = string.Empty;

        _logger.LogInformation("Round {Round}, Turn {Turn}: Player {ConnId}", session.CurrentRound, session.CurrentTurnIndex, session.ActivePlayerConnectionId);
        // Sync stavu (fáze MainPhase + kolo + aktivní hráč); otázka je null → bez úniku.
        _notifier.BroadcastMapUpdated(session.JoinCode, session);
        _notifier.BroadcastTurnChanged(session.JoinCode, session.ActivePlayerConnectionId);
    }

    public void ProcessAttack(GameSession session, string attackerConnectionId, string targetPolygonId)
    {
        lock (session.SyncRoot)
        {
            if (session.State != GameState.MainPhase) return;
            if (!string.IsNullOrEmpty(session.AttackerConnectionId)) return; // útok už probíhá
            if (session.ActivePlayerConnectionId != attackerConnectionId)
            {
                _notifier.BroadcastMessageToPlayer(attackerConnectionId, "Nejsi na řadě.");
                return;
            }

            var t = session.Territories.FirstOrDefault(x => x.MapPolygonId == targetPolygonId);
            if (t == null) return;
            if (t.OwnerConnectionId == attackerConnectionId || string.IsNullOrEmpty(t.OwnerConnectionId))
            {
                _notifier.BroadcastMessageToPlayer(attackerConnectionId, "Nelze útočit na vlastní ani neobsazené území.");
                return;
            }

            bool lastRound = session.CurrentRound >= session.MaxRounds;
            if (!IsValidAttack(session, attackerConnectionId, t, lastRound))
            {
                _notifier.BroadcastMessageToPlayer(attackerConnectionId, "Na toto území nelze zaútočit (musí sousedit s tvým).");
                return;
            }

            session.AttackerConnectionId = attackerConnectionId;
            session.DefenderConnectionId = t.OwnerConnectionId;
            session.TargetTerritoryId = targetPolygonId;

            // Dobývání hlavního města = STEM duel (pokud jsou STEM otázky k dispozici),
            // jinak běžný útok = otázka typu Výběr (při remíze následuje Rozstřel).
            if (t.IsCapital && session.StemPool.Count > 0)
            {
                AskQuestion(session, DrawQuestion(session, QuestionType.STEM));
            }
            else
            {
                AskQuestion(session, DrawQuestion(session, QuestionType.Vyber));
            }
        }
    }

    private bool IsValidAttack(GameSession session, string attackerId, TerritoryState target, bool lastRound)
    {
        // V posledním kole lze útočit na hlavní město živého protihráče bez ohledu na sousednost.
        if (lastRound && target.IsCapital)
        {
            var owner = session.Players.FirstOrDefault(p => p.ConnectionId == target.OwnerConnectionId);
            if (owner != null && !owner.IsDead) return true;
        }

        // Jinak musí cíl sousedit s některým územím útočníka.
        return session.Territories
            .Where(x => x.OwnerConnectionId == attackerId)
            .Any(o => MapGraph.AreNeighbors(o.MapPolygonId, target.MapPolygonId));
    }

    private bool HasValidAttackTarget(GameSession session, string attackerId, bool lastRound)
    {
        return session.Territories.Any(t =>
            !string.IsNullOrEmpty(t.OwnerConnectionId) &&
            t.OwnerConnectionId != attackerId &&
            IsValidAttack(session, attackerId, t, lastRound));
    }

    // ---------------------------------------------------------------- Odpovědi

    public void ProcessAnswer(GameSession session, string connectionId, string answerText)
    {
        lock (session.SyncRoot)
        {
            var q = session.CurrentQuestion;
            if (q == null || q.IsResolved || q.SubmittedAnswers.ContainsKey(connectionId)) return;

            bool isDuel = session.State == GameState.MainPhase && !string.IsNullOrEmpty(session.AttackerConnectionId);
            if (isDuel)
            {
                // Duelu se účastní jen útočník a obránce; diváci nemohou odpovídat.
                if (connectionId != session.AttackerConnectionId && connectionId != session.DefenderConnectionId) return;
            }

            q.SubmittedAnswers[connectionId] = answerText;
            q.SubmissionTimes[connectionId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            int expectedCount = isDuel
                ? 2
                : session.Players.Count(p => !p.IsDead && !p.IsDisconnected);

            if (q.SubmittedAnswers.Count >= expectedCount)
            {
                ResolveQuestion(session);
            }
        }
    }

    /// <summary>Vynutí vyhodnocení po vypršení časového limitu (s tím, co dorazilo).</summary>
    private void OnQuestionTimeout(GameSession session, ActiveQuestion question)
    {
        lock (session.SyncRoot)
        {
            if (session.CurrentQuestion != question || question.IsResolved) return;

            _logger.LogInformation("Question in {JoinCode} timed out", session.JoinCode);

            if (question.QuestionType == "Stem")
            {
                if (question.VotingOpen) TallyStemVotes(session);
                else OpenStemVoting(session);
            }
            else
            {
                ResolveQuestion(session);
            }
        }
    }

    private void ResolveQuestion(GameSession session)
    {
        var q = session.CurrentQuestion;
        if (q == null) return;
        q.IsResolved = true;
        ClearQuestionTimer(session.JoinCode);

        string? winnerId = null;
        List<string> rankedNumeric = new();

        if (q.QuestionType == "Numeric")
        {
            var distances = new List<(string ConnId, double Dist, long Time)>();
            foreach (var kvp in q.SubmittedAnswers)
            {
                var dist = _numericDistanceCalculator.CalculateDistance(kvp.Value, q.CorrectAnswer);
                if (dist.HasValue)
                {
                    distances.Add((kvp.Key, dist.Value, q.SubmissionTimes[kvp.Key]));
                }
            }

            rankedNumeric = distances.OrderBy(x => x.Dist).ThenBy(x => x.Time).Select(x => x.ConnId).ToList();
            winnerId = rankedNumeric.FirstOrDefault();
        }
        else if (q.QuestionType == "Choice")
        {
            var correct = q.SubmittedAnswers
                .Where(kvp => _choiceValidator.IsCorrect(kvp.Value, q.CorrectAnswer))
                .Select(kvp => kvp.Key)
                .ToList();

            // Výherce jen pokud správně odpověděl právě jeden hráč (jinak remíza).
            winnerId = correct.Count == 1 ? correct[0] : null;
        }

        _notifier.BroadcastQuestionResolved(session.JoinCode, q, winnerId);

        if (session.State == GameState.TerritoryDistribution)
        {
            if (rankedNumeric.Count > 0)
            {
                SetupDistributionPicks(session, rankedNumeric);
            }
            else
            {
                // Nikdo neodpověděl platně -> nová otázka
                StartTerritoryDistributionRound(session);
            }
        }
        else if (session.State == GameState.MainPhase)
        {
            ResolveMainPhaseDuel(session, winnerId);
        }
    }

    private void ResolveMainPhaseDuel(GameSession session, string? winnerId)
    {
        if (winnerId == null)
        {
            // Remíza ve Výběru -> rozhodne Rozstřel (útočník + obránce)
            _notifier.BroadcastMessage(session.JoinCode, "Remíza! Následuje Rozstřel.");
            AskQuestion(session, DrawQuestion(session, QuestionType.Rozstrel));
            return;
        }

        FinishDuel(session, winnerId);
    }

    /// <summary>Aplikuje výsledek duelu se známým vítězem (dobytí území / úspěšná obrana)
    /// a ukončí tah.</summary>
    private void FinishDuel(GameSession session, string winnerId)
    {
        if (winnerId == session.AttackerConnectionId)
        {
            var t = session.Territories.First(x => x.MapPolygonId == session.TargetTerritoryId);
            var oldOwner = t.OwnerConnectionId;
            t.OwnerConnectionId = session.AttackerConnectionId;
            t.ConquerCount++;

            _notifier.BroadcastMessage(session.JoinCode, "Útok byl úspěšný!");

            if (t.IsCapital)
            {
                var deadPlayer = session.Players.FirstOrDefault(p => p.ConnectionId == oldOwner);
                if (deadPlayer != null)
                {
                    deadPlayer.IsDead = true;

                    // Dobyvatel přebírá veškeré území poraženého...
                    foreach (var terr in session.Territories.Where(x => x.OwnerConnectionId == oldOwner))
                    {
                        terr.OwnerConnectionId = session.AttackerConnectionId;
                    }

                    // ...i jeho tahy (nahradíme jeho pozice v pořadí dobyvatelem).
                    for (int i = 0; i < session.TurnOrderConnectionIds.Count; i++)
                    {
                        if (session.TurnOrderConnectionIds[i] == oldOwner)
                            session.TurnOrderConnectionIds[i] = session.AttackerConnectionId;
                    }

                    _notifier.BroadcastMessage(session.JoinCode, $"Hráč {deadPlayer.Nickname} byl zničen!");
                }
            }

            _notifier.BroadcastMapUpdated(session.JoinCode, session);

            // Výhra: zbývá jen jeden živý hráč
            if (session.Players.Count(p => !p.IsDead) <= 1)
            {
                EndGame(session);
                return;
            }
        }
        else
        {
            _notifier.BroadcastMessage(session.JoinCode, "Obrana byla úspěšná!");
        }

        // Konec tahu
        session.AttackerConnectionId = string.Empty;
        session.DefenderConnectionId = string.Empty;
        session.TargetTerritoryId = string.Empty;
        SetNextPlayerTurn(session);
    }

    // ---------------------------------------------------------------- STEM duel

    public void ProcessStemAnswer(GameSession session, string connectionId, string text, List<string> photoUrls)
    {
        lock (session.SyncRoot)
        {
            var q = session.CurrentQuestion;
            if (q == null || q.QuestionType != "Stem" || q.IsResolved || q.VotingOpen) return;
            // Odpovídá jen útočník a obránce.
            if (connectionId != session.AttackerConnectionId && connectionId != session.DefenderConnectionId) return;
            if (q.SubmittedAnswers.ContainsKey(connectionId)) return;

            q.SubmittedAnswers[connectionId] = text ?? string.Empty;
            q.SubmittedPhotos[connectionId] = (photoUrls ?? new List<string>()).Take(2).ToList();
            q.SubmissionTimes[connectionId] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // Oba duelisté odpověděli -> otevři hlasování.
            if (q.SubmittedAnswers.ContainsKey(session.AttackerConnectionId) &&
                q.SubmittedAnswers.ContainsKey(session.DefenderConnectionId))
            {
                OpenStemVoting(session);
            }
        }
    }

    private void OpenStemVoting(GameSession session)
    {
        var q = session.CurrentQuestion;
        if (q == null) return;
        q.VotingOpen = true;

        // Porota = živí hráči mimo oba duelisty.
        var jurors = session.Players.Count(p =>
            !p.IsDead && !p.IsDisconnected &&
            p.ConnectionId != session.AttackerConnectionId &&
            p.ConnectionId != session.DefenderConnectionId);

        // Odhal odpovědi + referenční řešení a spusť hlasování.
        _notifier.BroadcastVotingStarted(session.JoinCode, q);

        if (jurors == 0)
        {
            // Není kdo hlasovat -> rozhodne Rozstřel mezi duelisty.
            _notifier.BroadcastMessage(session.JoinCode, "Žádná porota – rozhodne Rozstřel.");
            BeginStemTiebreak(session);
            return;
        }

        StartTimer(session, q, 30); // 30 s na hlasování
    }

    public void ProcessVote(GameSession session, string voterConnectionId, string votedForConnectionId)
    {
        lock (session.SyncRoot)
        {
            var q = session.CurrentQuestion;
            if (q == null || q.QuestionType != "Stem" || !q.VotingOpen || q.IsResolved) return;

            // Hlasovat může jen živá porota (ne duelisté), a jen jednou.
            if (voterConnectionId == session.AttackerConnectionId || voterConnectionId == session.DefenderConnectionId) return;
            var voter = session.Players.FirstOrDefault(p => p.ConnectionId == voterConnectionId);
            if (voter == null || voter.IsDead || voter.IsDisconnected) return;
            if (q.Votes.ContainsKey(voterConnectionId)) return;

            // Platí hlas pro útočníka, obránce, nebo "NONE".
            if (votedForConnectionId != session.AttackerConnectionId &&
                votedForConnectionId != session.DefenderConnectionId &&
                votedForConnectionId != ActiveQuestion.VoteNone) return;

            q.Votes[voterConnectionId] = votedForConnectionId;

            var jurors = session.Players.Count(p =>
                !p.IsDead && !p.IsDisconnected &&
                p.ConnectionId != session.AttackerConnectionId &&
                p.ConnectionId != session.DefenderConnectionId);

            if (q.Votes.Count >= jurors)
            {
                TallyStemVotes(session);
            }
        }
    }

    private void TallyStemVotes(GameSession session)
    {
        var q = session.CurrentQuestion;
        if (q == null) return;

        int attackerVotes = q.Votes.Count(v => v.Value == session.AttackerConnectionId);
        int defenderVotes = q.Votes.Count(v => v.Value == session.DefenderConnectionId);
        int noneVotes = q.Votes.Count(v => v.Value == ActiveQuestion.VoteNone);

        string? winnerId = null;
        if (attackerVotes > defenderVotes && attackerVotes > noneVotes) winnerId = session.AttackerConnectionId;
        else if (defenderVotes > attackerVotes && defenderVotes > noneVotes) winnerId = session.DefenderConnectionId;

        q.IsResolved = true;
        ClearQuestionTimer(session.JoinCode);
        _notifier.BroadcastQuestionResolved(session.JoinCode, q, winnerId);

        if (winnerId != null)
        {
            FinishDuel(session, winnerId);
        }
        else
        {
            // Remíza / nikdo neodpověděl správně -> rozhodne Rozstřel.
            _notifier.BroadcastMessage(session.JoinCode, "Porota nerozhodla – následuje Rozstřel.");
            BeginStemTiebreak(session);
        }
    }

    /// <summary>Po nerozhodném STEM duelu rozhodne Rozstřel mezi útočníkem a obráncem.</summary>
    private void BeginStemTiebreak(GameSession session)
    {
        AskQuestion(session, DrawQuestion(session, QuestionType.Rozstrel));
    }

    private void EndGame(GameSession session)
    {
        session.State = GameState.EndGame;
        ClearQuestionTimer(session.JoinCode);

        foreach (var p in session.Players)
        {
            p.Score = p.IsDead
                ? 0
                : session.Territories.Where(t => t.OwnerConnectionId == p.ConnectionId).Sum(t => t.PointValue);
        }

        session.Players = session.Players.OrderByDescending(p => p.Score).ToList();

        _logger.LogInformation("Game {JoinCode} ended. Winner: {Winner}", session.JoinCode, session.Players.FirstOrDefault()?.Nickname);
        _notifier.BroadcastGameEnded(session.JoinCode, session);
    }

    // ---------------------------------------------------------------- Pomocné

    private bool HasFreeTerritory(GameSession session) =>
        session.Territories.Any(t => string.IsNullOrEmpty(t.OwnerConnectionId));

    /// <summary>Vybere náhodnou otázku daného typu ze zásobníku session (bez opakování).
    /// Pokud je zásobník prázdný, použije se fallback (mock služba) – užitečné pro testy/demo.</summary>
    private ActiveQuestion DrawQuestion(GameSession session, QuestionType type)
    {
        var pool = type switch
        {
            QuestionType.Vyber => session.VyberPool,
            QuestionType.STEM => session.StemPool,
            _ => session.RozstrelPool
        };

        if (pool.Count > 0)
        {
            var idx = _rnd.Next(pool.Count);
            var def = pool[idx];
            pool.RemoveAt(idx);
            return new ActiveQuestion
            {
                QuestionText = def.Text,
                CorrectAnswer = def.CorrectAnswer,
                QuestionType = MapType(def.Type),
                Options = new List<string>(def.Options),
                TimeLimitSeconds = def.TimeLimitSeconds
            };
        }

        return type == QuestionType.Vyber
            ? _questionService.GetRandomChoiceQuestion()
            : _questionService.GetRandomRozstrelQuestion();
    }

    private static string MapType(QuestionType t) => t switch
    {
        QuestionType.Vyber => "Choice",
        QuestionType.STEM => "Stem",
        _ => "Numeric"
    };

    /// <summary>Nastaví aktuální otázku, rozešle klientům verzi BEZ správné odpovědi
    /// a spustí časový limit.</summary>
    private void AskQuestion(GameSession session, ActiveQuestion q)
    {
        session.CurrentQuestion = q;

        var sanitized = new ActiveQuestion
        {
            QuestionText = q.QuestionText,
            QuestionType = q.QuestionType,
            Options = new List<string>(q.Options),
            TimeLimitSeconds = q.TimeLimitSeconds
            // CorrectAnswer záměrně vynecháno – odhalí se až při vyhodnocení
        };
        _notifier.BroadcastQuestionStarted(session.JoinCode, sanitized);

        StartQuestionTimer(session, q);
    }

    private void StartQuestionTimer(GameSession session, ActiveQuestion q)
        => StartTimer(session, q, Math.Clamp(q.TimeLimitSeconds, 4, 60));

    private void StartTimer(GameSession session, ActiveQuestion q, int seconds)
    {
        ClearQuestionTimer(session.JoinCode);
        var timer = new Timer(_ => OnQuestionTimeout(session, q), null, seconds * 1000, Timeout.Infinite);
        _questionTimers[session.JoinCode] = timer;
    }

    private void ClearQuestionTimer(string joinCode)
    {
        if (_questionTimers.TryRemove(joinCode, out var timer))
        {
            timer.Dispose();
        }
    }
}
