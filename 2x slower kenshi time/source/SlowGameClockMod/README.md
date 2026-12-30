original README goes as follows:

# Slow Game Clock — 2× variant

A MeitouClient C# code mod for **2× longer in-game days**. It does not ship or replace MeitouClient, the launcher, or any game DLLs.

## What you need

- .NET 11 SDK.
- Internet access for the first build, so NuGet can download `Meitou.References` 0.54.0.
- No Meitou source checkout, locally compiled game, decompiled launcher, or copied game DLLs are required to compile this project.

The project references the official `Meitou.References` package for game version 0.54.0. It is a compile-time reference pack: it gives the C# compiler the Meitou API and Harmony types, but the package's reference assemblies are not copied into the mod. When the mod runs, Meitou supplies its own assemblies. This build has previously loaded under Meitou 0.55.0; the manifest keeps the minimum at 0.54.0.

## Build on CachyOS

Open a terminal in this folder and run:

```bash
dotnet build -c Release
```

The output is:

```text
bin/Release/net11.0/SlowGameClock.dll
bin/Release/net11.0/meitou.json
bin/Release/net11.0/SlowGameClock.mod
```

The companion `SlowGameClock.mod` in this source package is a 46-byte empty FCS-format file, not a zero-byte placeholder. Keep it as supplied; Meitou 0.55 rejected the previous zero-byte file as `DataFileNotLoaded`.

## Install

In the Kenshi installation's `mods` directory, create a folder named `SlowGameClock`:

```text
<Kenshi>/mods/SlowGameClock/
```

Copy these three files into it:

```text
bin/Release/net11.0/SlowGameClock.dll
bin/Release/net11.0/meitou.json
bin/Release/net11.0/SlowGameClock.mod
```

Do **not** copy `MeitouClient.dll`, `Meitou.Simulation.dll`, `0Harmony.dll`, or any other Meitou dependencies. The game provides them.

Enable `SlowGameClock` in the Meitou launcher and start the game.

## What this variant does

At initialization it scans only the two Meitou engine assemblies `Meitou.Simulation` and `MeitouClient`. It finds compiled methods whose IL contains numeric literals matching engine constants with these field names:

| Engine constant field | Rewrite | Intended effect |
|---|---:|---|
| `SecondsPerGameHour` | `value * 2` | Calendar and world-hour conversions advance twice as slowly |
| `HoursPerTick` | `value / 2` | Tick-to-game-hour conversions agree with the slower calendar |
| `GameHoursPerSecond` | `value / 2` | If this field exists in the client build, need/game-hour updates use the slower clock |
| `CorpseTicks` | `value * 2` | Precomputed tick threshold remains equivalent to the longer calendar |

The code also scales `WaveSet.SecondsPerGameHour` (which has the same field name) by two. That is intended to keep water/foliage animation cycles at approximately their previous real-time speed even though the calendar advances more slowly.

The prototype does **not** change simulation tick frequency, movement, combat, or real-time character update cadence.

## Expected timing

At 1× simulation speed, a full in-game day should take about **1 hour 27 minutes 16 seconds** (twice the original 43 minutes 38 seconds).

At 2× simulation speed, a full in-game day should take about **43 minutes 38 seconds**.

For a quick check at 2× simulation speed, 10 in-game minutes should take about **18.18 real seconds**.

## Important scope and caveats

- Only the Meitou engine assemblies listed above are scanned. Third-party code-mod DLLs are deliberately not rewritten.
- Third-party mods which read `world.GameHours` should naturally observe the slower clock. A third-party code mod that inlines its own tick-to-hour conversion may need its own compatibility patch.
- The scanner rewrites exact numeric literals in Meitou methods. Equal numeric literals could theoretically be used for an unrelated calculation; every modified method and literal count is written to the Meitou log so the first test can be audited.
- The prototype targets the Meitou 0.54 API reference pack and declares a minimum game version of 0.54.0. It has previously loaded under Meitou 0.55.0, but future releases may change internal methods or constants.
- In the supplied Meitou 0.55 test log, 29 methods patched and one method (`StatusEffects.Shown`) failed with a `NullReferenceException`. Recheck the log after updating; do not assume every release has identical patch results.
- Meitou's documentation notes that Harmony patching on Linux/macOS has not been tested. The mod logs individual patch failures and stops initialization if required clock constants or candidate methods are not found.
- Keep a backup of your save before testing. Disable this mod before loading a save if the clock or gameplay timing behaves incorrectly.

## Configuration

For a different time scale, edit this line in `TimeConstantPatcher.cs`:

```csharp
private const double TimeMultiplier = 2.0;
```

Examples: `1.5` = 1.5× longer days; `2.0` = twice as long; `3.0` = three times as long; `4.0` = four times as long.
