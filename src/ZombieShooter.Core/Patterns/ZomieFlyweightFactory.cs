using System.Collections.Concurrent;

namespace ZombieShooter.Core;

// FlyweightFactory
public static class ZombieFlyweightFactory
{
    private static readonly ConcurrentDictionary<
        (ZombieKind Kind, float Speed, int XpReward),
        IZombieFlyweight> _flyweights = new();

    public static IZombieFlyweight GetFlyweight(
        ZombieArchetype archetype)
    {
        var key = (
            Kind: archetype.Kind,
            Speed: archetype.Speed,
            XpReward: archetype.XpReward
        );

        return _flyweights.GetOrAdd(key, k =>
            new ZombieFlyweight(
                k.Kind,
                k.Speed,
                k.XpReward
            ));
    }

    public static int Count => _flyweights.Count;
}