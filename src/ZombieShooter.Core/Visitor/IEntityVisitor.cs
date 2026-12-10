namespace ZombieShooter.Core.Visitor;

// Visitor interface for game entities. Defines operations that can be made on entity types.
public interface IEntityVisitor
{
    void Visit(Player player);
    void Visit(Zombie zombie);
    void Visit(Bullet bullet);
    void Visit(Pickup pickup);
}
