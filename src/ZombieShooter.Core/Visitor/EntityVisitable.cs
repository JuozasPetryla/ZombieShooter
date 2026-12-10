namespace ZombieShooter.Core.Visitor;

// Allows entities to accept visitors.
public static class EntityVisitable
{
    public static void Accept(this Entity entity, IEntityVisitor visitor)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(visitor);
        switch (entity)
        {
            case Player player:
                visitor.Visit(player);
                break;
            case Zombie zombie:
                visitor.Visit(zombie);
                break;
            case Bullet bullet:
                visitor.Visit(bullet);
                break;
            case Pickup pickup:
                visitor.Visit(pickup);
                break;
            default:
                throw new ArgumentException($"Unknown entity type: {entity.GetType()}", nameof(entity));
        }
    }
}
