# Proxy: greitaveikos ir atminties sąnaudų palyginimas

Užfiksuoti `ProxyBenchmarks` ir `ProxyCreationBenchmarks` matavimo rezultatai, gauti naudojant BenchmarkDotNet. Tai istorinio matavimo duomenys; pakartotinio paleidimo rezultatai gali skirtis.

## Eksperimentas

`GameFacade` ir trys Proxy realizacijos įgyvendina bendrą `IGameAccess` sąsają:

- `SecurityGameProxy` (security) tikrina, ar leidžiama pateikti specialias komandas (`ToggleGodModeCommand`, `GrantShotgunCommand`).
- `LoggingGameProxy` (added functionality) registruoja komandos tipą, žaidėjo identifikatorių ir komandos priėmimo rezultatą.
- `LazyGameProxy` (delayed creation) naudoja `Lazy<IGameAccess>` ir sukuria tikrąjį objektą pirmojo kreipinio metu.

Pirmajame eksperimente kiekvienai realizacijai pateikiama ta pati `ReloadCommand` komanda ir išvaloma laukiančių komandų eilė. Lazy Proxy inicializuojamas prieš matavimą. Logging Proxy perduodamas tuščias registravimo metodas, todėl matuojamas pranešimo formavimas, bet ne išvestis į terminalą.

Antrajame eksperimente matuojamas tiesioginio objekto ir Proxy objektų sukūrimas. Lazy Proxy matuojamas atskirai prieš pirmą kreipinį ir po jo.

## Operacijų vykdymo sąnaudos

| Realizacija | Trukmė (ns) | Ratio | Trukmės pokytis | Paskirta atmintis (B) |
|---|---:|---:|---:|---:|
| Direct | 15,71 | 1,00 | – | 0 |
| Security | 17,41 | 1,11 | +10,82 % | 0 |
| Logging | 57,84 | 3,68 | +268,17 % | 120 |
| Lazy | 20,36 | 1,30 | +29,60 % | 0 |

Security ir Lazy realizacijos padidina operacijos trukmę, tačiau papildomos atminties nealokavo. Logging realizacija trunka 3,68 karto ilgiau ir alokuoja 120 B dėl tekstinio pranešimo formavimo. Absoliutūs trukmės skirtumai yra nedideli, tačiau viso žaidimo greitaveika šiame eksperimente nematuojama.

## Objektų sukūrimo sąnaudos

| Realizacija | Trukmė (ns) | Trukmės pokytis | Paskirta atmintis (B) | Atminties pokytis |
|---|---:|---:|---:|---:|
| DirectCreation | 551,058 | – | 2 512 | – |
| SecurityCreation | 530,193 | −3,79 % | 2 544 | +1,27 % |
| LoggingCreation | 529,389 | −3,93 % | 2 544 | +1,27 % |
| LazyBeforeAccess | 9,313 | −98,31 % | 96 | −96,18 % |
| LazyAfterAccess | 553,093 | +0,37 % | 2 608 | +3,82 % |

Security ir Logging Proxy sukūrimas papildomai alokuoja po 32 B. Iš nedidelių išmatuotų trukmės skirtumų negalima teigti, kad šios realizacijos pagreitina tikrojo objekto sukūrimą.

Lazy Proxy iki pirmojo kreipinio alokuoja tik 96 B, nes `GameFacade` dar nesukuriamas. Po pirmojo kreipinio bendra alokuota atmintis padidėja 96 B, palyginti su tiesiogine realizacija. Taigi Lazy Proxy atideda resursų naudojimą, o ne sumažina paties `GameFacade` sukūrimo sąnaudas.

`Allocated` rodo operacijos metu alokuotą, o ne ilgalaikę objektų užimamą atmintį. Pirmojo eksperimento rezultatai apima komandos pateikimą ir eilės išvalymą, bet ne komandos įvykdymą ar faktinę žurnalo išvestį.

## Pakartojimas ir gynimas

Benchmark projekto `Program.cs` faile pasirinkti:

```csharp
BenchmarkRunner.Run<ProxyBenchmarks>();
BenchmarkRunner.Run<ProxyCreationBenchmarks>();
```

```sh
dotnet run -c Release --project benchmarks/ZombieShooter.Benchmarks
dotnet run --project tests/ZombieShooter.Core.Tests
```

Demonstracijai `ZombieShooterGame.Restart()` metode pakeisti `_facade` realizaciją. Security variantas:

```csharp
_facade = new SecurityGameProxy(
    GameFacade.CreatePreset(_preset, _playerCount, Environment.TickCount),
    isAdmin: false);
```

Singleplayer režimu per F1 konsolę pateikti `god mode` arba `weapon shotgun` komandas. Pakeitus `isAdmin` į `true`, specialios komandos leidžiamos.

Added functionality variantas:

```csharp
_facade = new LoggingGameProxy(
    GameFacade.CreatePreset(_preset, _playerCount, Environment.TickCount));
```

Pateikus komandą, terminale registruojamas jos priėmimo rezultatas. Konsolės išvesčiai projekto `OutputType` turi būti `Exe`.

Delayed creation variantas:

```csharp
var lazyProxy = new LazyGameProxy(() =>
    GameFacade.CreatePreset(_preset, _playerCount, Environment.TickCount));
Console.WriteLine(lazyProxy.IsCreated); // False
_facade = lazyProxy;
_session = _facade.Session;
Console.WriteLine(lazyProxy.IsCreated); // True
```

Šis fragmentas pakeičia ir įprastą `_session` priskyrimą. Pakartotiniai kreipiniai naudoja tą patį sukurtą objektą. Dabartiniame kliente `Session` pasiekiama iš karto po Proxy sukūrimo, todėl praktinis atidėjimas trumpas.

Visos realizacijos keičiamos nekeičiant `IGameAccess` sąsajos ar `GameFacade` logikos. Security Proxy demonstruoja komandų prieigos kontrolę, bet nėra visavertė autentifikavimo sistema; multiplayer komandų kelias šio Proxy nenaudoja.
