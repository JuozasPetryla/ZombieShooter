using System.Text.Json;

namespace ZombieShooter.Core.Memento;

// Originator serializes the session's state into a memento and restores from it.
public sealed class MementoOriginator
{
    private readonly GameSession _session;
    public MementoOriginator(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
    }

    public INarrowMemento CreateMemento()
    {
        var snapshot = _session.CaptureSnapshot();
        string serialized = JsonSerializer.Serialize(snapshot);
        return new Memento(serialized);
    }

    public bool SetMemento(INarrowMemento? memento)
    {
        if (memento is not Memento concreteMemento) return false;
        try
        {
            string state = concreteMemento.GetState();
            var snapshot = JsonSerializer.Deserialize<SessionSnapshot>(state);
            if (snapshot is null) return false;
            _session.ApplySnapshot(snapshot);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
