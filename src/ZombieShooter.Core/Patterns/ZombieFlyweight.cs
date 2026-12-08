using System.Numerics;

namespace ZombieShooter.Core;

// Flyweight
public interface IZombieFlyweight
{
    ZombieKind Kind { get; }
    float Speed { get; }
    int XpReward { get; }

    Vector2 Move(
        Vector2 position,
        Vector2 direction,
        float dt);
}

// ConcreteFlyweight
public sealed class ZombieFlyweight : IZombieFlyweight
{
    public ZombieKind Kind { get; }
    public float Speed { get; }
    public int XpReward { get; }

    public ZombieFlyweight(
        ZombieKind kind,
        float speed,
        int xpReward)
    {
        Kind = kind;
        Speed = speed;
        XpReward = xpReward;
    }

    public Vector2 Move(
        Vector2 position,
        Vector2 direction,
        float dt)
    {
        return position + direction * Speed * dt;
    }
}