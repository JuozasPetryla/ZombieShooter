namespace ZombieShooter.Core.Memento;

// Concrete memento stores the session state. Implements both interfaces: wide - caretaker, narrow - clients.
public sealed class Memento : IWideMemento, INarrowMemento
{
    private string _state;
    public Memento(string state)
    {
        _state = state;
    }
    public string GetState() => _state;

    public void SetState(string state) => _state = state;
}
