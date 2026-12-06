using System.Numerics;

namespace ZombieShooter.Core;

// Composite: the session treats one player and a (nested) team uniformly.
public interface ITeamComponent
{
    bool IsAlive { get; }
    void UpgradeWeapons();
    void Revive(Vector2 position);

    // Transparency: child management is declared on the component with leaf defaults.
    int ChildCount => 0;
    void Add(ITeamComponent item) => throw new NotSupportedException("A player cannot contain team members.");
    void Remove(ITeamComponent item) => throw new NotSupportedException("A player cannot contain team members.");
    ITeamComponent GetChild(int index) => throw new ArgumentOutOfRangeException(nameof(index));
}

// Composite and Iterator ConcreteAggregate: stores children and hands out a tree iterator.
public sealed class Team : ITeamComponent, IAggregate<Player>
{
    private readonly List<ITeamComponent> _children = [];

    public int ChildCount => _children.Count;
    public bool IsAlive => _children.Any(child => child.IsAlive);

    public void UpgradeWeapons()
    {
        foreach (var child in _children) child.UpgradeWeapons();
    }

    public void Revive(Vector2 position)
    {
        foreach (var child in _children) child.Revive(position);
    }

    public void Add(ITeamComponent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (ReferenceEquals(item, this) || (item is Team team && team.Contains(this)))
            throw new InvalidOperationException("A team cannot contain itself.");
        _children.Add(item);
    }

    public void Remove(ITeamComponent item) => _children.Remove(item);
    public ITeamComponent GetChild(int index) => _children[index];
    public IIterator<Player> CreateIterator() => new TeamIterator(this);

    private bool Contains(ITeamComponent item) =>
        _children.Any(child => ReferenceEquals(child, item) || (child is Team team && team.Contains(item)));
}
