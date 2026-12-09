using BenchmarkDotNet.Attributes;
using ZombieShooter.Core;

namespace ZombieShooter.Benchmarks;

[MemoryDiagnoser]
public class ProxyCreationBenchmarks
{
    [Benchmark(Baseline = true)]
    public IGameAccess DirectCreation()
    {
        return new GameFacade();
    }

    [Benchmark]
    public IGameAccess SecurityCreation()
    {
        return new SecurityGameProxy(
            new GameFacade(), isAdmin: false);
    }

    [Benchmark]
    public IGameAccess LoggingCreation()
    {
        return new LoggingGameProxy(
            new GameFacade(), _ => { });
    }

    [Benchmark]
    public IGameAccess LazyBeforeAccess()
    {
        return new LazyGameProxy(
            () => new GameFacade());
    }

    [Benchmark]
    public IGameAccess LazyAfterAccess()
    {
        var proxy = new LazyGameProxy(
            () => new GameFacade());

        _ = proxy.Session;

        return proxy;
    }
}