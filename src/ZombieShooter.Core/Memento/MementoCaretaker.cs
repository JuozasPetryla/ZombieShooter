namespace ZombieShooter.Core.Memento;

// Caretaker manages storage and restoration. Only one memento state can be stored per session.
public sealed class MementoCaretaker
{
    private INarrowMemento? _checkpoint;
    public void SaveCheckpoint(INarrowMemento memento)
    {
        ArgumentNullException.ThrowIfNull(memento);
        _checkpoint = memento;
    }
    public INarrowMemento? GetCheckpoint() => _checkpoint;

    public bool HasCheckpoint() => _checkpoint is not null;

    public void ClearCheckpoint() => _checkpoint = null;
}
