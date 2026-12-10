using System.Text;

namespace ZombieShooter.Core.Visitor;

// Collects stats about game entities.
public sealed class EntityStatsVisitor : IEntityVisitor
{
    private int _playerCount;
    private int _playerHealth;
    private int _playerMaxHealth;
    private int _zombieCount;
    private int _zombieHealth;
    private int _bulletCount;
    private int _bulletDamageTotal;
    private int _pickupCount;
    public int PlayerCount => _playerCount;
    public int PlayerHealth => _playerHealth;
    public int PlayerMaxHealth => _playerMaxHealth;
    public int ZombieCount => _zombieCount;
    public int ZombieHealth => _zombieHealth;
    public int BulletCount => _bulletCount;
    public int BulletDamageTotal => _bulletDamageTotal;
    public int PickupCount => _pickupCount;
    public void Visit(Player player)
    {
        _playerCount++;
        if (player.IsAlive)
        {
            _playerHealth += player.Health;
            _playerMaxHealth += 100;
        }
    }

    public void Visit(Zombie zombie)
    {
        _zombieCount++;
        _zombieHealth += zombie.Health;
    }

    public void Visit(Bullet bullet)
    {
        _bulletCount++;
        _bulletDamageTotal += bullet.Damage;
    }

    public void Visit(Pickup pickup)
    {
        _pickupCount++;
    }

    public void Reset()
    {
        _playerCount = 0;
        _playerHealth = 0;
        _playerMaxHealth = 0;
        _zombieCount = 0;
        _zombieHealth = 0;
        _bulletCount = 0;
        _bulletDamageTotal = 0;
        _pickupCount = 0;
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Players: {_playerCount}, Health: {_playerHealth}/{_playerMaxHealth}");
        sb.AppendLine($"Zombies: {_zombieCount}, Health: {_zombieHealth}");
        sb.AppendLine($"Bullets: {_bulletCount}, Damage: {_bulletDamageTotal}");
        sb.AppendLine($"Pickups: {_pickupCount}");
        return sb.ToString();
    }
}
