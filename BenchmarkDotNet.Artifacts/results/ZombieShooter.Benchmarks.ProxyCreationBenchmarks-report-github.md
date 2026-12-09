```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26300.10248)
AMD Ryzen 5 5600 3.50GHz, 1 CPU, 12 logical and 6 physical cores
.NET SDK 10.0.402
  [Host]     : .NET 10.0.13 (10.0.13, 10.0.1326.50504), X64 RyuJIT x86-64-v3
  DefaultJob : .NET 10.0.13 (10.0.13, 10.0.1326.50504), X64 RyuJIT x86-64-v3


```
| Method           | Mean       | Error     | StdDev    | Ratio | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|----------------- |-----------:|----------:|----------:|------:|--------:|-------:|-------:|----------:|------------:|
| DirectCreation   | 551.058 ns | 9.5129 ns | 8.8983 ns |  1.00 |    0.02 | 0.1497 | 0.0010 |    2512 B |        1.00 |
| SecurityCreation | 530.193 ns | 6.5064 ns | 6.0861 ns |  0.96 |    0.02 | 0.1516 | 0.0010 |    2544 B |        1.01 |
| LoggingCreation  | 529.389 ns | 6.7214 ns | 6.2872 ns |  0.96 |    0.02 | 0.1516 | 0.0010 |    2544 B |        1.01 |
| LazyBeforeAccess |   9.313 ns | 0.1338 ns | 0.1251 ns |  0.02 |    0.00 | 0.0057 |      - |      96 B |        0.04 |
| LazyAfterAccess  | 553.093 ns | 7.6483 ns | 7.1542 ns |  1.00 |    0.02 | 0.1554 | 0.0010 |    2608 B |        1.04 |
