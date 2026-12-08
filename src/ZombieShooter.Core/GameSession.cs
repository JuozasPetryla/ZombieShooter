using System.Numerics;
using ZombieShooter.Core.Commands;

namespace ZombieShooter.Core;

/// <summary>Device- and renderer-independent simulation. Call once per fixed tick on the authority.</summary>
public sealed partial class GameSession : IGameSubject
{
    public const float Width = 1280;
    public const float Height = 720;
    private readonly EntityFactory _factory;
    private readonly Random _random;
    private readonly IGameMode _mode;
    private readonly List<Player> _players = [];
    // Composite client: team-wide operations; the team is also the Iterator aggregate.
    private Team _team = new();
    // Template Method: one shared, stateless effect per pickup kind.
    private static readonly IReadOnlyDictionary<PickupKind, PickupEffect> PickupEffects =
        new Dictionary<PickupKind, PickupEffect>
        {
            [PickupKind.Health] = new HealthPickupEffect(),
            [PickupKind.Shotgun] = new ShotgunPickupEffect()
        };
    private readonly List<Zombie> _zombies = [];
    private readonly List<Bullet> _bullets = [];
    private readonly List<Pickup> _pickups = [];
    public CommandDispatcher Commands { get; }
    private float _spawnTimer;
    private int _remainingSpawns;

    public IReadOnlyList<Player> Players { get; }
    public IReadOnlyList<Zombie> Zombies { get; }
    public IReadOnlyList<Bullet> Bullets { get; }
    public IReadOnlyList<Pickup> Pickups { get; }
    private IGameState _state = new IntermissionState();

    public SessionState State => _state.Kind;

    internal void ChangeState(IGameState state)
    {
        _state = state;
    }
    public int Wave { get; private set; }
    public int Score { get; private set; }
    public int EnemiesRemaining => _remainingSpawns + _zombies.Count;
    public float IntermissionRemaining { get; private set; }
    // Observer: consumers subscribe for UI/audio; combat knows nothing about presentation.
    private readonly List<IGameObserver> _observers = [];
    public void Attach(IGameObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        if (!_observers.Contains(observer)) _observers.Add(observer);
    }
    public void Detach(IGameObserver observer) => _observers.Remove(observer);
    // A copy lets an observer detach itself while being notified.
    void IGameSubject.Notify(GameEvent message) => Notify(message);

    private void Notify(GameEvent message)
    {
        foreach (var observer in _observers.ToArray()) observer.OnGameEvent(message);
    }

    public GameSession(int playerCount = 1, int seed = 1, IGameMode? mode = null, IZombieFamilyFactory? family = null)
    {
        if (playerCount is < 1 or > 2) throw new ArgumentOutOfRangeException(nameof(playerCount));
        Commands = new CommandDispatcher(this);
        _factory = new EntityFactory(family);
        _mode = mode ?? new NormalMode();
        _random = new Random(seed);
        for (int i = 0; i < playerCount; i++)
            AddPlayer(_factory.CreatePlayer(new Vector2(Width / 2 + i * 50, Height / 2)));
        Players = _players.AsReadOnly();
        Zombies = _zombies.AsReadOnly();
        Bullets = _bullets.AsReadOnly();
        Pickups = _pickups.AsReadOnly();
        IntermissionRemaining = _mode.IntermissionSeconds;
    }

    /// <summary>Queue an intent for the next positive-duration tick, in arrival order.</summary>
    public bool EnqueueCommand(IGameCommand command) => Commands.Queue(command);

    internal bool RefuseAction(string reason, int playerId, int value = 0)
    {
        Notify(new(reason, playerId, value));
        return false;
    }

    // Receiver operations are also validated when commands are executed directly.
    public bool TryReload(int playerId)
    {
        var player = FindPlayer(playerId);
        if (State == SessionState.GameOver || State == SessionState.Paused || player is null || !player.IsAlive)
            return RefuseAction("PlayerUnavailable", playerId);
        if (!player.Gear.Reload(player))
        {
            string reason = player.IsReloading ? "AlreadyReloading"
                : player.Ammo >= player.MagazineSize ? "MagazineFull" : "ReloadUnavailable";
            return RefuseAction(reason, playerId);
        }
        Notify(new("ReloadStarted", player.Id));
        return true;
    }

    public bool TrySelectWeapon(int playerId, WeaponKind weapon)
    {
        var player = FindPlayer(playerId);
        if (State == SessionState.GameOver || State == SessionState.Paused || player is null || !player.IsAlive)
            return RefuseAction("PlayerUnavailable", playerId);
        if (!Enum.IsDefined(weapon)) return RefuseAction("UnknownWeapon", playerId);
        if (player.Weapon == weapon) return RefuseAction("AlreadyEquipped", playerId, (int)weapon);
        if (weapon == WeaponKind.Shotgun && !player.HasShotgun)
            return RefuseAction("ShotgunUnavailable", playerId);
        player.ReloadRemaining = 0;
        player.Weapon = weapon;
        player.ActionVersion++;
        Notify(new("WeaponSelected", player.Id, (int)weapon));
        return true;
    }

    internal bool GrantShotgun(int playerId)
    {
        var player = FindPlayer(playerId);
        if (State == SessionState.GameOver || State == SessionState.Paused || player is null || !player.IsAlive)
            return RefuseAction("PlayerUnavailable", playerId);
        player.HasPermanentShotgun = true;
        PickupEffects[PickupKind.Shotgun].Collect(player);
        Notify(new("ShotgunGranted", playerId));
        return true;
    }

    internal bool ToggleGodMode(int playerId)
    {
        var player = FindPlayer(playerId);
        if (State == SessionState.GameOver || State == SessionState.Paused || player is null || !player.IsAlive)
            return RefuseAction("PlayerUnavailable", playerId);
        player.GodMode = !player.GodMode;
        Notify(new("GodModeChanged", playerId, player.GodMode ? 1 : 0));
        return true;
    }

    public void DiscardPendingCommands() => Commands.Clear();

    public bool UndoLast(int playerId)
    {
        if (State is SessionState.Paused or SessionState.GameOver) return false;
        if (!Commands.UndoLast(playerId)) return RefuseAction("NothingToUndo", playerId);
        Notify(new("ActionUndone", playerId));
        return true;
    }

    public void Update(float dt, IReadOnlyDictionary<int, PlayerInput> inputs)
    {
        if (!float.IsFinite(dt) || dt < 0 || dt > 0.1f)
            throw new ArgumentOutOfRangeException(nameof(dt));

        if (dt == 0) return;

        _state.Handle(this, dt, inputs);
    }

    internal void UpdateSimulation(float dt, IReadOnlyDictionary<int, PlayerInput> inputs)
    {
        var players = _team.CreateIterator();
        for (players.First(); !players.IsDone(); players.Next())
        {
            var player = players.CurrentItem();
            if (!player.IsAlive) continue;
            player.FireCooldown -= dt;
            player.HurtCooldown -= dt;
            player.WeaponTime = Math.Max(0, player.WeaponTime - dt);
            if (!player.HasShotgun && player.Weapon == WeaponKind.Shotgun)
            {
                player.ActionVersion++;
                player.Weapon = WeaponKind.Pistol;
                player.ReloadRemaining = 0;
            }
            if (player.Gear.AdvanceReload(player, dt)) Notify(new("ReloadCompleted", player.Id));
        }
        // Apply discrete actions before continuous input (including held fire).
        Commands.ExecutePending();
        for (players.First(); !players.IsDone(); players.Next())
        {
            var player = players.CurrentItem();
            if (!player.IsAlive) continue;
            inputs.TryGetValue(player.Id, out var input);
            var move = SafeDirection(input.Move, false);
            player.Position = Clamp(player.Position + move * 220 * dt, player.Radius);
            var aim = SafeDirection(input.Aim, true);
            if (aim != Vector2.Zero) player.Aim = aim;
            if (input.Fire) Fire(player);
        }
        _state.UpdateWave(this, dt);
        UpdateZombies(dt);
        UpdateBullets(dt);
        UpdatePickups(dt);
        if (!_team.IsAlive)
        {
            ChangeState(new GameOverState());
            Commands.Clear();
            Notify(new("GameOver", Value: Score));
        }
        else
        {
            _state.CheckWaveEnd(this);
        }


    }

    internal void AdvanceIntermission(float dt)
    {
        IntermissionRemaining -= dt;

        if (IntermissionRemaining <= 0)
        {
            Wave++;
            _remainingSpawns =
                _mode.EnemyCount(Wave, _players.Count);

            _spawnTimer = 0;

            ChangeState(new ActiveState());

            Notify(new("WaveStarted", Value: Wave));

            // Preserve spawning on the first tick of a wave.
            _state.UpdateWave(this, dt);
        }
    }

    internal void AdvanceWave(float dt)
    {
        if (_remainingSpawns <= 0) return;

        _spawnTimer -= dt;

        if (_spawnTimer <= 0)
        {
            SpawnZombie();
            _remainingSpawns--;
            _spawnTimer += _mode.SpawnInterval(Wave);
        }
    }

    internal void CompleteWave()
    {
        ChangeState(new IntermissionState());

        IntermissionRemaining = _mode.IntermissionSeconds;

        _team.UpgradeWeapons();

        Notify(new("WaveCleared", Value: Wave));
        Notify(new("WeaponsUpgraded", Value: Wave));

        _team.Revive(new Vector2(Width / 2, Height / 2));
    }

    private void AddPlayer(Player player)
    {
        _players.Add(player);
        _team.Add(player);
    }

    private Player? FindPlayer(int playerId)
    {
        var players = _team.CreateIterator();
        for (players.First(); !players.IsDone(); players.Next())
            if (players.CurrentItem().Id == playerId) return players.CurrentItem();
        return null;
    }

    private Player? NearestAlivePlayer(Vector2 position)
    {
        Player? nearest = null;
        float best = float.PositiveInfinity;
        var players = _team.CreateIterator();
        for (players.First(); !players.IsDone(); players.Next())
        {
            var player = players.CurrentItem();
            float distance = Vector2.DistanceSquared(player.Position, position);
            if (player.IsAlive && distance < best) { best = distance; nearest = player; }
        }
        return nearest;
    }

    private static Vector2 SafeDirection(Vector2 value, bool normalize)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y)) return Vector2.Zero;
        float length = value.Length();
        if (!float.IsFinite(length) || length < 0.001f) return Vector2.Zero;
        return normalize || length > 1 ? value / length : value;
    }

    private static Vector2 Clamp(Vector2 position, float radius) => Vector2.Clamp(position,
        new Vector2(radius + 16, radius + 66), new Vector2(Width - radius - 16, Height - radius - 16));

    private void Fire(Player player)
    {
        if (player.Gear.Shoot(player, _factory, _bullets)) Notify(new("ShotFired", player.Id));
    }

    private void SpawnZombie()
    {
        float x = 32 + _random.NextSingle() * (Width - 64);
        float y = 82 + _random.NextSingle() * (Height - 114);
        var position = _random.Next(4) switch
        {
            0 => new Vector2(-24, y),
            1 => new Vector2(Width + 24, y),
            2 => new Vector2(x, 40),
            _ => new Vector2(x, Height + 24)
        };
        _zombies.Add(_factory.CreateZombie(position, _mode.ChooseZombie(Wave, _random), Wave));
    }

    private void UpdateZombies(float dt)
    {
        foreach (var zombie in _zombies) zombie.Advance(dt, this);
    }

    private void UpdateBullets(float dt)
    {
        foreach (var bullet in _bullets) bullet.Advance(dt, this);
        _bullets.RemoveAll(b => b.Lifetime <= 0 || b.Position.X < -50 || b.Position.X > Width + 50 || b.Position.Y < 0 || b.Position.Y > Height + 50);
        _zombies.RemoveAll(z => z.Health <= 0);
    }

    private void UpdatePickups(float dt)
    {
        var players = _team.CreateIterator();
        foreach (var pickup in _pickups)
        {
            pickup.Lifetime -= dt;
            for (players.First(); !players.IsDone(); players.Next())
            {
                var player = players.CurrentItem();
                if (Vector2.Distance(player.Position, pickup.Position) > player.Radius + pickup.Radius) continue;
                if (!PickupEffects[pickup.Kind].Collect(player)) continue;
                pickup.Lifetime = 0;
                Notify(new("PickupCollected", player.Id, (int)pickup.Kind));
                break;
            }
        }
        _pickups.RemoveAll(p => p.Lifetime <= 0);
    }

    public void Pause()
    {
        if (_state is IntermissionState or ActiveState)
        {
            ChangeState(new PausedState(_state));
        }
    }

    public void Resume()
    {
        if (_state is PausedState paused)
        {
            ChangeState(paused.PreviousState);
        }
    }

    public void TogglePause()
    {
        if (_state is PausedState)
            Resume();
        else
            Pause();
    }
}
