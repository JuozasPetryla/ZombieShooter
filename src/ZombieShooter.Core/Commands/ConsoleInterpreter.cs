namespace ZombieShooter.Core.Commands;

internal sealed class ConsoleContext(int playerId, Func<IGameCommand, bool> queue)
{
    public int PlayerId { get; } = playerId;
    public int Queued { get; private set; }

    public bool Submit(IGameCommand command)
    {
        if (!queue(command)) return false;
        Queued++;
        return true;
    }
}

internal interface IConsoleExpression
{
    bool Interpret(ConsoleContext context);
}

internal sealed class ReloadExpression : IConsoleExpression
{
    public bool Interpret(ConsoleContext context) => context.Submit(new ReloadCommand(context.PlayerId));
}

internal sealed class WeaponExpression(WeaponKind kind) : IConsoleExpression
{
    public bool Interpret(ConsoleContext context) => context.Submit(kind == WeaponKind.Shotgun
        ? new GrantShotgunCommand(context.PlayerId)
        : new SelectWeaponCommand(context.PlayerId, kind));
}

internal sealed class GodModeExpression : IConsoleExpression
{
    public bool Interpret(ConsoleContext context) => context.Submit(new ToggleGodModeCommand(context.PlayerId));
}

internal sealed class UndoExpression : IConsoleExpression
{
    public bool Interpret(ConsoleContext context) => context.Submit(new UndoCommand(context.PlayerId));
}

internal sealed class ThenExpression(IConsoleExpression first, IConsoleExpression next) : IConsoleExpression
{
    public bool Interpret(ConsoleContext context) => first.Interpret(context) && next.Interpret(context);
}

public static class ConsoleInterpreter
{
    public const int MaxLength = 96;
    public const string Usage = "RELOAD / UNDO / WEAPON PISTOL / WEAPON SHOTGUN / GOD MODE";

    // line = action { "then" action }. Parse the whole line before queueing anything.
    public static string Execute(string line, int playerId, Func<IGameCommand, bool> queue)
    {
        if (line.Length > MaxLength) return "LINE TOO LONG";
        var words = line.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        int index = 0;
        var expression = ReadAction(words, ref index);
        while (expression is not null && index < words.Length)
        {
            if (words[index++] != "then") return "EXPECTED THEN";
            var next = ReadAction(words, ref index);
            if (next is null) return "EXPECTED COMMAND";
            expression = new ThenExpression(expression, next);
        }
        if (expression is null) return "EXPECTED COMMAND";
        var context = new ConsoleContext(playerId, queue);
        return expression.Interpret(context)
            ? string.Empty
            : $"SUBMITTED {context.Queued} / COMMAND QUEUE UNAVAILABLE";
    }

    // Both local execution and server snapshots deliver these player-specific events.
    public static string? Describe(GameEvent message) => message.Name switch
    {
        "ReloadStarted" => "RELOAD STARTED",
        "ReloadCompleted" => "RELOAD COMPLETE",
        "MagazineFull" => "RELOAD / MAGAZINE ALREADY FULL",
        "AlreadyReloading" => "RELOAD ALREADY IN PROGRESS",
        "ReloadUnavailable" => "RELOAD UNAVAILABLE",
        "ShotgunGranted" => "SHOTGUN GRANTED / FULL MAGAZINE",
        "GodModeChanged" => message.Value == 1 ? "GOD MODE ON / INFINITE HEALTH" : "GOD MODE OFF",
        "WeaponSelected" => $"{(WeaponKind)message.Value} EQUIPPED".ToUpperInvariant(),
        "AlreadyEquipped" => $"{(WeaponKind)message.Value} ALREADY EQUIPPED".ToUpperInvariant(),
        "ShotgunUnavailable" => "SHOTGUN UNAVAILABLE / ENTER WEAPON SHOTGUN TO GET ONE",
        "UnknownWeapon" => "UNKNOWN WEAPON",
        "ActionUndone" => "LAST ACTION UNDONE",
        "NothingToUndo" => "UNDO / NO REVERSIBLE ACTION",
        "PlayerUnavailable" => "PLAYER UNAVAILABLE",
        "WaitingForPlayers" => "ACTION SKIPPED / WAITING FOR SECOND PLAYER",
        "QueueUnavailable" => "ACTION SKIPPED / COMMAND QUEUE UNAVAILABLE",
        _ => null
    };

    private static IConsoleExpression? ReadAction(string[] words, ref int index)
    {
        if (index >= words.Length) return null;
        return words[index++] switch
        {
            "reload" => new ReloadExpression(),
            "god" when index < words.Length && words[index++] == "mode" => new GodModeExpression(),
            "undo" => new UndoExpression(),
            "weapon" when index < words.Length => words[index++] switch
            {
                "pistol" => new WeaponExpression(WeaponKind.Pistol),
                "shotgun" => new WeaponExpression(WeaponKind.Shotgun),
                _ => null
            },
            _ => null
        };
    }
}
