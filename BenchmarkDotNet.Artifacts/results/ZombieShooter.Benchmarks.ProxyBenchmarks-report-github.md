```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10248)
AMD Ryzen 5 5600 3.50GHz, 1 CPU, 12 logical and 6 physical cores
.NET SDK 10.0.402
  [Host]     : .NET 10.0.13 (10.0.13, 10.0.1326.50504), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.13 (10.0.13, 10.0.1326.50504), X64 RyuJIT x86-64-v3


```
| Method   | Mean     | Error    | StdDev   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|--------- |---------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| Direct   | 15.71 ns | 0.298 ns | 0.248 ns |  1.00 |    0.02 |      - |         - |          NA |
| Security | 17.41 ns | 0.146 ns | 0.137 ns |  1.11 |    0.02 |      - |         - |          NA |
| Logging  | 57.84 ns | 0.649 ns | 0.607 ns |  3.68 |    0.07 | 0.0072 |     120 B |          NA |
| Lazy     | 20.36 ns | 0.149 ns | 0.140 ns |  1.30 |    0.02 |      - |         - |          NA |
