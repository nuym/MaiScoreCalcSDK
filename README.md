# MaiScoreCalc

`MaiScoreCalc` is a small SDK for calculating:

- theoretical score from chart note counts
- theoretical DX score from chart note counts
- approximate score and DX score from a target achievement value

The scoring tables in this package are based on the reversed game logic already referenced in this repository.

## Install

```bash
dotnet add package MaiScoreCalc
```

## Quick Start

```csharp
using MaiScoreCalc;

var notes = new[] { 320, 1, 3, 2 }; // tap, hold, slide, break

var theory = MaiScoring.GetTheoryFromNotes(notes);

Console.WriteLine(theory.TheoreticalScore);   // 170700
Console.WriteLine(theory.TheoreticalDxScore); // 978
Console.WriteLine(theory.MaxAchievement);     // 101.0
```

## Supported Note Counts

Legacy 4-value format:

```csharp
var notes = new[] { tap, hold, slide, breakCount };
```

Extended format:

```csharp
var counts = new ChartNoteCounts(
    Tap: 320,
    Hold: 1,
    Slide: 3,
    Break: 2,
    TouchTap: 0,
    TouchHold: 0);
```

Scoring behavior:

- `TouchTap` uses the same score table as `Tap`
- `TouchHold` uses the same score table as `Hold`
- `Break` includes both normal score and break bonus score

## API

### 1. Generate theoretical score and DX score from notes

```csharp
var theory = MaiScoring.GetTheoryFromNotes(320, 1, 3, 2);
```

or

```csharp
var theory = MaiScoring.GetTheoryFromNotes(new[] { 320, 1, 3, 2 });
```

or

```csharp
var theory = MaiScoring.GetTheoryFromNotes(counts);
```

Returns `TheoryProjection`:

```csharp
theory.TheoreticalScore
theory.TheoreticalDxScore
theory.AllPerfectScore
theory.BreakBonusScore
theory.MaxAchievement
```

### 2. Estimate close score and DX score from achievement

```csharp
var estimate = MaiScoring.EstimateFromAchievement(new[] { 320, 1, 3, 2 }, 98.2747m);
```

or

```csharp
var estimate = MaiScoring.EstimateFromAchievement(counts, 98.2747m);
```

Returns `AchievementEstimate`:

```csharp
estimate.TargetAchievement
estimate.EstimatedAchievement
estimate.EstimatedScore
estimate.ApproximateDxScore
estimate.EstimatedNormalScore
estimate.EstimatedBreakBonusScore
estimate.TheoreticalScore
estimate.TheoreticalDxScore
```

Important:

- this method is an approximation
- achievement alone cannot uniquely reconstruct the original judge distribution
- `EstimatedScore` is an approximate score reconstructed from achievement
- `ApproximateDxScore` is only a heuristic estimate and is not an exact DX reconstruction
- if you need accurate DX score, you must provide judge distribution or per-note judge results

## Full Calculation API

If you already have per-note judge results, use:

```csharp
var result = MaiScoring.Calculate(counts, judgedNotes);
```

Example:

```csharp
var judgedNotes = new List<JudgedNote>
{
    new(ScoreNoteType.Tap, JudgeTiming.Critical),
    new(ScoreNoteType.Hold, JudgeTiming.FastPerfect),
    new(ScoreNoteType.Break, JudgeTiming.FastGreat),
};

var result = MaiScoring.Calculate(counts, judgedNotes);
```

## Pack For NuGet

Create the package:

```bash
dotnet pack -c Release
```

The generated package will be in:

```text
bin/Release
```

Usually you will get:

- `MaiScoreCalc.0.1.0.nupkg`
- `MaiScoreCalc.0.1.0.snupkg`

## Push To NuGet

Push the main package:

```bash
dotnet nuget push bin/Release/MaiScoreCalc.0.1.0.nupkg --api-key YOUR_NUGET_API_KEY --source https://api.nuget.org/v3/index.json
```

Optional symbol package:

```bash
dotnet nuget push bin/Release/MaiScoreCalc.0.1.0.snupkg --api-key YOUR_NUGET_API_KEY --source https://api.nuget.org/v3/index.json
```

## Versioning

Update the version in `MaiScoreCalc.csproj` before packing:

```xml
<Version>0.1.0</Version>
```

Suggested rules:

- bug fix: `0.1.1`
- backward-compatible feature: `0.2.0`
- breaking change: `1.0.0`

## Notes

- current target framework is `net9.0`
- if you want broader NuGet compatibility, consider changing to `netstandard2.0`, `net8.0`, or multi-targeting
- if you want, this repository can also be split into:
  - SDK library project
  - sample console project
  - test project
