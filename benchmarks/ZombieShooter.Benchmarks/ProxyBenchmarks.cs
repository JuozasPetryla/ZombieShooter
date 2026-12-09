using BenchmarkDotNet.Attributes;
using ZombieShooter.Core;
using ZombieShooter.Core.Commands;

namespace ZombieShooter.Benchmarks;

[MemoryDiagnoser]
public class ProxyBenchmarks
{
    private IGameAccess _direct = null!;
    private IGameAccess _security = null!;
    private IGameAccess _logging = null!;
    private IGameAccess _lazy = null!;

    private IGameCommand _command = null!;

    [GlobalSetup]
    public void Setup()
    {
        _direct = new GameFacade();

        _security = new SecurityGameProxy(
            new GameFacade(), isAdmin: false);

        _logging = new LoggingGameProxy(
            new GameFacade(), _ => { });

        _lazy = new LazyGameProxy(
            () => new GameFacade());

        // Initialize Lazy Proxy before measuring.
        _ = _lazy.Session;

        _command = new ReloadCommand(
            _direct.Session.Players[0].Id);
    }

    [Benchmark(Baseline = true)]
    public bool Direct()
    {
        bool result = _direct.Queue(_command);
        _direct.Session.DiscardPendingCommands();
        return result;
    }

    [Benchmark]
    public bool Security()
    {
        bool result = _security.Queue(_command);
        _security.Session.DiscardPendingCommands();
        return result;
    }

    [Benchmark]
    public bool Logging()
    {
        bool result = _logging.Queue(_command);
        _logging.Session.DiscardPendingCommands();
        return result;
    }

    [Benchmark]
    public bool Lazy()
    {
        bool result = _lazy.Queue(_command);
        _lazy.Session.DiscardPendingCommands();
        return result;
    }
}