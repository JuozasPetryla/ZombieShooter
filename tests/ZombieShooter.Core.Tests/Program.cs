using System.Numerics;
using ZombieShooter.Core;
using ZombieShooter.Core.Commands;
using ZombieShooter.Core.Networking;
using ZombieShooter;

int passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    passed++;
    Console.WriteLine($"PASS {message}");
}
const float dt = 1f / 60;
var empty = new Dictionary<int, PlayerInput>();
var session = new GameSession();
session.Update(0, empty);
Check(session.Wave == 0 && session.Bullets.Count == 0, "Zero-duration startup update is a no-op");
var player = session.Players[0];
var origin = player.Position;
session.Update(dt, new Dictionary<int, PlayerInput> { [player.Id] = new(new Vector2(1, 1), Vector2.Zero, false) });
Check(Math.Abs(Vector2.Distance(origin, player.Position) - 220 * dt) < 0.001f, "Diagonal movement is normalized");
for (int i = 0; i < 200; i++) session.Update(dt, new Dictionary<int, PlayerInput> { [player.Id] = new(new Vector2(-1, -1), Vector2.UnitX, false) });
Check(player.Position.X >= 31 && player.Position.Y >= 81, "Players remain inside the arena");
session.Update(dt, new Dictionary<int, PlayerInput> { [player.Id] = new(new Vector2(float.NaN, 0), new Vector2(float.PositiveInfinity, 0), false) });
Check(float.IsFinite(player.Position.X) && float.IsFinite(player.Aim.X), "Invalid input cannot poison simulation positions");

var combat = new GameSession(mode: new TestMode());
var events = new List<GameEvent>();
combat.Attach(new RecordingObserver(events));
combat.Update(dt, empty);
Check(combat.Wave == 1 && combat.Zombies.Count == 1, "Mode strategy starts a wave and spawns enemies");
var zombie = combat.Zombies[0];
var shooter = combat.Players[0];
zombie.Position = shooter.Position + new Vector2(45, 0);
zombie.Health = 35;
combat.Update(0.1f, new Dictionary<int, PlayerInput> { [shooter.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(combat.Score == 10 && combat.Zombies.Count == 0, "Swept bullet hits an enemy crossed within a tick");
Check(combat.State == SessionState.Intermission && events.Any(e => e.Name == "WaveCleared"), "Wave ends only when all enemies are defeated");
Check(events.Count(e => e.Name == "ZombieKilled") == 1, "Kill observer fires once");
combat.Update(dt, empty);
Check(combat.Wave == 2, "Next wave starts after intermission");
shooter.Health = 10;
combat.Zombies[0].Position = shooter.Position;
combat.Update(dt, empty);
Check(combat.State == SessionState.GameOver, "Last player death ends session");
int score = combat.Score;
combat.Update(dt, empty);
Check(combat.Score == score && shooter.Health == 0, "Game-over simulation is frozen");

var coop = new GameSession(2, mode: new TestMode());
coop.Update(dt, empty);
coop.Players[0].Health = 0;
coop.Players[1].Position = new Vector2(640, 360);
coop.Zombies[0].Position = coop.Players[1].Position + new Vector2(45, 0);
coop.Zombies[0].Health = 35;
coop.Update(0.1f, new Dictionary<int, PlayerInput> { [coop.Players[1].Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(coop.State == SessionState.Intermission && coop.Players[0].Health == 50, "Surviving teammate revives partner at wave boundary");
var fresh = new GameSession();
Check(fresh.Wave == 0 && fresh.Score == 0 && fresh.Players[0].Health == 100 && fresh.Bullets.Count == 0, "Sessions do not share global state");

var shotgun = new GameSession();
shotgun.Players[0].Weapon = WeaponKind.Shotgun;
shotgun.Players[0].WeaponTime = 1;
var fire = new Dictionary<int, PlayerInput> { [shotgun.Players[0].Id] = new(Vector2.Zero, Vector2.UnitX, true) };
shotgun.Update(dt, fire);
Check(shotgun.Bullets.Count == 5, "Shotgun fires five pellets");
shotgun.Update(dt, fire);
Check(shotgun.Bullets.Count == 5, "Fire cooldown prevents shots every tick");
for (int i = 0; i < 100; i++) shotgun.Update(dt, empty);
Check(shotgun.Players[0].Weapon == WeaponKind.Pistol && shotgun.Bullets.Count == 0, "Temporary weapon and bullets expire");

// Exercise both pickup effects through the actual collection path.
foreach (PickupKind kind in Enum.GetValues<PickupKind>())
{
    bool collected = false;
    for (int seed = 0; seed < 100 && !collected; seed++)
    {
        var drops = new GameSession(seed: seed, mode: new TestMode());
        drops.Update(dt, empty);
        var p = drops.Players[0];
        p.Health = 40;
        drops.Zombies[0].Position = p.Position + new Vector2(45, 0);
        drops.Zombies[0].Health = 1;
        drops.Update(0.1f, new Dictionary<int, PlayerInput> { [p.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
        var pickup = drops.Pickups.FirstOrDefault(x => x.Kind == kind);
        if (pickup is null) continue;
        p.Position = pickup.Position;
        drops.Update(dt, empty);
        Check(drops.Pickups.Count == 0 && (kind == PickupKind.Health ? p.Health == 75 : p.Weapon == WeaponKind.Shotgun), $"{kind} pickup applies and is consumed");
        collected = true;
    }
    Check(collected, $"Seeded drops include {kind}");
}
var commands = new GameSession(2);
var cp = commands.Players[0];
var partner = commands.Players[1];
cp.PistolAmmo = 2;
Check(commands.EnqueueCommand(new ReloadCommand(cp.Id)) && !cp.IsReloading, "Enqueue defers execution");
commands.Update(0, empty);
Check(!cp.IsReloading, "Zero tick retains queued commands");
commands.Update(dt, empty);
Check(cp.IsReloading && !partner.IsReloading, "Reload targets only the requested player");
float reloadTime = cp.ReloadRemaining;
Check(!new ReloadCommand(cp.Id).Execute(commands) && cp.ReloadRemaining == reloadTime, "Repeated reload does not restart timer");
commands.Update(dt, new Dictionary<int, PlayerInput> { [cp.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(commands.Bullets.Count == 0, "Reload blocks held fire");
for (int i = 0; i < 80; i++) commands.Update(dt, empty);
Check(cp.PistolAmmo == 12 && !cp.IsReloading, "Reload completes and refills magazine");
Check(!new ReloadCommand(cp.Id).Execute(commands), "Full magazine cannot reload");
cp.PistolAmmo = 1;
commands.Update(dt, new Dictionary<int, PlayerInput> { [cp.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(cp.PistolAmmo == 0, "Pistol consumes one round per shot");
for (int i = 0; i < 20; i++) commands.Update(dt, new Dictionary<int, PlayerInput> { [cp.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(cp.PistolAmmo == 0 && commands.Bullets.Count == 1, "Empty magazine cannot fire");
Check(!new SelectWeaponCommand(cp.Id, WeaponKind.Shotgun).Execute(commands), "Unowned shotgun selection rejected");
Check(!new SelectWeaponCommand(cp.Id, (WeaponKind)99).Execute(commands) &&
    !new ReloadCommand(999).Execute(commands), "Invalid weapon and unknown player rejected");
cp.WeaponTime = 15;
commands.EnqueueCommand(new ReloadCommand(cp.Id));
commands.EnqueueCommand(new SelectWeaponCommand(cp.Id, WeaponKind.Shotgun));
commands.Update(dt, empty);
Check(cp.Weapon == WeaponKind.Shotgun && !cp.IsReloading && cp.PistolAmmo == 0, "FIFO reload then switch cancels reload without granting ammo");
commands.Update(dt, new Dictionary<int, PlayerInput> { [cp.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(cp.ShotgunAmmo == 5, "Shotgun consumes one shell for all five pellets");
commands.EnqueueCommand(new SelectWeaponCommand(cp.Id, WeaponKind.Pistol));
commands.EnqueueCommand(new ReloadCommand(cp.Id));
commands.Update(dt, empty);
Check(cp.Weapon == WeaponKind.Pistol && cp.IsReloading && cp.ShotgunAmmo == 5, "FIFO switch then reload targets newly selected weapon and preserves other ammo");
new SelectWeaponCommand(cp.Id, WeaponKind.Shotgun).Execute(commands);
new ReloadCommand(cp.Id).Execute(commands);
cp.WeaponTime = dt / 2;
commands.Update(dt, empty);
Check(cp.Weapon == WeaponKind.Pistol && !cp.IsReloading && cp.PistolAmmo == 0, "Shotgun expiry cancels reload without refilling pistol");
cp.Health = 0;
Check(!new ReloadCommand(cp.Id).Execute(commands) &&
    !new SelectWeaponCommand(cp.Id, WeaponKind.Shotgun).Execute(commands), "Dead players cannot execute actions");
Check(!combat.EnqueueCommand(new ReloadCommand(shooter.Id)) &&
    !new ReloadCommand(shooter.Id).Execute(combat), "Game over rejects queued and direct actions");
var capacity = new GameSession();
for (int i = 0; i < 64; i++) capacity.EnqueueCommand(new ReloadCommand(999));
Check(!capacity.EnqueueCommand(new ReloadCommand(999)), "Command queue is bounded");
capacity.Update(dt, empty);
Check(capacity.EnqueueCommand(new ReloadCommand(999)), "Invalid commands drain without blocking the queue");
// Quantitative pattern requirements and regression checks.
var instances = new System.Collections.Concurrent.ConcurrentBag<HighScores>();
Parallel.For(0, 10000, i => { instances.Add(HighScores.Instance); HighScores.Instance.Submit(i); });
Check(instances.All(i => ReferenceEquals(i, HighScores.Instance)) && HighScores.Instance.Best == 9999,
    "Singleton construction and concurrent maximum updates are thread safe");
var factory = new EntityFactory();
Check(factory.CreateZombie(Vector2.Zero, ZombieKind.Walker, 1) is Walker &&
    factory.CreateZombie(Vector2.Zero, ZombieKind.Runner, 1) is Runner &&
    factory.CreateZombie(Vector2.Zero, ZombieKind.Brute, 1) is Brute,
    "Factory Method produces three concrete product classes");
// Both families must supply all three products through the existing spawn pipeline.
IZombieFamilyFactory standardFamily = new StandardZombieFactory();
IZombieFamilyFactory armoredFamily = new ArmoredZombieFactory();
var recipe = new ZombieDirector(new ZombieBuilder());
Check(standardFamily.CreateWalker(1, Vector2.Zero, recipe.Construct(ZombieKind.Walker)) is Walker &&
    standardFamily.CreateRunner(2, Vector2.Zero, recipe.Construct(ZombieKind.Runner)) is Runner &&
    standardFamily.CreateBrute(3, Vector2.Zero, recipe.Construct(ZombieKind.Brute)) is Brute &&
    armoredFamily.CreateWalker(1, Vector2.Zero, recipe.Construct(ZombieKind.Walker)) is ArmoredWalker &&
    armoredFamily.CreateRunner(2, Vector2.Zero, recipe.Construct(ZombieKind.Runner)) is ArmoredRunner &&
    armoredFamily.CreateBrute(3, Vector2.Zero, recipe.Construct(ZombieKind.Brute)) is ArmoredBrute,
    "Abstract Factory supplies two complete families of three product types");
var armoredEntities = new EntityFactory(armoredFamily);
foreach (var kind in Enum.GetValues<ZombieKind>())
{
    var regular = factory.CreateZombie(Vector2.One, kind, 3);
    var armored = armoredEntities.CreateZombie(Vector2.One, kind, 3);
    Check(armored.Kind == regular.Kind && armored.Health == regular.Health + 30 &&
        armored.Speed == regular.Speed && armored.Radius == regular.Radius &&
        armored.Attack.Damage == regular.Attack.Damage && armored.XpReward == regular.XpReward,
        $"{kind} family selection preserves Builder recipes and Factory Method wave scaling");
    armored.Attack.Damage = 999;
    var next = armoredEntities.CreateZombie(Vector2.Zero, kind, 1);
    Check(next.Health == recipe.Construct(kind).Health + 30 && next.Attack.Damage == regular.Attack.Damage,
        $"{kind} armored spawn preserves Prototype isolation");
    var armoredSession = new GameSession(mode: new TestMode(kind), family: armoredFamily);
    armoredSession.Update(dt, empty);
    Check(armoredSession.Zombies.Single().GetType() == armored.GetType(),
        $"Session uses the selected family for {kind}");
    var armoredReplica = new GameSession();
    armoredReplica.ApplySnapshot(armoredSession.CaptureSnapshot());
    Check(armoredReplica.Zombies.Single().Health == armoredSession.Zombies.Single().Health &&
        armoredReplica.Zombies.Single().Kind == kind, $"{kind} family combat data survives snapshots");
}
var scaled = new RunnerCreator().Spawn(1, Vector2.Zero, new ZombieDirector(new ZombieBuilder()).Construct(ZombieKind.Runner), 3);
Check(scaled is Runner && scaled.Health == 45 && scaled.Speed == 129,
    "Factory Method operation scales the archetype and lets the subclass pick the product");
Check(new IGameMode[] { new NormalMode(), new HordeMode(), new BruteMode() }
    .Select(m => m.GetType()).Distinct().Count() == 3 &&
    Enum.GetValues<GamePreset>().SequenceEqual(new[] { GamePreset.Normal, GamePreset.Horde, GamePreset.Brute }),
    "Three strategies and selectable presets");
Check(new HordeMode().EnemyCount(1, 1) > new NormalMode().EnemyCount(1, 1) &&
    new BruteMode().ChooseZombie(1, new Random(1)) == ZombieKind.Brute, "Additional strategies change gameplay");
// Exercise the shared desktop/server selection through actual wave spawning.
foreach (var preset in Enum.GetValues<GamePreset>())
{
    var game = GameFacade.CreatePreset(preset);
    var expected = preset switch
    {
        GamePreset.Normal => (Count: 7, Health: 60, Kind: ZombieKind.Walker),
        GamePreset.Horde => (Count: 15, Health: 60, Kind: ZombieKind.Walker),
        _ => (Count: 3, Health: 150, Kind: ZombieKind.Brute)
    };
    for (int i = 0; i < 60 && game.Session.Wave == 0; i++) game.Tick(0.1f);
    Check(game.Session.Wave == 1 && game.Session.EnemiesRemaining == expected.Count &&
        game.Session.Zombies[0].Kind == expected.Kind && game.Session.Zombies[0].Health == expected.Health,
        $"{preset} preset selects matching wave rules");
}
bool invalidBuild = false;
try { new ZombieBuilder().Reset().WithHealth(60).WithSpeed(float.NaN).WithRadius(14).WithAttack(10, 1).Build(); }
catch (InvalidOperationException) { invalidBuild = true; }
Check(invalidBuild, "Builder rejects non-finite properties");
var reused = new ZombieBuilder();
reused.WithHealth(1).WithSpeed(float.NaN);
var director = new ZombieDirector(reused);
Check(director.Construct(ZombieKind.Walker).Health == 60 && director.Construct(ZombieKind.Brute).Health == 150,
    "Director resets the builder before each recipe");
var original = new ZombieDirector(new ZombieBuilder()).Construct(ZombieKind.Walker);
var shallow = original.ShallowClone();
var deep = original.Clone();
Check(!ReferenceEquals(original, shallow) && ReferenceEquals(original.Attack, shallow.Attack) &&
    !ReferenceEquals(original.Attack, deep.Attack), "Prototype shallow shares and deep separates nested attack");
shallow.Attack.Damage = 77;
Check(original.Attack.Damage == 77 && deep.Attack.Damage == 10, "Nested mutation demonstrates clone distinction");
var spawned = factory.CreateZombie(Vector2.Zero, ZombieKind.Walker, 4);
spawned.Attack.Damage = 123;
var nextSpawn = factory.CreateZombie(Vector2.Zero, ZombieKind.Walker, 1);
Check(nextSpawn.Attack.Damage == 10 && nextSpawn.Health == 60 && nextSpawn.Speed == 70,
    "Factory clones templates before per-spawn mutation and wave scaling");
foreach (var kind in Enum.GetValues<ZombieKind>())
{
    var template = new ZombieDirector(new ZombieBuilder()).Construct(kind);
    var expected = kind switch
    {
        ZombieKind.Walker => (Health: 60, Speed: 70f, Damage: 10),
        ZombieKind.Runner => (Health: 35, Speed: 125f, Damage: 8),
        _ => (Health: 150, Speed: 48f, Damage: 20)
    };
    Check(template.Kind == kind && template.Health == expected.Health &&
        template.Speed == expected.Speed && template.Attack.Damage == expected.Damage,
        $"{kind} recipe preserves base combat statistics");
}
IWeapon decorated = new MagazineSizeBonus(new FireRateBonus(new DamageBonus(WeaponStats.Pistol.ToWeapon(), 5), 0.5f), 2);
Check(decorated.Damage == 40 && Math.Abs(decorated.FireCooldown - 0.09f) < 0.0001f &&
    decorated.MagazineSize == 14, "Three decoration levels compose independently");
// Shared immutable defaults must remain unchanged when one player's weapon is decorated.
var armedPlayer = new Player(100, new Vector2(300, 300)) { PistolGear = decorated };
var shotFactory = new EntityFactory();
var weaponBullets = new List<Bullet>();
Check(decorated.Shoot(armedPlayer, shotFactory, weaponBullets) &&
    weaponBullets.Count == 1 && weaponBullets[0].Damage == 40 &&
    armedPlayer.PistolAmmo == 11 && Math.Abs(armedPlayer.FireCooldown - 0.09f) < 0.0001f,
    "Weapon Shoot uses the outer decorator's damage and cooldown and consumes one round");
long shotVersion = armedPlayer.ActionVersion;
Check(!decorated.Shoot(armedPlayer, shotFactory, weaponBullets) &&
    armedPlayer.PistolAmmo == 11 && weaponBullets.Count == 1 && armedPlayer.ActionVersion == shotVersion,
    "Rejected weapon shot leaves ammunition, bullets and undo version unchanged");
Check(decorated.Reload(armedPlayer) && !decorated.Reload(armedPlayer),
    "Weapon starts reload once");
armedPlayer.FireCooldown = 0;
Check(!decorated.Shoot(armedPlayer, shotFactory, weaponBullets), "Weapon blocks shots while reloading");
Check(!decorated.AdvanceReload(armedPlayer, 0.1f) && armedPlayer.PistolAmmo == 11,
    "Partial reload grants no ammunition");
Check(decorated.AdvanceReload(armedPlayer, decorated.ReloadTime) &&
    armedPlayer.PistolAmmo == 14 && !decorated.Reload(armedPlayer),
    "Weapon reload fills the decorated magazine and rejects a full magazine");
Check(!armedPlayer.ShotgunGear.Shoot(armedPlayer, shotFactory, weaponBullets) &&
    !armedPlayer.ShotgunGear.Reload(armedPlayer), "Inactive weapon cannot shoot or reload");
armedPlayer.PistolAmmo = 0;
Check(!decorated.Shoot(armedPlayer, shotFactory, weaponBullets), "Empty weapon cannot shoot");
armedPlayer.PistolAmmo = 1;
armedPlayer.Health = 0;
Check(!decorated.Shoot(armedPlayer, shotFactory, weaponBullets) && !decorated.Reload(armedPlayer),
    "Dead player cannot use weapon operations");
IWeapon chainedWeapon = new DamageBonus(new MagazineSizeBonus(new FireRateBonus(
    new DamageBonus(WeaponStats.Pistol.ToWeapon(), 5), 0.5f), 2), 7);
var chainPlayer = new Player(101, Vector2.Zero) { PistolGear = chainedWeapon };
var chainBullets = new List<Bullet>();
Check(chainedWeapon.Shoot(chainPlayer, shotFactory, chainBullets) && chainBullets.Single().Damage == 47 &&
    chainPlayer.PistolAmmo == 11 && Math.Abs(chainPlayer.FireCooldown - 0.09f) < 0.0001f,
    "Shoot applies all stacked decorator bonuses exactly once");
Check(chainedWeapon.Reload(chainPlayer) && chainedWeapon.AdvanceReload(chainPlayer, chainedWeapon.ReloadTime) &&
    chainPlayer.PistolAmmo == 14, "Reload fills the decorated magazine");
var unequippedWeapon = WeaponStats.Pistol.ToWeapon();
Check(!unequippedWeapon.Shoot(chainPlayer, shotFactory, chainBullets) && !unequippedWeapon.Reload(chainPlayer), "Unequipped weapons cannot change game state");
var weaponSession = new GameSession(2);
weaponSession.Players[0].PistolGear = decorated;
Check(weaponSession.Players[1].PistolGear.Damage == 35 && WeaponStats.Pistol.Damage == 35 &&
    WeaponStats.Pistol.MagazineSize == 12 && WeaponStats.Shotgun.Damage == 25,
    "Decorating one player leaves shared weapon defaults and the other player unchanged");
var weaponJson = System.Text.Json.JsonSerializer.Serialize(weaponSession.CaptureSnapshot());
var weaponReplica = new GameSession(2);
weaponReplica.ApplySnapshot(System.Text.Json.JsonSerializer.Deserialize<SessionSnapshot>(weaponJson)!);
Check(WeaponStats.From(weaponReplica.Players[0].PistolGear) == WeaponStats.From(decorated) &&
    WeaponStats.From(weaponReplica.Players[1].PistolGear) == WeaponStats.Pistol &&
    WeaponStats.From(weaponReplica.Players[0].ShotgunGear) == WeaponStats.Shotgun,
    "Weapon stats preserve all base and decorated properties across the JSON snapshot boundary");
weaponSession.Update(dt, weaponSession.Players.ToDictionary(p => p.Id,
    p => new PlayerInput(Vector2.Zero, Vector2.UnitX, true)));
Check(weaponSession.Bullets.Count == 2 &&
    weaponSession.Bullets.Single(b => b.OwnerId == weaponSession.Players[0].Id).Damage == 40 &&
    weaponSession.Bullets.Single(b => b.OwnerId == weaponSession.Players[1].Id).Damage == 35 &&
    weaponSession.Players.All(p => p.PistolAmmo == 11),
    "Session routes each co-op player's weapon to the correct owner and bullet collection");
var replacedPlayer = weaponSession.Players[0];
replacedPlayer.PistolGear = new DamageBonus(replacedPlayer.PistolGear, 5);
replacedPlayer.FireCooldown = 0;
weaponSession.Update(dt, new Dictionary<int, PlayerInput>
    { [replacedPlayer.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(weaponSession.Bullets.Last(b => b.OwnerId == replacedPlayer.Id).Damage == 45 &&
    replacedPlayer.PistolAmmo == 10,
    "New decorator layers affect the next shot without rebinding");
Check(events.Count(e => e.Name == "WaveCleared") == 1, "WaveCleared is published exactly once");
Check(shooter.PistolGear.MagazineSize == 13 && shooter.PistolGear.Damage == 40,
    "Wave completion applies three actual weapon decorators");
var firstReceiver = new GameSession();
var otherReceiver = new GameSession();
firstReceiver.Players[0].PistolAmmo = 2;
otherReceiver.Players[0].PistolAmmo = 2;
var scopedReload = new ReloadCommand(firstReceiver.Players[0].Id);
Check(scopedReload.Execute(firstReceiver) && !scopedReload.Execute(otherReceiver),
    "An executed command cannot execute twice against a different session");
Check(!scopedReload.Undo(otherReceiver) && firstReceiver.Players[0].IsReloading &&
    !otherReceiver.Players[0].IsReloading && scopedReload.Undo(firstReceiver),
    "Undo rejects a different session even when player IDs and action versions match");
var subjectEvents = new List<GameEvent>();
IGameSubject contractSubject = new GameSession();
contractSubject.Attach(new RecordingObserver(subjectEvents));
contractSubject.Notify(new GameEvent("ContractProbe"));
Check(subjectEvents.Count == 1 && subjectEvents[0].Name == "ContractProbe",
    "IGameSubject exposes Notify and dispatches events to observers");
var delegatedCalls = new List<string>();
IWeapon delegated = new MagazineSizeBonus(new DamageBonus(
    new RecordingWeapon(WeaponStats.Pistol.ToWeapon(), delegatedCalls), 9), 3);
var delegatedPlayer = new Player(303, Vector2.Zero) { PistolGear = delegated };
var delegatedBullets = new List<Bullet>();
Check(delegated.Shoot(delegatedPlayer, new EntityFactory(), delegatedBullets) &&
    delegatedBullets.Single().Damage == 44 && delegated.Reload(delegatedPlayer) &&
    delegated.AdvanceReload(delegatedPlayer, delegated.ReloadTime) && delegatedPlayer.PistolAmmo == 15 &&
    delegatedCalls.SequenceEqual(new[] { "Shoot", "Reload", "AdvanceReload" }),
    "All weapon operations traverse inner wrappers and preserve outer bonuses");
var undo = new GameSession();
var up = undo.Players[0];
up.PistolAmmo = 2;
undo.EnqueueCommand(new ReloadCommand(up.Id));
undo.Update(dt, empty);
Check(undo.UndoLast(up.Id) && !up.IsReloading && up.PistolAmmo == 2, "Undo reload restores state without giving ammo");
Check(!undo.UndoLast(up.Id), "Undo is consumed once");
up.WeaponTime = 15;
undo.EnqueueCommand(new SelectWeaponCommand(up.Id, WeaponKind.Shotgun));
undo.Update(dt, empty);
undo.EnqueueCommand(new UndoCommand(up.Id));
undo.Update(dt, empty);
Check(up.Weapon == WeaponKind.Pistol, "Queued undo restores previous weapon");
undo.EnqueueCommand(new ReloadCommand(up.Id));
undo.Update(dt, empty);
for (int i = 0; i < 80; i++) undo.Update(dt, empty);
Check(!undo.UndoLast(up.Id) && up.PistolAmmo == 12, "Completed reload cannot be undone");
undo.EnqueueCommand(new SelectWeaponCommand(up.Id, WeaponKind.Shotgun));
undo.Update(dt, new Dictionary<int, PlayerInput> { [up.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(!undo.UndoLast(up.Id), "Undo rejected after firing changes state");
var textOutput = new List<string>();
INotificationOutput output = new RecordingOutput(textOutput);
new WaveNotification(output).Show(new("WaveStarted", Value: 3));
new PickupNotification(output).Show(new("PickupCollected", Value: (int)PickupKind.Health));
Check(textOutput.SequenceEqual(new[] { "WAVE 3", "HEALTH +35" }), "Both Bridge abstractions format notifications through the output contract");
var oldOut = Console.Out;
using (var capture = new StringWriter())
{
    Console.SetOut(capture);
    try
    {
        await using var outputServer = new GameServer(0);
        new WaveNotification(outputServer).Show(new("WaveStarted", Value: 3));
        new PickupNotification(outputServer).Show(new("PickupCollected", Value: (int)PickupKind.Health));
    }
    finally { Console.SetOut(oldOut); }
    Check(capture.ToString().Contains("WAVE 3") && capture.ToString().Contains("HEALTH +35"),
        "Server host is the console Bridge implementation for both abstractions");
}
var facade = new GameFacade(mode: new TestMode());
facade.SetInput(facade.Session.Players[0].Id, new(Vector2.UnitX, Vector2.UnitX, true));
facade.Tick(dt);
Check(facade.Session.Players[0].Position.X > 640 && facade.Session.Bullets.Count == 1,
    "Facade coordinates input, commands and simulation");
var replica = new GameSession();
var remoteEvents = new List<GameEvent>();
replica.Attach(new RecordingObserver(remoteEvents));
var snapshot = facade.Snapshot();
replica.ApplySnapshot(snapshot);
replica.ApplySnapshot(snapshot);
Check(replica.Wave == facade.Session.Wave && replica.Players[0].Position == facade.Session.Players[0].Position &&
    remoteEvents.Count == snapshot.Events.Length, "Snapshot reproduces state and deduplicates Observer events");
var detached = new List<GameEvent>();
var detachedObserver = new RecordingObserver(detached);
var subject = new GameSession(mode: new TestMode());
subject.Attach(detachedObserver);
subject.Detach(detachedObserver);
subject.Update(dt, empty);
Check(subject.Wave == 1 && detached.Count == 0, "Detached observer receives no notifications");

var pelletSession = new GameSession();
var pelletPlayer = pelletSession.Players[0];
pelletPlayer.PistolGear = new Weapon(WeaponKind.Pistol, 20, 0.2f, 3, 12, 1.2f);
pelletSession.Update(dt, new Dictionary<int, PlayerInput> { [pelletPlayer.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(pelletSession.Bullets.Count == 3, "Fire respects arbitrary weapon pellet count");
foreach (var kind in new[] { ZombieKind.Runner, ZombieKind.Brute })
{
    var rewards = new GameSession(mode: new TestMode(kind));
    rewards.Update(dt, empty);
    rewards.Zombies[0].Position = rewards.Players[0].Position + new Vector2(45, 0);
    rewards.Zombies[0].Health = 1;
    int expected = rewards.Zombies[0].XpReward;
    rewards.Update(0.1f, new Dictionary<int, PlayerInput> { [rewards.Players[0].Id] = new(Vector2.Zero, Vector2.UnitX, true) });
    Check(rewards.Score == expected, $"{kind} score uses archetype reward");
}
facade.Session.Players[0].PistolAmmo = 1;
facade.Queue(new ReloadCommand(facade.Session.Players[0].Id));
facade.ClearInputs();
facade.Tick(dt);
Check(!facade.Session.Players[0].IsReloading, "Disconnect cleanup discards queued commands");

// Actual loopback integration: two independently connected clients and one authority.
async Task Until(Func<bool> condition, string message)
{
    var deadline = DateTime.UtcNow.AddSeconds(5);
    while (!condition() && DateTime.UtcNow < deadline) await Task.Delay(20);
    Check(condition(), message);
}
await using (var server = new GameServer(0))
{
    server.Start();
    using var c1 = await NetworkGameClient.ConnectAsync("127.0.0.1", server.Port);
    await Task.Delay(100);
    Check(c1.Latest.Snapshot.Wave == 0 && c1.Latest.Snapshot.ConnectedPlayers == 1, "Server waits for second client");
    var c2 = await NetworkGameClient.ConnectAsync("127.0.0.1", server.Port);
    try
    {
        await Until(() => c1.Latest.Snapshot.ConnectedPlayers == 2, "Both clients share one match");
        Check(c1.PlayerId != c2.PlayerId, "Server assigns distinct player identities");
        using (var extra = new System.Net.Sockets.TcpClient())
        {
            await extra.ConnectAsync("127.0.0.1", server.Port);
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            bool rejected = false;
            try { rejected = await extra.GetStream().ReadAsync(new byte[1], limit.Token) == 0; }
            catch (IOException) { rejected = true; }
            Check(rejected, "Third connection is rejected");
        }
        c2.Queue(NetworkAction.Shotgun);
        await Until(() => c2.Latest.Snapshot.Events.Any(e => e.Event.EntityId == c2.PlayerId &&
            ConsoleInterpreter.Describe(e.Event) == "SHOTGUN UNAVAILABLE / ENTER WEAPON SHOTGUN TO GET ONE"),
            "Online player receives the server's actual weapon refusal");
        c2.Queue(NetworkAction.GrantShotgun);
        c2.Queue(NetworkAction.ToggleGodMode);
        await Until(() => c1.Latest.Snapshot.Players.Any(p => p.Id == c2.PlayerId && p.GodMode &&
            p.HasPermanentShotgun && p.Weapon == WeaponKind.Shotgun && p.ShotgunAmmo == p.Shotgun.MagazineSize),
            "Server grants shotgun and god mode to the issuing player's slot");
        var cheatReplica = new GameSession();
        cheatReplica.ApplySnapshot(c1.Latest.Snapshot);
        Check(cheatReplica.Players.Single(p => p.Id == c2.PlayerId).GodMode &&
            cheatReplica.Players.Single(p => p.Id == c2.PlayerId).HasPermanentShotgun &&
            !cheatReplica.Players.Single(p => p.Id == c1.PlayerId).GodMode &&
            !cheatReplica.Players.Single(p => p.Id == c1.PlayerId).HasShotgun,
            "Rendering replicas preserve each player's console effects independently");
        float initial = c1.Latest.Snapshot.Players[0].X;
        c1.SetInput(new(Vector2.UnitX, Vector2.UnitX, true));
        await Until(() => c2.Latest.Snapshot.Players[0].X > initial + 10, "Remote client observes authoritative movement");
        c1.SetInput(default);
        await Until(() => c1.Latest.Snapshot.Players[0].PistolAmmo < 12, "Server handles held fire");
        Check(c2.Latest.Snapshot.Players[1].X == 690 && c2.Latest.Snapshot.Players[1].PistolAmmo == 12,
            "Input affects only connection-owned player");
        c1.Queue(NetworkAction.Reload);
        await Until(() => c2.Latest.Snapshot.Players[0].ReloadRemaining > 0, "Discrete reload travels through network");
        c1.Queue(NetworkAction.Undo);
        await Until(() => c2.Latest.Snapshot.Players[0].ReloadRemaining == 0 &&
            c2.Latest.Snapshot.Players[0].PistolAmmo < 12, "Network undo cancels reload without ammo gain");
    }
    finally { c2.Dispose(); }
    await Until(() => c1.Latest.Snapshot.ConnectedPlayers == 1, "Disconnect returns match to waiting state");
    var pausedTime = c1.Latest.Snapshot.Intermission;
    await Task.Delay(100);
    Check(c1.Latest.Snapshot.Intermission == pausedTime, "Missing player pauses server simulation");
    using (var reconnected = await NetworkGameClient.ConnectAsync("127.0.0.1", server.Port))
    {
        Check(reconnected.PlayerId != c1.PlayerId, "Reconnect claims vacant player slot");
        await Until(() => c1.Latest.Snapshot.ConnectedPlayers == 2, "Reconnected slot is visible to remaining client");
    }
    await Until(() => c1.Latest.Snapshot.ConnectedPlayers == 1, "Reconnected client disconnects cleanly");
    using var malformed = new System.Net.Sockets.TcpClient();
    await malformed.ConnectAsync("127.0.0.1", server.Port);
    using var badLimit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
    await WireProtocol.ReadAsync<ServerFrame>(malformed.GetStream(), badLimit.Token);
    await WireProtocol.WriteAsync(malformed.GetStream(), new ClientFrame(0, 0, 1, 0, false,
        new[] { (NetworkAction)999 }), badLimit.Token);
    bool invalidRejected = false;
    try { invalidRejected = await malformed.GetStream().ReadAsync(new byte[1], badLimit.Token) == 0; }
    catch (IOException) { invalidRejected = true; }
    Check(invalidRejected && c1.Error is null, "Malformed action disconnects only offending client");
}

const int cloneIterations = 100000;
static (double Milliseconds, long Bytes) MeasureClones(ZombieArchetype template, bool deepCopy, int count)
{
    var watch = System.Diagnostics.Stopwatch.StartNew();
    long before = GC.GetAllocatedBytesForCurrentThread();
    ZombieArchetype? last = null;
    for (int i = 0; i < count; i++) last = deepCopy ? template.Clone() : template.ShallowClone();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    watch.Stop();
    GC.KeepAlive(last);
    return (watch.Elapsed.TotalMilliseconds, bytes);
}
var shallowCost = MeasureClones(original, false, cloneIterations);
var deepCost = MeasureClones(original, true, cloneIterations);
Console.WriteLine($"PROTOTYPE COST ({cloneIterations} copies; illustrative, not a benchmark)");
Console.WriteLine($"shallow: {shallowCost.Milliseconds:F3} ms, {shallowCost.Bytes} bytes");
Console.WriteLine($"deep: {deepCost.Milliseconds:F3} ms, {deepCost.Bytes} bytes");
Check(deepCost.Bytes > shallowCost.Bytes, "Deep clone allocates an independent nested object");

// Address samples are diagnostic values only, valid inside a no-GC region.
// They are not hashes or persistent identities and are never dereferenced.
if (GC.TryStartNoGCRegion(16 * 1024 * 1024))
{
    try
    {
        static string Address(object value) => "0x" + System.Runtime.CompilerServices.Unsafe.As<object, nuint>(ref value).ToString("X");
        Console.WriteLine("PROTOTYPE ADDRESS REPORT (one process, GC suspended)");
        Console.WriteLine($"original={Address(original)} attack={Address(original.Attack)} damage={original.Attack.Damage}");
        Console.WriteLine($"shallow ={Address(shallow)} attack={Address(shallow.Attack)} damage={shallow.Attack.Damage}");
        Console.WriteLine($"deep    ={Address(deep)} attack={Address(deep.Attack)} damage={deep.Attack.Damage}");
        GC.KeepAlive(original); GC.KeepAlive(shallow); GC.KeepAlive(deep);
    }
    finally { GC.EndNoGCRegion(); }
}
else throw new Exception("Could not suspend GC for address demonstration.");
// Template Method: Collect() keeps the sequence; subclasses vary Apply and the hooks.
var healer = new Player(900, Vector2.Zero);
PickupEffect healthEffect = new HealthPickupEffect();
PickupEffect shotgunEffect = new ShotgunPickupEffect();
Check(!healthEffect.Collect(healer) && healer.ActionVersion == 0, "Template hook skips health pickup at full health");
healer.Health = 80;
Check(healthEffect.Collect(healer) && healer.Health == 100 && healer.ActionVersion == 1, "Template applies health step and invariant version step");
healer.ReloadRemaining = 1;
Check(shotgunEffect.Collect(healer) && !healer.IsReloading && healer.Weapon == WeaponKind.Shotgun &&
    healer.WeaponTime == 15 && healer.ShotgunAmmo == healer.ShotgunGear.MagazineSize, "Template hook interrupts reload for shotgun pickup");
healer.Health = 0;
Check(!shotgunEffect.Collect(healer), "Template rejects pickups for dead players");

// Composite + Iterator: a nested team is traversed and controlled like a single player.
var alpha = new Player(901, Vector2.Zero);
var bravo = new Player(902, Vector2.Zero);
var charlie = new Player(903, Vector2.Zero);
var squad = new Team();
squad.Add(bravo);
squad.Add(charlie);
var root = new Team();
root.Add(alpha);
root.Add(squad);
root.Add(new Team());
var order = new List<int>();
var iterator = root.CreateIterator();
for (iterator.First(); !iterator.IsDone(); iterator.Next()) order.Add(iterator.CurrentItem().Id);
Check(order.SequenceEqual([901, 902, 903]), "Iterator walks nested composite leaves depth-first");
Check(iterator.IsDone() && Throws(() => iterator.CurrentItem()) && Throws(iterator.Next), "Finished iterator rejects CurrentItem and Next");
iterator.First();
Check(!iterator.IsDone() && iterator.CurrentItem() == alpha, "First restarts the iteration");
Check(new Team().CreateIterator().IsDone(), "Empty aggregate iterator is done immediately");
alpha.Health = 0;
bravo.Health = 0;
Check(root.IsAlive && squad.IsAlive, "Composite is alive while any leaf is alive");
root.UpgradeWeapons();
Check(alpha.PistolGear is Weapon && charlie.PistolGear.Damage == 40 && charlie.ShotgunGear.MagazineSize == 7,
    "Composite forwards upgrades only to surviving leaves");
root.Revive(new Vector2(10, 20));
Check(alpha.Health == 50 && bravo.Health == 50 && charlie.Health == 100 && alpha.Position == new Vector2(10, 20),
    "Composite revives fallen leaves only");
charlie.Health = 0;
alpha.Health = bravo.Health = 0;
Check(!root.IsAlive, "Composite is dead when every leaf is dead");
ITeamComponent leaf = alpha;
Check(Throws(() => leaf.Add(bravo)) && Throws(() => leaf.Remove(bravo)) && Throws(() => leaf.GetChild(0)) && leaf.ChildCount == 0,
    "Leaf uses component defaults for child management");
Check(Throws(() => squad.Add(root)) && Throws(() => root.Add(root)), "Composite rejects cycles");
squad.Remove(charlie);
Check(squad.ChildCount == 1 && squad.GetChild(0) == bravo, "Composite removes children");

var consoleGame = new GameFacade(players: 2);
var consolePlayer = consoleGame.Session.Players[1];
var consoleEvents = new List<GameEvent>();
consoleGame.Session.Attach(new RecordingObserver(consoleEvents));
consolePlayer.PistolAmmo = 3;
consolePlayer.WeaponTime = 10;
consolePlayer.Weapon = WeaponKind.Shotgun;
Check(ConsoleInterpreter.Execute(" WEAPON pistol  Then reload ", consolePlayer.Id, consoleGame.Queue) == string.Empty,
    "Console parses a case-insensitive sequence for the supplied player");
consoleGame.Tick(dt);
Check(consolePlayer.Weapon == WeaponKind.Pistol && consolePlayer.IsReloading && !consoleGame.Session.Players[0].IsReloading,
    "Interpreted commands run in order on the selected player through the normal tick");
ConsoleInterpreter.Execute("undo then weapon shotgun", consolePlayer.Id, consoleGame.Queue);
consoleGame.Tick(dt);
Check(!consolePlayer.IsReloading && consolePlayer.Weapon == WeaponKind.Shotgun, "Console undo and shotgun selection reach the dispatcher");
Check(consoleEvents.Select(ConsoleInterpreter.Describe).SequenceEqual(
    ["PISTOL EQUIPPED", "RELOAD STARTED", "LAST ACTION UNDONE", "SHOTGUN GRANTED / FULL MAGAZINE"]),
    "Console receives the actual outcomes of both compound commands in execution order");
consoleEvents.Clear();
int firstPlayerId = consoleGame.Session.Players[0].Id;
ConsoleInterpreter.Execute("reload then weapon pistol then weapon shotgun then undo", firstPlayerId, consoleGame.Queue);
consoleGame.Tick(dt);
Check(consoleEvents.All(e => e.EntityId == firstPlayerId) && consoleEvents.Select(ConsoleInterpreter.Describe).SequenceEqual(
    ["RELOAD / MAGAZINE ALREADY FULL", "PISTOL ALREADY EQUIPPED", "SHOTGUN GRANTED / FULL MAGAZINE", "UNDO / NO REVERSIBLE ACTION"]),
    "Console reports shotgun grant and other action outcomes for the correct player");
foreach (var invalid in new[] { "", "reload then", "reload then weapon rifle", "god", "god mode then god mod", "undo reload", "then reload", new string('a', 97) })
    ConsoleInterpreter.Execute(invalid, consolePlayer.Id, _ => throw new Exception($"Invalid console input queued an action: {invalid}"));
int submissions = 0;
Check(ConsoleInterpreter.Execute("reload then undo then reload", consolePlayer.Id, _ => ++submissions < 2)
    == "SUBMITTED 1 / COMMAND QUEUE UNAVAILABLE" && submissions == 2, "Console reports partial acceptance and stops at the refused action");

var contactGame = new GameSession(2, mode: new TestMode());
contactGame.Update(dt, empty);
var attacker = contactGame.Zombies.Single();
attacker.Position = contactGame.Players[0].Position;
foreach (var target in contactGame.Players) target.Position = attacker.Position;
contactGame.Update(dt, empty);
contactGame.Update(dt, empty);
Check(contactGame.Players.All(p => p.Health == 100 - attacker.Attack.Damage),
    "Mediated contact damages each overlapping player once during the hurt cooldown");

var cheats = new GameSession(2, mode: new TestMode());
var protectedPlayer = cheats.Players[0];
var vulnerablePlayer = cheats.Players[1];
protectedPlayer.Health = 45;
protectedPlayer.PistolAmmo = 1;
protectedPlayer.ShotgunAmmo = 0;
ConsoleInterpreter.Execute("reload then weapon shotgun then GOD MODE", protectedPlayer.Id, cheats.EnqueueCommand);
cheats.Update(dt, empty);
Check(protectedPlayer.Weapon == WeaponKind.Shotgun && protectedPlayer.HasPermanentShotgun &&
    protectedPlayer.Ammo == protectedPlayer.ShotgunGear.MagazineSize && !protectedPlayer.IsReloading,
    "Console grants a loaded shotgun without a pickup and cancels an active reload");
var contact = cheats.Zombies.Single();
contact.Position = vulnerablePlayer.Position = protectedPlayer.Position;
cheats.Update(dt, empty);
Check(protectedPlayer.GodMode && protectedPlayer.Health == 45 && vulnerablePlayer.Health == 100 - contact.Attack.Damage,
    "God mode blocks contact damage only for the protected player");
ConsoleInterpreter.Execute("god mode", protectedPlayer.Id, cheats.EnqueueCommand);
cheats.Update(dt, empty);
Check(!protectedPlayer.GodMode && protectedPlayer.Health == 45 - contact.Attack.Damage,
    "Repeating god mode restores normal damage");
var loadout = new GameSession(mode: new TestMode(intermissionSeconds: 30));
var owner = loadout.Players[0];
ConsoleInterpreter.Execute("weapon shotgun then weapon pistol", owner.Id, loadout.EnqueueCommand);
loadout.Update(dt, empty);
for (int i = 0; i < 160; i++) loadout.Update(0.1f, empty);
Check(owner.Weapon == WeaponKind.Pistol && loadout.TrySelectWeapon(owner.Id, WeaponKind.Shotgun),
    "Console-granted shotgun can be re-equipped after the normal pickup duration");
loadout.Update(dt, new Dictionary<int, PlayerInput> { [owner.Id] = new(Vector2.Zero, Vector2.UnitX, true) });
Check(owner.Weapon == WeaponKind.Shotgun && loadout.Bullets.Count == owner.ShotgunGear.Pellets &&
    owner.ShotgunAmmo == owner.ShotgunGear.MagazineSize - 1, "Granted shotgun fires normally");

Console.WriteLine($"{passed} checks passed.");

// Flyweight tests
{
    var fwFactory = new EntityFactory();

    var z1 = fwFactory.CreateZombie(
        Vector2.Zero, ZombieKind.Walker, 1);

    var z2 = fwFactory.CreateZombie(
        Vector2.One, ZombieKind.Walker, 1);

    var z3 = fwFactory.CreateZombie(
        Vector2.Zero, ZombieKind.Walker, 2);

    var z4 = fwFactory.CreateZombie(
        Vector2.Zero, ZombieKind.Runner, 1);

    Check(
        ReferenceEquals(z1.Flyweight, z2.Flyweight),
        "Flyweight shares identical zombie properties"
    );

    Check(
        !ReferenceEquals(z1.Flyweight, z3.Flyweight),
        "Flyweight separates different wave speeds"
    );

    Check(
        !ReferenceEquals(z1.Flyweight, z4.Flyweight),
        "Flyweight separates different zombie types"
    );

    z1.Health -= 20;

    Check(
        z1.Health == 40 && z2.Health == 60,
        "Flyweight preserves independent health"
    );

    z1.Attack.Damage = 99;

    Check(
        z2.Attack.Damage == 10,
        "Flyweight preserves independent attack profiles"
    );

    Check(
        z1.Flyweight.Move(
            Vector2.Zero,
            Vector2.UnitX,
            1f
        ) == new Vector2(70, 0),
        "Flyweight movement uses extrinsic state"
    );
}

// State tests
{
    var stateSession = new GameSession();
    var stateInputs = new Dictionary<int, PlayerInput>();

    Check(
        stateSession.State == SessionState.Intermission,
        "State starts in Intermission"
    );

    stateSession.Pause();

    Check(
        stateSession.State == SessionState.Paused,
        "State transitions to Paused"
    );

    float remaining = stateSession.IntermissionRemaining;

    stateSession.Update(0.1f, stateInputs);

    Check(
        stateSession.IntermissionRemaining == remaining,
        "State pauses simulation"
    );

    stateSession.Resume();

    Check(
        stateSession.State == SessionState.Intermission,
        "State resumes Intermission"
    );

    for (int i = 0; i < 1000 &&
        stateSession.State == SessionState.Intermission; i++)
    {
        stateSession.Update(0.1f, stateInputs);
    }

    Check(
        stateSession.State == SessionState.Active,
        "State transitions to Active"
    );

    stateSession.Pause();

    Check(
        stateSession.State == SessionState.Paused,
        "State pauses Active wave"
    );

    stateSession.Resume();

    Check(
        stateSession.State == SessionState.Active,
        "State resumes Active wave"
    );

    stateSession.ChangeState(new GameOverState());
    stateSession.TogglePause();

    Check(
        stateSession.State == SessionState.GameOver,
        "State cannot pause GameOver"
    );
}

// Proxy tests
{
    // Security Proxy
    var securityFacade = new GameFacade();
    var securityPlayer = securityFacade.Session.Players[0];

    var guestProxy = new SecurityGameProxy(
        securityFacade, isAdmin: false);

    Check(
        !guestProxy.Queue(new ToggleGodModeCommand(securityPlayer.Id)),
        "Security Proxy blocks God Mode for guests"
    );

    Check(
        !guestProxy.Queue(new GrantShotgunCommand(securityPlayer.Id)),
        "Security Proxy blocks Shotgun for guests"
    );

    Check(
        guestProxy.Queue(new ReloadCommand(securityPlayer.Id)),
        "Security Proxy allows regular commands"
    );

    var adminProxy = new SecurityGameProxy(
        securityFacade, isAdmin: true);

    Check(
        adminProxy.Queue(new ToggleGodModeCommand(securityPlayer.Id)),
        "Security Proxy allows God Mode for admins"
    );

    Check(
        adminProxy.Queue(new GrantShotgunCommand(securityPlayer.Id)),
        "Security Proxy allows Shotgun for admins"
    );

    adminProxy.Tick(0.01f);

    Check(
        securityPlayer.GodMode && securityPlayer.HasShotgun,
        "Security Proxy executes authorized commands"
    );

    // Logging Proxy
    var proxyLogs = new List<string>();

    var loggingProxy = new LoggingGameProxy(
        new GameFacade(),
        proxyLogs.Add);

    int loggingPlayerId = loggingProxy.Session.Players[0].Id;

    loggingProxy.Queue(new ReloadCommand(loggingPlayerId));

    Check(
        proxyLogs.Count == 1 &&
        proxyLogs[0].Contains("ReloadCommand"),
        "Logging Proxy records commands"
    );

    loggingProxy.ClearInputs();

    Check(
        proxyLogs.Count == 2 &&
        proxyLogs[1].Contains("Inputs cleared"),
        "Logging Proxy records input clearing"
    );

    // Lazy Proxy
    int proxyCreationCount = 0;

    var lazyProxy = new LazyGameProxy(() =>
    {
        proxyCreationCount++;
        return new GameFacade();
    });

    Check(
        !lazyProxy.IsCreated && proxyCreationCount == 0,
        "Lazy Proxy delays object creation"
    );

    var lazySession = lazyProxy.Session;

    Check(
        lazyProxy.IsCreated && proxyCreationCount == 1,
        "Lazy Proxy creates object on first access"
    );

    Check(
        ReferenceEquals(lazySession, lazyProxy.Session) &&
        proxyCreationCount == 1,
        "Lazy Proxy reuses created object"
    );
}

static bool Throws(Action action)
{
    try { action(); return false; }
    catch (Exception) { return true; }
}

sealed class TestMode(ZombieKind kind = ZombieKind.Walker, float intermissionSeconds = 0) : IGameMode
{
    public float IntermissionSeconds => intermissionSeconds;
    public int EnemyCount(int wave, int playerCount) => 1;
    public float SpawnInterval(int wave) => 1;
    public ZombieKind ChooseZombie(int wave, Random random) => kind;
}

sealed class RecordingOutput(List<string> messages) : INotificationOutput
{
    public void Write(string text) => messages.Add(text);
}
sealed class RecordingObserver(List<GameEvent> events) : IGameObserver
{
    public void OnGameEvent(GameEvent message) => events.Add(message);
}

sealed class RecordingWeapon(IWeapon inner, List<string> calls) : WeaponDecorator(inner)
{
    public override bool Shoot(Player player, EntityFactory factory, ICollection<Bullet> bullets, WeaponStats? stats)
    {
        calls.Add("Shoot");
        return base.Shoot(player, factory, bullets, stats);
    }
    public override bool Reload(Player player, WeaponStats? stats)
    {
        calls.Add("Reload");
        return base.Reload(player, stats);
    }
    public override bool AdvanceReload(Player player, float dt, WeaponStats? stats)
    {
        calls.Add("AdvanceReload");
        return base.AdvanceReload(player, dt, stats);
    }
}

