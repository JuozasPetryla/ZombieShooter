# Flyweight: greitaveikos ir atminties sąnaudų palyginimas

Užfiksuota 2026-12-08 vykdant `FlyweightBenchmarks` su BenchmarkDotNet 0.15.8, .NET 10.0.13, Windows 11 x64 ir AMD Ryzen 5 5600. Tai istorinio matavimo duomenys; pakartotinio paleidimo rezultatai gali skirtis.

## Eksperimentas

1. Sukuriamas `ZombieArchetype` su Walker tipo zombio parametrais ir iš anksto užpildoma `ZombieFlyweightFactory` talpykla.
2. `WithoutFlyweight` sukuria `OriginalZombie` objektų masyvą. Kiekvienas zombis atskirai saugo `Kind`, `Speed` ir `XpReward` reikšmes.
3. `WithFlyweight` sukuria `Zombie` objektų masyvą. Zombiai bendrina `IZombieFlyweight` objektą pagal `(Kind, Speed, XpReward)` raktą.
4. Abiem atvejais kiekvienam zombiui perduodama gilioji archetipo kopija (`_archetype.Clone()`). Matuojamas 1 000, 10 000, 100 000 ir 1 000 000 objektų sukūrimas.

Bendrinama būsena yra nekintama. Gyvybės, pozicija ir `AttackProfile` lieka individualūs kiekvienam zombiui. Judėjimo skaičiavimą atlieka `ZombieFlyweight.Move()`.

## Greitaveikos ir atminties sąnaudos

Faktiniai BenchmarkDotNet rezultatai (`Mean`, `Allocated`):

| Zombių skaičius | Be Flyweight (µs) | Su Flyweight (µs) | Trukmės pokytis | Be Flyweight (KB) | Su Flyweight (KB) |
|---:|---:|---:|---:|---:|---:|
| 1 000 | 14,00 | 19,47 | +39,07 % | 156,27 | 156,27 |
| 10 000 | 198,31 | 245,97 | +24,03 % | 1 562,52 | 1 562,52 |
| 100 000 | 15 444,47 | 15 784,46 | +2,20 % | 15 625,17 | 15 625,17 |
| 1 000 000 | 196 173,64 | 208 153,07 | +6,11 % | 156 250,96 | 156 250,93 |

Visais atvejais `Alloc Ratio` yra 1,00. Flyweight realizacija šiame eksperimente reikšmingai nesumažino paskirtos atminties, o objektų sukūrimo trukmė padidėjo. Papildomas kreipinys į `ConcurrentDictionary` talpyklą gali paaiškinti dalį greitaveikos skirtumo.

Trys bendrinami laukai sudaro nedidelę objekto dalį, todėl nuorodos naudojimas vietoje jų dėl objektų lygiavimo gali nesumažinti faktinio objekto dydžio. Be to, abiem atvejais kuriamos archetipo ir `AttackProfile` kopijos. `Allocated` apima visas operacijos metu atliktas alokacijas, o ne vien ilgalaikę zombių užimamą atmintį. Talpyklos pradinis sukūrimas ir zombių judėjimo greitaveika šiame eksperimente nematuojami.

## Pakartojimas ir gynimas

Benchmark projekto `Program.cs` faile pasirinkti:

```csharp
BenchmarkRunner.Run<FlyweightBenchmarks>();
```

```sh
dotnet run -c Release --project benchmarks/ZombieShooter.Benchmarks
dotnet run --project tests/ZombieShooter.Core.Tests
```

Demonstracijai sukurti du tos pačios rūšies ir bangos zombius bei patikrinti `ReferenceEquals(zombie1.Flyweight, zombie2.Flyweight)` – rezultatas turi būti `true`. Skirtingos rūšies arba skirtingus talpyklos rakto parametrus turintys zombiai naudoja skirtingus Flyweight objektus. Pakeitus vieno zombio gyvybes ar atakos parametrus, kito zombio būsena nepasikeičia. Tai patvirtina bendrinamos ir individualios būsenos atskyrimą, nors šiame matavime atminties sutaupymas nereikšmingas.
