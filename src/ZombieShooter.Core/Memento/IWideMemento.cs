namespace ZombieShooter.Core.Memento;

// Wide interface for Memento caretaker use. Gives full access to the state.
public interface IWideMemento
{
    string GetState();
    void SetState(string state);
}
