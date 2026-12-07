namespace ZombieShooter.Core;

// A failed check handles the request by refusing the shot. Passing delegates to the successor.
internal abstract class FireCheck(FireCheck? successor)
{
    public bool Allows(Player player) => Passes(player) && (successor?.Allows(player) ?? true);
    protected abstract bool Passes(Player player);
}

internal sealed class AliveCheck(FireCheck successor) : FireCheck(successor)
{
    protected override bool Passes(Player player) => player.IsAlive;
}

internal sealed class CooldownCheck(FireCheck successor) : FireCheck(successor)
{
    protected override bool Passes(Player player) => player.FireCooldown <= 0;
}

internal sealed class ReloadCheck(FireCheck successor) : FireCheck(successor)
{
    protected override bool Passes(Player player) => !player.IsReloading;
}

internal sealed class AmmoCheck() : FireCheck(null)
{
    protected override bool Passes(Player player) => player.Ammo > 0;
}
