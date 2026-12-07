namespace ZombieShooter.Core;

// Template Method: Collect() fixes the pickup procedure; subclasses redefine only its steps.
public abstract class PickupEffect
{
    // <<final>> template method: non-virtual in C#, so subclasses cannot change the sequence.
    public bool Collect(Player player)
    {
        if (!player.IsAlive || !CanCollect(player)) return false;
        if (InterruptsReload()) player.ReloadRemaining = 0;
        Apply(player);
        player.ActionVersion++;
        return true;
    }

    // Primitive operation: must be supplied by every concrete effect.
    protected abstract void Apply(Player player);

    // Hook operations: defaults keep the step optional for subclasses.
    protected virtual bool CanCollect(Player player) => true;
    protected virtual bool InterruptsReload() => false;
}

public sealed class HealthPickupEffect : PickupEffect
{
    protected override bool CanCollect(Player player) => player.Health < 100;
    protected override void Apply(Player player) => player.Health = Math.Min(100, player.Health + 35);
}

public sealed class ShotgunPickupEffect : PickupEffect
{
    protected override bool InterruptsReload() => true;
    protected override void Apply(Player player)
    {
        player.Weapon = WeaponKind.Shotgun;
        player.WeaponTime = player.HasPermanentShotgun ? 0 : 15;
        player.ShotgunAmmo = player.ShotgunGear.MagazineSize;
    }
}
