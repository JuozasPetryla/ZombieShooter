using System.Numerics;

namespace ZombieShooter.Core.Visitor;

// Checks proximity of entities to the target's position.
public sealed class EntityProximityVisitor : IEntityVisitor
{
    private Vector2 _targetPosition;
    private readonly float _radiusThreshold;
    private readonly List<Entity> _nearbyEntities = new();
    public IReadOnlyList<Entity> NearbyEntities => _nearbyEntities.AsReadOnly();

    public EntityProximityVisitor(Vector2 targetPosition, float radiusThreshold)
    {
        _targetPosition = targetPosition;
        _radiusThreshold = radiusThreshold;
    }
    public void SetTargetPosition(Vector2 position) => _targetPosition = position;

    public void Visit(Player player)
    {
        if (Vector2.Distance(_targetPosition, player.Position) <= _radiusThreshold)
        {
            _nearbyEntities.Add(player);
        }
    }

    public void Visit(Zombie zombie)
    {
        if (Vector2.Distance(_targetPosition, zombie.Position) <= _radiusThreshold)
        {
            _nearbyEntities.Add(zombie);
        }
    }

    public void Visit(Bullet bullet)
    {
        if (Vector2.Distance(_targetPosition, bullet.Position) <= _radiusThreshold)
        {
            _nearbyEntities.Add(bullet);
        }
    }

    public void Visit(Pickup pickup)
    {
        if (Vector2.Distance(_targetPosition, pickup.Position) <= _radiusThreshold)
        {
            _nearbyEntities.Add(pickup);
        }
    }

    public void Clear() => _nearbyEntities.Clear();
}
