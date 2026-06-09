# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

**Axiom (STEM Dobyvatel)** — a turn-based, real-time multiplayer knowledge/strategy game for the KIV/PNET course, inspired by the Czech TV show *Dobyvatel/Vyzyvatel*. Players capture regions on a map of the Czech Republic by answering STEM questions. Built on .NET 8 (Blazor WebAssembly + ASP.NET Core + SignalR + EF Core/SQLite).

The authoritative game rules and game loop are in `/home/stepanbri/ZCU/PNET_SEM/gameloop a pravidla hry.txt` — **read it before touching game logic**. The assignment brief is `Zadani semestralni prace.txt` and the architecture plan is `navrh od antigravity pro implementation_plan.md` (both in the same parent directory). The code, comments, and all user-facing strings are in **Czech** — match that convention.

## Commands

```bash
# Build the whole solution
dotnet build Axiom.sln

# Run the app (Server hosts the Blazor client AND the API/SignalR hub — run only this)
dotnet run --project Axiom.Server
#   -> http://localhost:5032, https://localhost:7158, Swagger at /swagger

# EF Core migrations (DbContext lives in Infrastructure, but DI is wired in Server)
dotnet ef migrations add <Name> --project Axiom.Infrastructure --startup-project Axiom.Server
dotnet ef database update         --project Axiom.Infrastructure --startup-project Axiom.Server
```

The SQLite database file (`axiom.db`) is created next to the running Server. `Axiom.Client` has its own launch profile but is **not** run standalone — it is served as static WASM files by `Axiom.Server` (hosted Blazor model; `Axiom.Server.csproj` references `Axiom.Client.csproj`).

### Tests
```bash
dotnet test                 # run all tests (Axiom.Tests)
dotnet test --filter "FullyQualifiedName~ChoiceValidator"   # single class/method
```
`Axiom.Tests` (xUnit) covers the validators (`Validation/`) and the core `GameStateMachine` rules (capital placement, 2+1 territory distribution, attack adjacency + last-round capital exception, capital conquest → death/territory/turn inheritance, scoring). It references only `Axiom.GameEngine` + `Axiom.Domain`, which also proves the engine's independence from Blazor. Engine tests use the fakes in `TestSupport.cs` (`FakeNotifier`, `FakeQuestionService`).

## Architecture (Clean Architecture + Client-Server)

Five projects with a strict, one-directional dependency flow. The golden rule: **the game engine must never depend on Blazor, SignalR, or EF Core.**

- **`Axiom.Domain`** — pure C#, zero infrastructure dependencies. Two distinct families of types:
  - `Entities/` — persisted via EF Core (`User`, `QuestionPack`, `Question`; all extend `EntityBase`).
  - `GameObjects/` — **in-memory only**, never persisted (`GameSession`, `Player`, `TerritoryState`, `ActiveQuestion`).
- **`Axiom.GameEngine`** — the "heart". In-memory state, the game loop, and answer validation. Exposes only C# interfaces (`IGameManager`, `IGameStateMachine`, `IGameNotifier`, validators). Has no idea a web layer exists.
- **`Axiom.Infrastructure`** — EF Core `AppDbContext`, `Repository<T>` + `UnitOfWork` (Repository/UoW pattern), SQLite, migrations.
- **`Axiom.Server`** — ASP.NET Core host. REST controllers (`AuthController`, `QuestionPacksController`, `UploadController`) + `GameHub` (SignalR). `SignalRGameNotifier` *implements* the engine's `IGameNotifier`, so the engine pushes updates without referencing SignalR. Also serves the Blazor WASM files and `/uploads`.
- **`Axiom.Client`** — Blazor WASM. A "dumb" view: renders UI, forwards clicks. Talks to the server via `GameClientService` (SignalR) and `AuthService` (HTTP). Pages under `Pages/`, the interactive ČR map under `Pages/Game/`.

### Key flows and invariants

- **Player identity = SignalR `ConnectionId`.** It is the key everywhere (turn order, territory ownership, answer maps, attacker/defender). A reconnect swaps the old ConnectionId for the new one (`GameManager.HandleReconnect`). There is no persistent player account in a running game (login is only for managing question packs).
- **Sessions are in-memory, server-side, singleton.** `GameManager` (registered as a singleton) holds all `GameSession`s in `ConcurrentDictionary`s keyed by 6-char join code, plus a `ConnectionId -> JoinCode` map. Running games are intentionally **not** persisted — a server crash loses them by design.
- **Game loop is a state machine** (`GameStateMachine`, `GameState` enum): `Lobby -> Preparation -> TerritoryDistribution -> MainPhase -> EndGame`. `GameManager` owns lobby/connection lifecycle; `GameStateMachine` owns everything from "Start Game" onward (capital assignment, turn order, question resolution, attacks, scoring).
- **Comms direction:** Client → Server via `GameHub` invoke methods (`CreateLobby`, `JoinLobby`, `AddQuestionPack`, `RemoveQuestionPack`, `KickPlayer`, `StartGame`, `SubmitAnswer`, `SelectTerritory`, `AttackTerritory`, `SubmitStemAnswer`, `Vote`). Server → Client via `IGameNotifier` broadcasts to the join-code group (`LobbyUpdated`, `MapUpdated`, `QuestionStarted`, `VotingStarted`, `QuestionResolved`, `TurnChanged`, `GameEnded`, `ReceiveMessage`) plus `Kicked` (direct to the kicked client). The whole `GameSession` is serialized on most broadcasts.
- **Answer hiding:** `GameStateMachine.AskQuestion` broadcasts a *sanitized* `ActiveQuestion` (no `CorrectAnswer`); the real answer is only revealed in `QuestionResolved`/`VotingStarted`. The in-memory question pools on `GameSession` (`RozstrelPool`/`VyberPool`/`StemPool`) are `[JsonIgnore]` so the answer bank never reaches clients.
- **Questions come from the DB.** When the host adds a pack in the lobby (`GameHub.AddQuestionPack`), the hub loads that pack's questions from SQLite, builds `QuestionDefinition`s, and appends them to the session pools (+ a `LobbyPack` summary for display/counts). The engine draws from these pools (`DrawQuestion`, no repeats); `MockQuestionService` is only a fallback when a pool is empty.
- **Question timing & concurrency:** each question has a server-side `System.Threading.Timer` (in `GameStateMachine`); on expiry it resolves with whatever was submitted. STEM has two timed phases (answer, then 30 s voting). Because timer threads and SignalR threads both mutate state, all state-machine entry points lock `GameSession.SyncRoot`.
- **Map topology** lives in `Axiom.GameEngine/Core/MapGraph.cs` — a static adjacency dictionary of 15 regions (Czech kraj codes; Středočeský is split into `STC_W`/`STC_E` so Praha isn't fully enclosed). It is the single source of truth for neighbor checks (capital placement, territory distribution, attack validity).
- **Map rendering:** `Map.razor` fetches the real ČR map `wwwroot/cz_mapa_herni.svg` (simplemaps, viewBox `0 0 1000 570`) at runtime, parses the `<path>` regions with `XDocument`, and renders them as Blazor-bound polygons (fill = owner color, gold stroke = capital, pulsing stroke = selectable). It maps SVG NUTS ids → game regions (`CZ10`→PHA, `CZ20`→STC_E, `path16`→STC_W, `CZ31`→JHC, … `CZ80`→MSK) and mirrors `MapGraph` adjacency client-side **only** for highlighting selectable/attackable territories — the server remains authoritative. Parsed paths are cached in a `static`. Note: SVG `<text>` can't be written as a normal Razor tag (Razor reserves `<text>`), so labels are emitted via `MarkupString`; and Czech-locale double formatting must use `InvariantCulture` for SVG coordinates.
- **Question semantics:** `QuestionType` enum is `Rozstrel | Vyber | STEM`, mapped to the in-flight `ActiveQuestion.QuestionType` strings `"Numeric" | "Choice" | "Stem"` (`GameStateMachine.MapType`). Rozstřel = closest distance, tie-break by submission time. Výběr with ≠1 correct answer = tie → triggers a Rozstřel. STEM (capital attacks, if STEM questions exist) = both duelists answer with text + up to 2 photos, then non-duelist jurors vote (or "NONE"); no majority → Rozstřel tiebreak. URL state: the **only** thing allowed in the URL is the join code.
- **Capital conquest** kills the owner (`IsDead`), transfers all their territories to the conqueror, **and** replaces their slots in `TurnOrderConnectionIds` with the conqueror (turn inheritance). Game ends when one player remains or `MaxRounds` (5) elapse; score = sum of owned `TerritoryState.PointValue` (capital 1000 / conquered ≥2× 400 / else 200), dead players score 0.

### Notes / remaining nice-to-haves

- The DB schema is created at Server startup via `db.Database.Migrate()` in `Program.cs`.
- `MainLayout.razor` is minimal and `Layout/NavMenu.razor` still has template links (Counter/Weather) — harmless, not wired into the shell. The `WeatherForecast*` files are leftover template cruft.
- `AuthService` keeps login state in memory only (lost on refresh — no localStorage).
- The 15-second disconnect grace period ("session shadowing") sets `IsDisconnected` but has no timer/fallback driving it; reconnect (`HandleReconnect`) is not wired from the client.
- `QuestionPacksController` has no update (PUT/PATCH) endpoints and no whole-pack delete; questions can be added/deleted only.
