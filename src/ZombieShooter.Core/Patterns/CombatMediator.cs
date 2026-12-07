using System.Numerics;

namespace ZombieShooter.Core;

internal interface ICombatMediator
{
    Vector2 PursuitDirection(Zombie zombie);
    void ResolveContact(Zombie zombie);
    void ResolveShot(Bullet bullet, Vector2 start);
}

// The session owns the live roster, score, drops and observer stream for this match.
public sealed partial class GameSession : ICombatMediator
{
    Vector2 ICombatMediator.PursuitDirection(Zombie zombie)
    {
        var target = NearestAlivePlayer(zombie.Position);
        return target is null ? Vector2.Zero : SafeDirection(target.Position - zombie.Position, true);
    }

    void ICombatMediator.ResolveContact(Zombie zombie)
    {
        var players = _team.CreateIterator();
        for (players.First(); !players.IsDone(); players.Next())
        {
            var player = players.CurrentItem();
            if (Vector2.Distance(player.Position, zombie.Position) <= player.Radius + zombie.Radius &&
                player.TakeHit(zombie.Attack))
                Notify(new("PlayerHurt", player.Id, player.Health));
        }
    }

    void ICombatMediator.ResolveShot(Bullet bullet, Vector2 start)
    {
        var delta = bullet.Position - start;
        Zombie? hit = null;
        float nearest = float.PositiveInfinity;
        foreach (var zombie in _zombies.Where(z => z.Health > 0))
        {
            // Segment/circle intersection prevents fast bullets passing through enemies.
            var offset = start - zombie.Position;
            float a = delta.LengthSquared();
            float b = 2 * Vector2.Dot(offset, delta);
            float c = offset.LengthSquared() - MathF.Pow(zombie.Radius + bullet.Radius, 2);
            float discriminant = b * b - 4 * a * c;
            if (discriminant < 0) continue;
            float t = c <= 0 ? 0 : (-b - MathF.Sqrt(discriminant)) / (2 * a);
            if (t >= 0 && t <= 1 && t < nearest) { nearest = t; hit = zombie; }
        }
        if (hit is null) return;
        bullet.Lifetime = 0;
        if (!hit.TakeHit(bullet.Damage)) return;
        Score += hit.XpReward;
        Notify(new("ZombieKilled", hit.Id, bullet.OwnerId));
        if (_random.NextSingle() < 0.22f)
            _pickups.Add(_factory.CreatePickup(Clamp(hit.Position, 12),
                _random.Next(2) == 0 ? PickupKind.Health : PickupKind.Shotgun));
    }
}
