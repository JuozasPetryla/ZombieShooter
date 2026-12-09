using BenchmarkDotNet.Running;
using ZombieShooter.Benchmarks;

BenchmarkRunner.Run<ProxyBenchmarks>();
BenchmarkRunner.Run<ProxyCreationBenchmarks>();