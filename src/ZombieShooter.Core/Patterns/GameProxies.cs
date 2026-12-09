using ZombieShooter.Core.Commands;

namespace ZombieShooter.Core;

public sealed class SecurityGameProxy : IGameAccess
{
    private readonly IGameAccess _subject;
    private readonly bool _isAdmin;

    public SecurityGameProxy(
        IGameAccess subject,
        bool isAdmin)
    {
        _subject = subject;
        _isAdmin = isAdmin;
    }

    public GameSession Session => _subject.Session;

    public void SetInput(int playerId, PlayerInput input)
    {
        _subject.SetInput(playerId, input);
    }

    public bool Queue(IGameCommand command)
    {
        if (!_isAdmin &&
            command is (GrantShotgunCommand or ToggleGodModeCommand))
        {
            return false;
        }

        return _subject.Queue(command);
    }

    public void Tick(float dt)
    {
        _subject.Tick(dt);
    }

    public void ClearInputs()
    {
        _subject.ClearInputs();
    }

    public SessionSnapshot Snapshot(int connectedPlayers = 0)
    {
        return _subject.Snapshot(connectedPlayers);
    }
}

public sealed class LoggingGameProxy : IGameAccess
{
    private readonly IGameAccess _subject;
    private readonly Action<string> _logger;

    public LoggingGameProxy(
        IGameAccess subject,
        Action<string>? logger = null)
    {
        _subject = subject;
        _logger = logger ?? Console.WriteLine;
    }

    public GameSession Session => _subject.Session;

    public void SetInput(int playerId, PlayerInput input)
    {
        _subject.SetInput(playerId, input);
    }

    public bool Queue(IGameCommand command)
    {
        bool result = _subject.Queue(command);

        _logger(
            $"Command: {command.GetType().Name}, " +
            $"Player: {command.PlayerId}, " +
            $"Accepted: {result}"
        );

        return result;
    }

    public void Tick(float dt)
    {
        _subject.Tick(dt);
    }

    public void ClearInputs()
    {
        _subject.ClearInputs();
        _logger("Inputs cleared");
    }

    public SessionSnapshot Snapshot(int connectedPlayers = 0)
    {
        return _subject.Snapshot(connectedPlayers);
    }
}

public sealed class LazyGameProxy : IGameAccess
{
    private readonly Lazy<IGameAccess> _subject;

    public LazyGameProxy(Func<IGameAccess> factory)
    {
        _subject = new Lazy<IGameAccess>(factory);
    }

    public bool IsCreated => _subject.IsValueCreated;

    private IGameAccess Subject => _subject.Value;

    public GameSession Session => Subject.Session;

    public void SetInput(int playerId, PlayerInput input)
    {
        Subject.SetInput(playerId, input);
    }

    public bool Queue(IGameCommand command)
    {
        return Subject.Queue(command);
    }

    public void Tick(float dt)
    {
        Subject.Tick(dt);
    }

    public void ClearInputs()
    {
        Subject.ClearInputs();
    }

    public SessionSnapshot Snapshot(int connectedPlayers = 0)
    {
        return Subject.Snapshot(connectedPlayers);
    }
}