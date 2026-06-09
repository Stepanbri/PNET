namespace Axiom.Domain.GameObjects;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

public class GameSession
{
    public string JoinCode { get; set; } = string.Empty;
    public Enums.GameState State { get; set; } = Enums.GameState.Lobby;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Player> Players { get; set; } = new();
    public List<TerritoryState> Territories { get; set; } = new();
    
    // Game loop specific state
    public List<string> TurnOrderConnectionIds { get; set; } = new();
    public int CurrentTurnIndex { get; set; } = 0;
    public int CurrentRound { get; set; } = 1;
    public int MaxRounds { get; set; } = 5;

    // The question currently being asked
    public ActiveQuestion? CurrentQuestion { get; set; }

    // E.g. whose turn is it to pick a territory, or attack?
    public string ActivePlayerConnectionId { get; set; } = string.Empty;
    
    // During an attack
    public string AttackerConnectionId { get; set; } = string.Empty;
    public string DefenderConnectionId { get; set; } = string.Empty;
    public string TargetTerritoryId { get; set; } = string.Empty;
    
    // Used in TerritoryDistribution
    public int PendingTerritoryPicks { get; set; } = 0;
    public Queue<string> TerritoryPickQueue { get; set; } = new();

    // Will hold the loaded question packs for this session
    public List<int> SelectedQuestionPackIds { get; set; } = new();

    // Souhrny balíčků přidaných v lobby (pro zobrazení v UI, posílá se klientům)
    public List<LobbyPack> AddedPacks { get; set; } = new();

    // Agregované počty otázek dle typu – počítané z přidaných balíčků.
    public int RozstrelCount => AddedPacks.Sum(p => p.RozstrelCount);
    public int VyberCount => AddedPacks.Sum(p => p.VyberCount);
    public int StemCount => AddedPacks.Sum(p => p.StemCount);

    // In-memory zásobníky otázek načtené z DB při přidání balíčku.
    // [JsonIgnore] – nikdy se neposílají klientům (jinak by unikly správné odpovědi).
    [JsonIgnore] public List<QuestionDefinition> RozstrelPool { get; set; } = new();
    [JsonIgnore] public List<QuestionDefinition> VyberPool { get; set; } = new();
    [JsonIgnore] public List<QuestionDefinition> StemPool { get; set; } = new();

    // Zámek pro synchronizaci mutací stavu (více SignalR vláken + časovač otázky).
    [JsonIgnore] public object SyncRoot { get; } = new object();
}
