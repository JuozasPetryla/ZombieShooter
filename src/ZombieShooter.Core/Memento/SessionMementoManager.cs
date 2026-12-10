namespace ZombieShooter.Core.Memento;

// Handles memento checkpoint creation and restoration. One checkpoint per session: first time creates, second - restores.
public sealed class SessionMementoManager
{
    private readonly MementoCaretaker _caretaker = new();
    private readonly MementoOriginator _originator;
    public SessionMementoManager(GameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _originator = new MementoOriginator(session);
    }

    public bool ToggleCheckpoint()
    {
        if (_caretaker.HasCheckpoint()) return _originator.SetMemento(_caretaker.GetCheckpoint());
        else
        {
            var memento = _originator.CreateMemento();
            _caretaker.SaveCheckpoint(memento);
            return true;
        }
    }

    public void CreateCheckpoint()
    {
        var memento = _originator.CreateMemento();
        _caretaker.SaveCheckpoint(memento);
    }

    public bool RestoreCheckpoint()
    {
        if (!_caretaker.HasCheckpoint()) return false;
        return _originator.SetMemento(_caretaker.GetCheckpoint());
    }

    public bool HasCheckpoint() => _caretaker.HasCheckpoint();

    public void ClearCheckpoint() => _caretaker.ClearCheckpoint();
}
