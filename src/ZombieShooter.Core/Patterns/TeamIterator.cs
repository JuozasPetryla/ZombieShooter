namespace ZombieShooter.Core;

// Iterator: clients traverse an aggregate without knowing its internal representation.
public interface IIterator<out T>
{
    void First();
    void Next();
    bool IsDone();
    T CurrentItem();
}

public interface IAggregate<out T>
{
    IIterator<T> CreateIterator();
}

// ConcreteIterator: depth-first walk over the Team composite, yielding Player leaves in order.
public sealed class TeamIterator : IIterator<Player>
{
    private readonly Team _team;
    private readonly Stack<(ITeamComponent Node, int NextChild)> _path = new();
    private Player? _current;

    public TeamIterator(Team team)
    {
        _team = team;
        First();
    }

    public void First()
    {
        _path.Clear();
        _path.Push((_team, 0));
        Advance();
    }

    public void Next()
    {
        if (IsDone()) throw new InvalidOperationException("Iteration has finished.");
        Advance();
    }

    public bool IsDone() => _current is null;
    public Player CurrentItem() => _current ?? throw new InvalidOperationException("Iteration has finished.");

    private void Advance()
    {
        _current = null;
        while (_path.Count > 0)
        {
            var (node, nextChild) = _path.Pop();
            if (nextChild >= node.ChildCount) continue;
            _path.Push((node, nextChild + 1));
            var child = node.GetChild(nextChild);
            if (child is Player player) { _current = player; return; }
            _path.Push((child, 0));
        }
    }
}
