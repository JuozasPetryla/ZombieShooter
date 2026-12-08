namespace ZombieShooter.Core;

// State
public interface IGameState
{
    SessionState Kind { get; }

    void Handle(
        GameSession session,
        float dt,
        IReadOnlyDictionary<int, PlayerInput> inputs);

    void UpdateWave(GameSession session, float dt) { }
    void CheckWaveEnd(GameSession session) { }
}

// ConcreteState
public sealed class IntermissionState : IGameState
{
    public SessionState Kind => SessionState.Intermission;

    public void Handle(
        GameSession session,
        float dt,
        IReadOnlyDictionary<int, PlayerInput> inputs)
    {
        session.UpdateSimulation(dt, inputs);
    }

    public void UpdateWave(GameSession session, float dt)
    {
        session.AdvanceIntermission(dt);
    }
}

// ConcreteState
public sealed class ActiveState : IGameState
{
    public SessionState Kind => SessionState.Active;

    public void Handle(
        GameSession session,
        float dt,
        IReadOnlyDictionary<int, PlayerInput> inputs)
    {
        session.UpdateSimulation(dt, inputs);
    }

    public void UpdateWave(GameSession session, float dt)
    {
        session.AdvanceWave(dt);
    }

    public void CheckWaveEnd(GameSession session)
    {
        if (session.EnemiesRemaining == 0)
        {
            session.CompleteWave();
        }
    }
}

// ConcreteState
public sealed class PausedState : IGameState
{
    public SessionState Kind => SessionState.Paused;

    public IGameState PreviousState { get; }

    public PausedState(IGameState previousState)
    {
        PreviousState = previousState;
    }

    public void Handle(
        GameSession session,
        float dt,
        IReadOnlyDictionary<int, PlayerInput> inputs)
    {
        // Simulation is paused.
    }
}

// ConcreteState
public sealed class GameOverState : IGameState
{
    public SessionState Kind => SessionState.GameOver;

    public void Handle(
        GameSession session,
        float dt,
        IReadOnlyDictionary<int, PlayerInput> inputs)
    {
        // Simulation has ended.
    }
}