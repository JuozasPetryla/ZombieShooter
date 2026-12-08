using System.Numerics;
using BenchmarkDotNet.Attributes;
using ZombieShooter.Core;

namespace ZombieShooter.Benchmarks;

[MemoryDiagnoser]
public class FlyweightBenchmarks
{
    [Params(1000, 10000, 100000, 1000000)]
    public int Count { get; set; }

    private ZombieArchetype _archetype = null!;

    [GlobalSetup]
    public void Setup()
    {
        _archetype = new ZombieArchetype
        {
            Kind = ZombieKind.Walker,
            Health = 60,
            Speed = 70f,
            Radius = 14f,
            XpReward = 10,
            Attack = new AttackProfile
            {
                Damage = 10,
                Cooldown = 0.65f
            }
        };

        // Warm up the Flyweight cache.
        ZombieFlyweightFactory.GetFlyweight(_archetype);
    }

    [Benchmark(Baseline = true)]
    public object WithoutFlyweight()
    {
        var zombies = new OriginalZombie[Count];

        for (int i = 0; i < Count; i++)
        {
            zombies[i] = new OriginalZombie(
                i,
                Vector2.Zero,
                _archetype.Clone()
            );
        }

        return zombies;
    }

    [Benchmark]
    public object WithFlyweight()
    {
        var zombies = new Zombie[Count];

        for (int i = 0; i < Count; i++)
        {
            zombies[i] = new Zombie(
                i,
                Vector2.Zero,
                _archetype.Clone()
            );
        }

        return zombies;
    }
}

// Original Zombie structure before Flyweight.
public class OriginalZombie(
    int id,
    Vector2 position,
    ZombieArchetype archetype)
    : Entity(id, position, archetype.Radius)
{
    public ZombieKind Kind { get; } = archetype.Kind;
    public int Health { get; set; } = archetype.Health;
    public float Speed { get; } = archetype.Speed;
    public AttackProfile Attack { get; } = archetype.Attack;
    public int XpReward { get; } = archetype.XpReward;
}