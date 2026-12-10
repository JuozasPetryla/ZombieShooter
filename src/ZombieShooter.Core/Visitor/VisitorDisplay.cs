using System.Numerics;

namespace ZombieShooter.Core.Visitor;

//  Display of all Visitor classes by a toggle.
public sealed class VisitorDisplay
{
    private readonly EntityStatsVisitor _statsVisitor = new();
    private readonly EntityProximityVisitor _proximityVisitor;
    private readonly EntityDebuggingVisitor _debuggingVisitor = new();
    private bool _isVisible;
    private Vector2 _targetPosition;
    public bool IsVisible
    {
        get => _isVisible;
        set => _isVisible = value;
    }

    public VisitorDisplay()
    {
        _proximityVisitor = new EntityProximityVisitor(Vector2.Zero, 200f);
    }

    public void CollectData(IEnumerable<Entity> allEntities, Vector2 playerPosition)
    {
        _targetPosition = playerPosition;
        _proximityVisitor.SetTargetPosition(playerPosition);
        _statsVisitor.Reset();
        _debuggingVisitor.Clear();
        _proximityVisitor.Clear();
        var entityList = allEntities.ToList();
        foreach (var entity in entityList)
        {
            entity.Accept(_statsVisitor);
            entity.Accept(_debuggingVisitor);
            entity.Accept(_proximityVisitor);
        }
    }

    public IReadOnlyList<string> GetDisplayLines()
    {
        var lines = new List<string>();
        lines.Add("-----ENTITY STATISTICS------------------------------");
        var statsLines = _statsVisitor.ToString().Split('\n');
        foreach (var line in statsLines)
        {
            if (!string.IsNullOrWhiteSpace(line))   lines.Add($"  {line.Trim().PadRight(47)}  ");
        }
        lines.Add("-----NEARBY ENTITIES--------------------------------");
        var nearbyCount = _proximityVisitor.NearbyEntities.Count;
        if (nearbyCount == 0) lines.Add("  No entities nearby│");
        else
        {
            lines.Add($"  Found: {nearbyCount} entities nearby          ");
            foreach (var entity in _proximityVisitor.NearbyEntities.Take(5))
            {
                string label = entity switch
                {
                    Player p => $"Player {p.Id} (HP:{p.Health})",
                    Zombie z => $"Zombie {z.Id} ({z.Kind})",
                    Bullet b => $"Bullet {b.Id} (DMG:{b.Damage})",
                    Pickup pk => $"Pickup {pk.Id} ({pk.Kind})",
                    _ => $"Entity {entity.Id}"
                };
                lines.Add($"   • {label.PadRight(36)}  ");
            }
            if (nearbyCount > 5)
                lines.Add($"  ... and {nearbyCount - 5} more");
        }
        lines.Add("-----DETAILED ENTITY INFO --------------------------");
        var debugLines = _debuggingVisitor.DebugInfo;
        if (debugLines.Count == 0) lines.Add("  No entities to display");
        else
        {
            int displayCount = Math.Min(debugLines.Count, 8);
            foreach (var line in debugLines.Take(displayCount))
            {
                string truncated = line.Length > 51 ? line[..48] + "..." : line;
                lines.Add($"  {truncated.PadRight(48)}  ");
            }
            if (debugLines.Count > displayCount)
                lines.Add($"  ... +{debugLines.Count - displayCount} more entities");
        }
        lines.Add("Press F4 to toggle display");
        return lines.AsReadOnly();
    }

    public void Reset()
    {
        _isVisible = false;
        _statsVisitor.Reset();
        _debuggingVisitor.Clear();
        _proximityVisitor.Clear();
    }
}
