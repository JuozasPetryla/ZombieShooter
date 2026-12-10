using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ZombieShooter.Core;
using ZombieShooter.Core.Commands;
using ZombieShooter.Core.Networking;
using ZombieShooter.Core.Memento;
using ZombieShooter.Core.Visitor;
using NVector2 = System.Numerics.Vector2;

namespace ZombieShooter;

public sealed class ZombieShooterGame : Game, INotificationOutput, IGameObserver
{
    private SpriteBatch _batch = null!;
    private Texture2D _pixel = null!;
    private GameSession _session = null!;
    private IGameAccess _facade = null!;
    private readonly NetworkGameClient? _network;
    private readonly IPlayerInputSource _keyboardInput = new KeyboardMouseAdapter(new KeyboardMouseDevice());
    private readonly IPlayerInputSource _controllerInput = new ControllerAdapter(new ControllerDevice());
    private WaveNotification _waveNotice = null!;
    private PickupNotification _pickupNotice = null!;
    private GamePreset _preset;
    private string ModeName => _network is not null ? "ONLINE" : _preset.ToString().ToUpperInvariant();
    private KeyboardState _previous;
    private GamePadState _previousPad;
    private bool IsPaused => _session.State == SessionState.Paused;
    private bool _consoleOpen;
    private string _consoleLine = "";
    private readonly Queue<string> _consoleHistory = new();
    private int _playerCount = 1;
    private string _notice = "SURVIVE THE HORDE";
    private float _noticeTime = 3;
    private SessionMementoManager _checkpointManager = null!;
    private VisitorDisplay _visitorDisplay = new VisitorDisplay();

    public ZombieShooterGame(NetworkGameClient? network = null)
    {
        _network = network;
        if (network is not null) _playerCount = 2;
        _waveNotice = new WaveNotification(this);
        _pickupNotice = new PickupNotification(this);
        _ = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1280,
            PreferredBackBufferHeight = 720,
            SynchronizeWithVerticalRetrace = true
        };
        Window.TextInput += OnConsoleText;
        Window.Title = "Zombie Shooter - Survival";
        IsMouseVisible = true;
        IsFixedTimeStep = true;
        TargetElapsedTime = TimeSpan.FromSeconds(1.0 / 60);
        Restart();
    }

    // Bridge output and Observer subscriber share the existing desktop host.
    public void Write(string text) { _notice = text; _noticeTime = 2; }

    private void Restart()
    {
        if (_session is not null) _session.Detach(this);
        _facade = new SecurityGameProxy(
            GameFacade.CreatePreset(
                _preset,
                _playerCount,
                Environment.TickCount),
                isAdmin: true);
        _session = _facade.Session;
        _checkpointManager = new SessionMementoManager(_session);
        if (_network is not null) _session.ApplySnapshot(_network.Latest.Snapshot);
        _session.Attach(this);
        _consoleHistory.Clear();
        _notice = _playerCount == 2 ? "LOCAL CO-OP" : "SURVIVE THE HORDE";
        _noticeTime = 3;
    }

    public void OnGameEvent(GameEvent message)
    {
        if (message.EntityId == (_network?.PlayerId ?? _session.Players[0].Id) &&
            ConsoleInterpreter.Describe(message) is string result)
            WriteConsole(result);

        if (message.Name is "WaveStarted" or "WaveCleared" or "WeaponsUpgraded") _waveNotice.Show(message);
        else if (message.Name == "PickupCollected") _pickupNotice.Show(message);
        else if (message.Name == "ActionUndone") { _notice = "ACTION UNDONE"; _noticeTime = 2; }
    }

    private const int ConsoleHistoryLines = 12;

    private void WriteConsole(string text)
    {
        if (_consoleHistory.Count == ConsoleHistoryLines) _consoleHistory.Dequeue();
        _consoleHistory.Enqueue(text);
    }

    private void SubmitConsoleLine()
    {
        string line = _consoleLine.Trim();
        _consoleLine = "";
        WriteConsole("/ " + line);
        if (_session.State == SessionState.GameOver) { WriteConsole("GAME OVER"); return; }
        if (_network?.Error is string error) { WriteConsole(error); return; }
        int playerId = _network?.PlayerId ?? _session.Players[0].Id;
        string status = ConsoleInterpreter.Execute(line, playerId, Queue);
        if (status.Length > 0) WriteConsole(status);
        else if (IsPaused) WriteConsole("PAUSED / CLOSE CONSOLE AND PRESS P TO RUN");
    }

    private void OnConsoleText(object? sender, TextInputEventArgs input)
    {
        if (_consoleOpen && IsActive && !char.IsControl(input.Character) && _consoleLine.Length < ConsoleInterpreter.MaxLength)
            _consoleLine += input.Character;
    }

    private bool Queue(IGameCommand command)
    {
        if (_network is null) return _facade.Queue(command);
        return _network.Queue(command switch
        {
            ReloadCommand => NetworkAction.Reload,
            SelectWeaponCommand { Weapon: WeaponKind.Pistol } => NetworkAction.Pistol,
            SelectWeaponCommand => NetworkAction.Shotgun,
            GrantShotgunCommand => NetworkAction.GrantShotgun,
            ToggleGodModeCommand => NetworkAction.ToggleGodMode,
            UndoCommand => NetworkAction.Undo,
            _ => throw new ArgumentException("Unsupported network command.", nameof(command))
        });
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        var pad = GamePad.GetState(PlayerIndex.One);

        bool PadPressed(Buttons button) => pad.IsConnected && _previousPad.IsConnected &&
            pad.IsButtonDown(button) && _previousPad.IsButtonUp(button);
        bool Pressed(Keys key) => keys.IsKeyDown(key) && _previous.IsKeyUp(key);

        bool consoleInput = _consoleOpen || (IsActive && Pressed(Keys.F1));
        if (consoleInput)
        {
            if (IsActive && (Pressed(Keys.F1) || Pressed(Keys.Escape)))
            {
                _consoleOpen = !_consoleOpen;
                _consoleLine = "";
            }
            else if (IsActive && Pressed(Keys.Back) && _consoleLine.Length > 0)
                _consoleLine = _consoleLine[..^1];
            else if (IsActive && Pressed(Keys.Enter))
                SubmitConsoleLine();

            if (_network is null)
                foreach (var player in _session.Players) _facade.SetInput(player.Id, default);
            else
                _network.SetInput(default);
        }
        else
        {
            if (Pressed(Keys.Escape)) Exit();
            if (_network is null && Pressed(Keys.F2))
            {
                _playerCount = _playerCount == 1 ? 2 : 1;
                Restart();
            }
            else if (_network is null && Pressed(Keys.F3))
            {
                _preset = (GamePreset)(((int)_preset + 1) % Enum.GetValues<GamePreset>().Length);
                Restart();
            }
            else if (_network is null && Pressed(Keys.R)) Restart();

            if (_network is null && Pressed(Keys.P)) _session.TogglePause();

            if (_network is null && Pressed(Keys.T))
            {
                bool hadCheckpoint = _checkpointManager.HasCheckpoint();
                if (_checkpointManager.ToggleCheckpoint())
                {
                    _notice = hadCheckpoint ? "CHECKPOINT RESTORED" : "CHECKPOINT MADE";
                    _noticeTime = 1;
                }
            }

            if (_network is null && Pressed(Keys.F4))
            {
                _visitorDisplay.IsVisible = !_visitorDisplay.IsVisible;
                _notice = _visitorDisplay.IsVisible ? "ANALYSIS ON" : "ANALYSIS OFF";
                _noticeTime = 1;
            }
        }
        if (_network is not null)
        {
            _session.ApplySnapshot(_network.Latest.Snapshot);
            if (!IsActive) _network.SetInput(default);
        }
        if (IsActive && !IsPaused && !consoleInput)
        {
            var p1 = _network is null ? _session.Players[0] : _session.Players.Single(p => p.Id == _network.PlayerId);
            if (Pressed(Keys.E)) Queue(new ReloadCommand(p1.Id));
            if (Pressed(Keys.D1)) Queue(new SelectWeaponCommand(p1.Id, WeaponKind.Pistol));
            if (Pressed(Keys.D2)) Queue(new SelectWeaponCommand(p1.Id, WeaponKind.Shotgun));
            if (Pressed(Keys.Z)) Queue(new UndoCommand(p1.Id));
            var input1 = _keyboardInput.Read(p1.Position);
            if (_network is null) _facade.SetInput(p1.Id, input1);
            else _network.SetInput(input1);
            if (_playerCount == 2 && _network is null)
            {
                var p2 = _session.Players[1];
                if (Pressed(Keys.N)) Queue(new UndoCommand(p2.Id));
                if (Pressed(Keys.O) || PadPressed(Buttons.X)) Queue(new ReloadCommand(p2.Id));
                if (Pressed(Keys.D9) || PadPressed(Buttons.LeftShoulder))
                    Queue(new SelectWeaponCommand(p2.Id, WeaponKind.Pistol));
                if (Pressed(Keys.D0) || PadPressed(Buttons.RightShoulder))
                    Queue(new SelectWeaponCommand(p2.Id, WeaponKind.Shotgun));
                var move = new NVector2(Axis(keys, Keys.Left, Keys.Right), Axis(keys, Keys.Up, Keys.Down));
                var aim = new NVector2(Axis(keys, Keys.J, Keys.L), Axis(keys, Keys.I, Keys.K));
                bool fire = keys.IsKeyDown(Keys.RightControl) || keys.IsKeyDown(Keys.Enter);
                if (pad.IsConnected)
                {
                    var input = _controllerInput.Read(p2.Position);
                    move = input.Move;
                    aim = input.Aim;
                    fire = input.Fire;
                }
                _facade.SetInput(p2.Id, new PlayerInput(move, aim, fire));
            }
        }
        if (IsActive)
        {
            float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

            if (_network is null)
                _facade.Tick(dt);

            if (!IsPaused)
            {
                HighScores.Instance.Submit(_session.Score);
                _noticeTime -= dt;

                var allEntities = new List<Entity>();
                allEntities.AddRange(_session.Players);
                allEntities.AddRange(_session.Zombies);
                allEntities.AddRange(_session.Bullets);
                allEntities.AddRange(_session.Pickups);
                var playerPos = _session.Players.Count > 0
                    ? _session.Players[0].Position
                    : NVector2.Zero;
                _visitorDisplay.CollectData(allEntities, playerPos);
            }
        }
        _previous = keys;
        _previousPad = pad;
        base.Update(gameTime);
    }

    private static int Axis(KeyboardState keys, Keys negative, Keys positive)
        => (keys.IsKeyDown(positive) ? 1 : 0) - (keys.IsKeyDown(negative) ? 1 : 0);

    private void Box(float x, float y, float width, float height, Color color)
        => _batch.Draw(_pixel, new Rectangle((int)x, (int)y, (int)width, (int)height), color);
    private void Text(string text, float x, float y, Color color, int scale = 3)
        => PixelText.Draw(_batch, _pixel, text, new Vector2(x, y), color, scale);

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(18, 23, 27));
        _batch.Begin(samplerState: SamplerState.PointClamp);
        for (int x = 16; x < 1264; x += 40) Box(x, 66, 1, 638, new Color(28, 35, 39));
        for (int y = 66; y < 704; y += 40) Box(16, y, 1248, 1, new Color(28, 35, 39));
        Box(12, 62, 1256, 4, Color.SlateGray);
        Box(12, 704, 1256, 4, Color.SlateGray);
        Box(12, 62, 4, 646, Color.SlateGray);
        Box(1264, 62, 4, 646, Color.SlateGray);
        foreach (var pickup in _session.Pickups)
        {
            var p = pickup.Position;
            Box(p.X - 12, p.Y - 12, 24, 24, pickup.Kind == PickupKind.Health ? Color.DarkGreen : Color.DarkGoldenrod);
            Text(pickup.Kind == PickupKind.Health ? "+" : "S", p.X - 5, p.Y - 8, Color.White);
        }
        foreach (var zombie in _session.Zombies)
        {
            var p = zombie.Position;
            var r = zombie.Radius;
            var color = zombie.Kind switch { ZombieKind.Runner => Color.Olive, ZombieKind.Brute => Color.DarkOliveGreen, _ => Color.SeaGreen };
            Box(p.X - r + 3, p.Y - r + 5, r * 2, r * 2, Color.Black * 0.4f);
            Box(p.X - r, p.Y - r, r * 2, r * 2, color);
            Box(p.X - 7, p.Y - 5, 4, 4, Color.OrangeRed);
            Box(p.X + 3, p.Y - 5, 4, 4, Color.OrangeRed);
        }
        foreach (var player in _session.Players)
        {
            var p = player.Position;
            var color = player == _session.Players[0] ? Color.DeepSkyBlue : Color.Orange;
            if (!player.IsAlive) { Text("X", p.X - 6, p.Y - 6, color); continue; }
            Box(p.X - 13, p.Y - 13, 26, 26, color);
            var gun = new Vector2(p.X, p.Y);
            _batch.Draw(_pixel, gun, null, Color.LightGray, MathF.Atan2(player.Aim.Y, player.Aim.X),
                new Vector2(0, 0.5f), new Vector2(25, 7), SpriteEffects.None, 0);
            Box(p.X - 17, p.Y - 23, 34, 4, Color.DarkRed);
            Box(p.X - 17, p.Y - 23, player.GodMode ? 34 : 34 * player.Health / 100f, 4, Color.LimeGreen);
        }
        foreach (var bullet in _session.Bullets) Box(bullet.Position.X - 3, bullet.Position.Y - 3, 6, 6, Color.LightGoldenrodYellow);
        Box(0, 0, 1280, 60, new Color(12, 16, 20));
        Text($"WAVE {_session.Wave}  LEFT {_session.EnemiesRemaining}  SCORE {_session.Score}", 20, 12, Color.White);
        Text((_network is null ? "E RELOAD Z UNDO 1/2 GUN P PAUSE R RESET T CHECKPOINT F1 CONSOLE F2 COOP F3 MODE F4 STATS" : $"ONLINE P{_network.PlayerId} WASD MOUSE E RELOAD Z UNDO 1/2 GUN F1 CONSOLE"), 20, 38, Color.LightSlateGray, 2);
        for (int i = 0; i < _session.Players.Count; i++)
        {
            var player = _session.Players[i];
            string health = player.GodMode ? "INF" : player.Health.ToString();
            Text($"P{i + 1} HP {health} {player.Weapon} {player.Ammo}/{player.MagazineSize} " +
                (player.IsReloading ? $"RELOAD {player.ReloadRemaining:0.0}" : player.WeaponTime > 0 ? $"SG {player.WeaponTime:0}" : ""), 730, 10 + i * 24,
                i == 0 ? Color.DeepSkyBlue : Color.Orange, 2);
        }
        if (_noticeTime > 0) Text(_notice, 440, 92, Color.Gold);
        if (_session.State == SessionState.Intermission)
            Text($"NEXT WAVE IN {Math.Max(1, (int)MathF.Ceiling(_session.IntermissionRemaining))}", 490, 125, Color.White, 2);
        if (_playerCount == 2 && _network is null)
            Text("P2 ARROWS IJKL ENTER FIRE  O RELOAD N UNDO 9/0 GUN / PAD X LB RB", 190, 680, Color.Orange, 2);
        if (IsPaused || !IsActive || _session.State == SessionState.GameOver)
        {
            Box(300, 280, 680, 150, Color.Black * 0.9f);
            Text(_session.State == SessionState.GameOver ? "GAME OVER" : "PAUSED", 470, 310, Color.White, 5);
            Text(_session.State == SessionState.GameOver ? (_network is null ? "R RESTART / F2 CHANGE PLAYERS" : "ESC EXIT - RESTART SERVER FOR NEW MATCH") : (_network is null ? "P RESUME / R RESTART" : "FOCUS WINDOW TO RESUME CONTROL"), 350, 380, Color.LightGray, 2);
        }

        Text($"BEST {HighScores.Instance.Best}", 1060, 10, Color.Gold, 2);
        Text($"MODE {ModeName}", 1060, 34, Color.LightSlateGray, 2);

        if (_network is not null && (_network.Error is not null || _network.Latest.Snapshot.ConnectedPlayers < 2))
        {
            Box(250, 220, 800, 45, Color.Black);
            Text(_network.Error ?? "WAITING FOR SECOND PLAYER", 280, 232, Color.Gold, 3);
        }

        if (_visitorDisplay.IsVisible) DrawVisitorPanel();

        if (_consoleOpen)
        {
            int top = 560 - 14 * _consoleHistory.Count;
            Box(16, top, 1248, 666 - top, Color.Black * 0.94f);
            Text("COMMAND CONSOLE / ENTER TO SUBMIT / F1 OR ESC TO CLOSE", 32, top + 12, Color.Gold, 2);
            Text(ConsoleInterpreter.Usage + " / JOIN COMMANDS WITH THEN", 32, top + 32, Color.LightGray, 2);
            int y = top + 54;
            foreach (string entry in _consoleHistory)
            {
                Text(entry, 32, y, Color.LightGray, 2);
                y += 14;
            }
            Text("/ " + _consoleLine, 32, 636, Color.White, 3);
        }
        _batch.End();
        base.Draw(gameTime);
    }

    private void DrawVisitorPanel()
    {
        const int panelX = 835;
        const int panelY = 70;
        const int panelWidth = 425;
        const int panelHeight = 400;
        Box(panelX, panelY, panelWidth, panelHeight, Color.Black * 0f);
        Box(panelX, panelY, panelWidth, 2, Color.White);
        Box(panelX, panelY + panelHeight - 2, panelWidth, 2, Color.White);
        var lines = _visitorDisplay.GetDisplayLines();
        int y = panelY + 8;
        foreach (var line in lines)
        {
            if (y > panelY + panelHeight - 15) break;
            Text(line, panelX + 6, y, Color.White, 2);
            y += 16;
        }
    }

    protected override void UnloadContent()
    {
        _session.Detach(this);
        _network?.SetInput(default);
        _pixel.Dispose();
        _batch.Dispose();
        base.UnloadContent();
    }
}
