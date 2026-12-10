# Zombie Shooter

C# / MonoGame top-down survival shooter with solo, local co-op, and a local
TCP server for two clients. Graphics and text are drawn procedurally; no asset
pipeline or external artwork is needed.

## Run

Requires .NET 8 (or a compatible newer SDK) and an OpenGL desktop. Restore needs
NuGet access or cached packages.

```sh
dotnet build ZombieShooter.sln -m:1
dotnet run --project src/ZombieShooter --no-build
```

If mouse aiming is stuck on Linux, prefix the run command with `SDL_VIDEODRIVER=x11`.
Run headless regression checks, including local TCP integration tests:

```sh
dotnet run --project tests/ZombieShooter.Core.Tests
```

For network play, start the server, then run the client command in two terminals:

```sh
dotnet run --project src/ZombieShooter.Server -- 7777 normal
dotnet run --project src/ZombieShooter -- --connect 127.0.0.1 7777
```

Server modes: `normal`, `horde`, `brute`. The server listens on
loopback, waits for both players, and pauses when either disconnects. A replacement
client takes the vacant slot. Restart the server and clients for a new match.

## Controls

| Action | P1 / network player | Local P2 |
|---|---|---|
| Move | WASD | Arrows / left stick |
| Aim / fire | Mouse / left button | IJKL / Enter or right Ctrl; right stick / trigger |
| Reload | E | O / controller X |
| Pistol / shotgun | 1 / 2 | 9 / 0; LB / RB |
| Undo last valid command | Z | N |
| Pause / restart | P / R | Shared |
| Checkpoint | T to create or load | Shared |
| Command console | F1 to open or close | Shared |
| Solo / co-op | F2 | Starts a new local session |
| Mode | F3 | Normal → Horde → Brute; starts a new session |
| Stats panel | F4 to open or close | Shared |
| Exit | Escape | Shared |

The F1 console shows the outcome of each action. Press Enter to submit or Escape
to close. Commands target local P1 or your own online player.

| Command | Effect |
|---|---|
| `reload` | Starts refilling the equipped weapon if its magazine is below capacity. The HUD shows the reload timer. |
| `weapon pistol` | Equips the pistol. You start with it equipped. |
| `weapon shotgun` | Grants and equips a shotgun with a full magazine for the rest of the match. Repeating the command refills it. |
| `god mode` | Toggles damage immunity for your player. The HUD shows `HP INF` while active. Enter it again to resume taking damage. |
| `undo` | Reverses your last successful reload start or weapon switch while it is still reversible. Firing or finishing the reload invalidates undo. |

With an unrestricted local facade or an administrator Security Proxy, try
`weapon shotgun then god mode` in a fresh match. The console reports
`SHOTGUN GRANTED / FULL MAGAZINE` followed by `GOD MODE ON / INFINITE HEALTH`. Actions run in order on the
next simulation tick. While local play is paused, commands are rejected; close the console and press P
to resume before submitting them.

P, R, F2 and F3 apply only to local games. In network play the server chooses the
mode. Losing focus pauses local play and clears outgoing network input.

Kill each wave, collect health and temporary shotguns, and survive. Reload is
manual; reserve ammo is unlimited. Surviving players receive three stacked weapon
upgrades after each wave; a fallen partner revives if the other survives. The
match ends when everyone dies. The high score lasts for the process lifetime.

## Code and coursework

- `ZombieShooter.Core`: simulation, design patterns, snapshots and TCP networking.
- `ZombieShooter`: desktop input, drawing and HUD.
- `ZombieShooter.Server`: server entry point.
- `ZombieShooter.Core.Tests`: regression tests and the Prototype experiment.
- `ZombieShooter.Benchmarks`: BenchmarkDotNet Flyweight and Proxy experiments.

[Requirements and pattern mapping](docs/PROJEKTO_APRASAS.md) record the coursework
criteria and current implementation. Each pattern follows the GoF structure used
in the course slides.

`ZombieDirector` runs one recipe per zombie kind on a `ZombieBuilder`; the
resulting archetypes are Prototype templates cloned on each spawn. Modes differ
only by wave Strategy (`NormalMode`, `HordeMode`, `BruteMode`), and
`GameFacade.CreatePreset` exposes Normal, Horde and Brute to desktop and server.

`IZombieFamilyFactory` follows the Abstract Factory structure on slide 44:
`StandardZombieFactory` and `ArmoredZombieFactory` each create three product types
(`WalkerZombie`, `RunnerZombie`, `BruteZombie`). The standard concrete products
remain `Walker`, `Runner`, and `Brute`; the armored family adds 30 health per zombie.
The existing Factory Method creators delegate construction to the selected family;
Builder recipes, Prototype cloning, and wave scaling remain in the spawn path.
All existing presets use the standard family. To select the other family in code:

```csharp
var session = new GameSession(family: new ArmoredZombieFactory());
```

The desktop game and server also implement `INotificationOutput`: the same hosts
are Facade clients, Observer subscribers, and the two Bridge output implementations.
`WeaponStats` supplies immutable pistol/shotgun defaults and snapshot weapon data;
`IWeapon` is the common contract for `Weapon` and `WeaponDecorator`.
The three bonuses wrap `IWeapon`; operations delegate through every layer.
`Shoot(player, factory, bullets)` and `Reload(player)` receive context explicitly;
additional overloads carry effective stats through the chain so no bonus is lost.
Player retains ammo and timers. Commands receive the session in `Execute(session)`
and `Undo(session)`; undo is restricted to the session of successful execution.

`PickupEffect` follows the Template Method structure (lecture 8, slide 11):
the non-virtual (`<<final>>`) `Collect(player)` fixes the sequence alive check →
`CanCollect` hook → optional reload interruption (`InterruptsReload` hook) →
abstract `Apply` step → action-version bump. `HealthPickupEffect` and
`ShotgunPickupEffect` override only the varying steps; the session keeps one
shared effect per `PickupKind`.

`ITeamComponent`, `Player` and `Team` follow the Composite structure (lecture 9,
slide 14) with the transparent variant: the component declares `Add`, `Remove`,
`GetChild` and `ChildCount` with leaf defaults (C# default interface methods), so
`Player` implements only the operations `IsAlive`, `UpgradeWeapons` and `Revive`.
`Team` stores children and forwards each operation; `GameSession` is the client
and runs wave-end upgrades, revivals and the game-over check on one team.

`IAggregate<T>`, `IIterator<T>`, `Team` and `TeamIterator` follow the Iterator
structure (lecture 8, slide 32): `Team.CreateIterator()` returns
`new TeamIterator(this)`, and the iterator exposes `First`, `Next`, `IsDone` and
`CurrentItem` while walking the composite tree depth-first. `GameSession` uses
this external iterator for every player traversal (ticks, targeting, damage,
pickups, lookups) instead of reading the player list directly.

`IZombieFlyweight`, `ZombieFlyweight` and `ZombieFlyweightFactory` implement
Flyweight. Zombies share immutable kind, speed and XP reward values through a
cache keyed by `(Kind, Speed, XpReward)` after wave scaling. Position, health,
radius and mutable attack profiles remain individual. `Zombie.Advance` delegates
movement to the shared flyweight. The creation benchmark found no measurable
allocation savings and a 2–39% increase in execution time for the tested sizes.

`GameSession` delegates simulation behavior to `IGameState`. The four concrete
states are `IntermissionState`, `ActiveState`, `PausedState` and `GameOverState`.
Pausing preserves the previous state; resuming restores it. Paused and game-over
states do not advance simulation. Unlike State, `IGameMode` Strategy is selected
when a session starts and defines wave parameters rather than session phases.

`IGameAccess` is the common Proxy subject interface; `GameFacade` is the real
subject. The desktop client can use `SecurityGameProxy` (restricts special
commands for non-admins), `LoggingGameProxy` (records command submission results)
or `LazyGameProxy` (creates the facade on first access). Select the implementation
in `ZombieShooterGame.Restart()`. These are local demonstrations, not network
authentication; network commands bypass the desktop proxy. Accessing `Session`
immediately during restart initializes the lazy subject at that point.

To demonstrate Security Proxy, switch `isAdmin` between `false` and `true` and
try `god mode` and `weapon shotgun` in the F1 console. Logging Proxy writes to
the terminal when the desktop project uses `OutputType` `Exe`. Lazy Proxy exposes
`IsCreated` to verify deferred initialization.

Run the performance experiments in Release mode:

```sh
dotnet run -c Release --project benchmarks/ZombieShooter.Benchmarks
```

Select `FlyweightBenchmarks`, or `ProxyBenchmarks` and `ProxyCreationBenchmarks`,
in the benchmark project's `Program.cs`. Proxy measurements show 15.71 ns for
direct command submission and clearing, 17.41 ns for Security, 57.84 ns for
Logging and 20.36 ns for initialized Lazy. Logging allocates 120 B per operation
without terminal output. Lazy creation before first access allocates 96 B versus
2512 B for direct creation; after access it allocates 2608 B. These are allocated
bytes, not retained heap size.

[Diagram alignment notes](docs/DIAGRAM_ALIGNMENT.md) describe necessary corrections
to the supplied full diagram and the retained runtime details.

[Current class diagram](docs/uml/01-current-classes.svg)
([PlantUML](docs/uml/01-current-classes.puml)) ·
[Use cases](docs/uml/00-use-cases.puml) ·
[Observer sequence (PlantUML)](docs/uml/02-observer-sequence.puml) ·
[Prototype experiment](docs/PROTOTYPE_REPORT.md) ·
[Flyweight experiment](docs/FLYWEIGHT_REPORT.md) ·
[Proxy experiments](docs/PROXY_REPORT.md)

Per-pattern views show each pattern with its GoF roles and the classes it connects to:
[Template Method](docs/uml/13-template-method.svg) ([PlantUML](docs/uml/13-template-method.puml)) ·
[Iterator](docs/uml/14-iterator.svg) ([PlantUML](docs/uml/14-iterator.puml)) ·
[Composite](docs/uml/15-composite.svg) ([PlantUML](docs/uml/15-composite.puml)).

The following diagrams cover lectures 10 and 11.

- [Chain of Responsibility](docs/uml/16-chain-of-responsibility.svg) ([PlantUML](docs/uml/16-chain-of-responsibility.puml))
- [Interpreter](docs/uml/17-interpreter.svg) ([PlantUML](docs/uml/17-interpreter.puml))
- [Mediator](docs/uml/18-mediator.svg) ([PlantUML](docs/uml/18-mediator.puml))

The per-pattern views are maintained by hand and share `docs/uml/pattern-style.puml.inc`.

The archived main class diagram covers the project through lecture 9 and needs
to be synchronized with Flyweight, State and Proxy. Its model includes fields,
properties, events, constructors, and methods at every visibility level. Records,
enums, transport types, and drawing helpers are included. Inherited members are
shown on their base types; partial classes are merged. C# types, parameter defaults,
accessor visibility, and member modifiers are retained. Captured primary-constructor
parameters are marked explicitly. Arrows focus on inheritance, interface
implementations, ownership, stored-object references, and selected pattern
interactions. Parameter/return-type dependencies and enum attribute arrows are
omitted because the member signatures already show those types. All classes and
members remain in the diagram. Associations show multiplicities at both ends,
including optional references and collection bounds; inheritance and dependencies
have no multiplicities. Multiplicities describe initialized valid states, with
repeated field slots (such as pistol/shotgun) counted separately. The SVG is large and should be viewed with zoom.

Compiler-generated record methods/backing fields, implicit constructors, top-level
entry-point statements, local variables/functions, and test code are outside this
class model. External base types are shown without their members.

Regenerate declarations and structural links with the SDK-based generator (no
additional NuGet packages), then render with PlantUML. Explicit ownership and
behavioral links are maintained in `docs/uml/class-relationships.puml.inc`:

```sh
dotnet run --project tools/UmlGenerator
python3 tools/render-uml.py
```

For a standalone PlantUML jar, use `python3 tools/render-uml.py --jar /path/to/plantuml.jar`.
Without Graphviz, add `--smetana` to use PlantUML's built-in layout engine. Render a
per-pattern view by passing its source, e.g. `python3 tools/render-uml.py docs/uml/14-iterator.puml`.
The renderer adds a solid white SVG canvas so text and arrows remain readable in
dark image viewers.

Desktop rendering and physical controller input require manual validation.
