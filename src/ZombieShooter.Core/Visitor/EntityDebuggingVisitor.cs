namespace ZombieShooter.Core.Visitor;

// Generates debug information for each entity type.
public sealed class EntityDebuggingVisitor : IEntityVisitor
{
    private readonly List<string> _debugInfo = new();
    public IReadOnlyList<string> DebugInfo => _debugInfo.AsReadOnly();
    public void Visit(Player player)
    {
        _debugInfo.Add(
            $"[P{player.Id}] Pos:({player.Position.X:F0},{player.Position.Y:F0}) " +
            $"HP:{player.Health} Weapon:{player.Weapon} Ammo:{player.Ammo}/{player.MagazineSize}" +
            (player.IsReloading ? $" RELOAD:{player.ReloadRemaining:F1}" : "")
        );
    }

    public void Visit(Zombie zombie)
    {
        _debugInfo.Add(
            $"[Z{zombie.Id}] Pos:({zombie.Position.X:F0},{zombie.Position.Y:F0}) " +
            $"Type:{zombie.Kind} HP:{zombie.Health} Speed:{zombie.Speed:F1}"
        );
    }

    public void Visit(Bullet bullet)
    {
        _debugInfo.Add(
            $"[B{bullet.Id}] Pos:({bullet.Position.X:F0},{bullet.Position.Y:F0}) " +
            $"Owner:{bullet.OwnerId} Damage:{bullet.Damage} Life:{bullet.Lifetime:F2}"
        );
    }

    public void Visit(Pickup pickup)
    {
        _debugInfo.Add(
            $"[Pickup{pickup.Id}] Pos:({pickup.Position.X:F0},{pickup.Position.Y:F0}) " +
            $"Type:{pickup.Kind} Life:{pickup.Lifetime:F1}"
        );
    }

    public void Clear() => _debugInfo.Clear();
}
