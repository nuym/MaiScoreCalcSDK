using System.Text.Json;
using System.Text.Json.Serialization;

namespace MaiScoreCalc;

public enum JudgeTiming
{
    TooFast,
    FastGood,
    FastGreat3rd,
    FastGreat2nd,
    FastGreat,
    FastPerfect2nd,
    FastPerfect,
    Critical,
    LatePerfect,
    LatePerfect2nd,
    LateGreat,
    LateGreat2nd,
    LateGreat3rd,
    LateGood,
    TooLate
}

public enum JudgeBox
{
    Miss,
    Good,
    Great,
    Perfect,
    Critical
}

public enum ScoreNoteType
{
    Tap,
    Hold,
    Slide,
    Break,
    TouchTap,
    TouchHold
}

public readonly record struct ChartNoteCounts(
    int Tap,
    int Hold,
    int Slide,
    int Break,
    int TouchTap = 0,
    int TouchHold = 0)
{
    public int TotalCount => Tap + Hold + Slide + Break + TouchTap + TouchHold;

    public static ChartNoteCounts FromLegacyNotes(IReadOnlyList<int> notes)
    {
        if (notes.Count < 4)
        {
            throw new ArgumentException("Legacy notes array must contain at least 4 items: tap, hold, slide, break.");
        }

        return new ChartNoteCounts(
            Tap: notes[0],
            Hold: notes[1],
            Slide: notes[2],
            Break: notes[3]);
    }
}

public readonly record struct JudgedNote(ScoreNoteType NoteType, JudgeTiming Timing);

public readonly record struct ScoreValue(uint NormalScore, uint BreakBonusScore)
{
    public uint TotalScore => NormalScore + BreakBonusScore;
}

public sealed record TheoryProjection(
    ChartNoteCounts NoteCounts,
    uint TheoreticalScore,
    uint TheoreticalDxScore,
    uint AllPerfectScore,
    uint BreakBonusScore,
    decimal MaxAchievement);

public sealed record AchievementEstimate(
    ChartNoteCounts NoteCounts,
    decimal TargetAchievement,
    decimal EstimatedAchievement,
    uint EstimatedScore,
    uint ApproximateDxScore,
    uint EstimatedNormalScore,
    uint EstimatedBreakBonusScore,
    uint TheoreticalScore,
    uint TheoreticalDxScore);

public sealed record ChartScoreSummary(
    ChartNoteCounts NoteCounts,
    uint TotalScore,
    uint BreakBonusScore,
    uint AllPerfectScore,
    uint AllPerfectPlusScore,
    uint DxScore,
    uint TheoryDxScore,
    decimal Achievement,
    decimal AchievementWithoutBreakBonus,
    decimal BreakAchievement,
    IReadOnlyDictionary<JudgeBox, int> JudgeCounts);

public static class MaiScoring
{
    private static readonly uint[] TapTable =
    [
        0, 250, 400, 400, 400, 500, 500, 500, 500, 500, 400, 400, 400, 250, 0
    ];

    private static readonly uint[] HoldTable =
    [
        0, 500, 800, 800, 800, 1000, 1000, 1000, 1000, 1000, 800, 800, 800, 500, 0
    ];

    private static readonly uint[] SlideTable =
    [
        0, 750, 1200, 1200, 1200, 1500, 1500, 1500, 1500, 1500, 1200, 1200, 1200, 750, 0
    ];

    private static readonly uint[] BreakTable =
    [
        0, 1000, 1250, 1500, 2000, 2500, 2500, 2500, 2500, 2500, 2000, 1500, 1250, 1000, 0
    ];

    private static readonly uint[] BreakBonusTable =
    [
        0, 30, 40, 40, 40, 50, 75, 100, 75, 50, 40, 40, 40, 30, 0
    ];

    public static uint GetNormalScore(ScoreNoteType noteType, JudgeTiming timing)
    {
        var index = (int)timing;
        return noteType switch
        {
            ScoreNoteType.Tap or ScoreNoteType.TouchTap => TapTable[index],
            ScoreNoteType.Hold or ScoreNoteType.TouchHold => HoldTable[index],
            ScoreNoteType.Slide => SlideTable[index],
            ScoreNoteType.Break => BreakTable[index],
            _ => throw new ArgumentOutOfRangeException(nameof(noteType), noteType, null)
        };
    }

    public static uint GetBreakBonusScore(JudgeTiming timing) => BreakBonusTable[(int)timing];

    public static ScoreValue GetScore(ScoreNoteType noteType, JudgeTiming timing)
    {
        var normal = GetNormalScore(noteType, timing);
        var bonus = noteType == ScoreNoteType.Break ? GetBreakBonusScore(timing) : 0U;
        return new ScoreValue(normal, bonus);
    }

    public static JudgeBox ToJudgeBox(JudgeTiming timing)
    {
        return timing switch
        {
            JudgeTiming.TooFast or JudgeTiming.TooLate => JudgeBox.Miss,
            JudgeTiming.FastGood or JudgeTiming.LateGood => JudgeBox.Good,
            JudgeTiming.FastGreat3rd or JudgeTiming.FastGreat2nd or JudgeTiming.FastGreat
                or JudgeTiming.LateGreat or JudgeTiming.LateGreat2nd or JudgeTiming.LateGreat3rd => JudgeBox.Great,
            JudgeTiming.FastPerfect2nd or JudgeTiming.FastPerfect or JudgeTiming.LatePerfect or JudgeTiming.LatePerfect2nd => JudgeBox.Perfect,
            JudgeTiming.Critical => JudgeBox.Critical,
            _ => throw new ArgumentOutOfRangeException(nameof(timing), timing, null)
        };
    }

    public static uint GetDxScore(JudgeTiming timing)
    {
        return ToJudgeBox(timing) switch
        {
            JudgeBox.Great => 1U,
            JudgeBox.Perfect => 2U,
            JudgeBox.Critical => 3U,
            _ => 0U
        };
    }

    public static TheoryProjection GetTheoryFromNotes(
        int tap,
        int hold,
        int slide,
        int breakCount,
        int touchTap = 0,
        int touchHold = 0)
    {
        var counts = new ChartNoteCounts(tap, hold, slide, breakCount, touchTap, touchHold);
        return GetTheoryFromNotes(counts);
    }

    public static TheoryProjection GetTheoryFromNotes(IReadOnlyList<int> legacyNotes)
        => GetTheoryFromNotes(ChartNoteCounts.FromLegacyNotes(legacyNotes));

    public static TheoryProjection GetTheoryFromNotes(ChartNoteCounts counts)
    {
        var summary = CalculateTheoretical(counts);
        return new TheoryProjection(
            counts,
            TheoreticalScore: summary.AllPerfectPlusScore,
            TheoreticalDxScore: summary.TheoryDxScore,
            AllPerfectScore: summary.AllPerfectScore,
            BreakBonusScore: summary.BreakBonusScore,
            MaxAchievement: summary.Achievement);
    }

    public static AchievementEstimate EstimateFromAchievement(
        IReadOnlyList<int> legacyNotes,
        decimal targetAchievement)
        => EstimateFromAchievement(ChartNoteCounts.FromLegacyNotes(legacyNotes), targetAchievement);

    public static AchievementEstimate EstimateFromAchievement(
        ChartNoteCounts counts,
        decimal targetAchievement)
    {
        var theory = CalculateTheoretical(counts);
        var maxAchievement = theory.Achievement;
        var clampedTarget = Clamp(targetAchievement, 0m, maxAchievement);
        var performanceRatio = maxAchievement == 0m ? 0m : clampedTarget / maxAchievement;

        var estimatedNormalScore = ClampToUInt(decimal.Round(theory.AllPerfectScore * performanceRatio, MidpointRounding.AwayFromZero));
        var estimatedBreakBonusScore = ClampToUInt(decimal.Round(theory.BreakBonusScore * performanceRatio, MidpointRounding.AwayFromZero));
        var estimatedDxScore = ClampToUInt(decimal.Round(theory.TheoryDxScore * performanceRatio, MidpointRounding.AwayFromZero));

        var estimatedAchievement = theory.AllPerfectScore == 0
            ? 0m
            : decimal.Divide(estimatedNormalScore * 100m, theory.AllPerfectScore);

        if (theory.BreakBonusScore > 0)
        {
            estimatedAchievement += decimal.Divide(estimatedBreakBonusScore, theory.BreakBonusScore);
        }

        return new AchievementEstimate(
            counts,
            TargetAchievement: targetAchievement,
            EstimatedAchievement: estimatedAchievement,
            EstimatedScore: estimatedNormalScore + estimatedBreakBonusScore,
            ApproximateDxScore: estimatedDxScore,
            EstimatedNormalScore: estimatedNormalScore,
            EstimatedBreakBonusScore: estimatedBreakBonusScore,
            TheoreticalScore: theory.AllPerfectPlusScore,
            TheoreticalDxScore: theory.TheoryDxScore);
    }

    public static ChartScoreSummary CalculateTheoretical(ChartNoteCounts counts)
    {
        var critical = JudgeTiming.Critical;
        var normalScore =
            (uint)counts.Tap * GetNormalScore(ScoreNoteType.Tap, critical) +
            (uint)counts.Hold * GetNormalScore(ScoreNoteType.Hold, critical) +
            (uint)counts.Slide * GetNormalScore(ScoreNoteType.Slide, critical) +
            (uint)counts.Break * GetNormalScore(ScoreNoteType.Break, critical) +
            (uint)counts.TouchTap * GetNormalScore(ScoreNoteType.TouchTap, critical) +
            (uint)counts.TouchHold * GetNormalScore(ScoreNoteType.TouchHold, critical);

        var breakBonus = (uint)counts.Break * GetBreakBonusScore(critical);
        var theoryDx = (uint)counts.TotalCount * 3U;

        return new ChartScoreSummary(
            counts,
            TotalScore: normalScore + breakBonus,
            BreakBonusScore: breakBonus,
            AllPerfectScore: normalScore,
            AllPerfectPlusScore: normalScore + breakBonus,
            DxScore: theoryDx,
            TheoryDxScore: theoryDx,
            Achievement: breakBonus == 0 ? 100.0m : 101.0m,
            AchievementWithoutBreakBonus: 100.0m,
            BreakAchievement: breakBonus == 0 ? 0.0m : 1.0m,
            JudgeCounts: CreateEmptyJudgeCountMap());
    }

    public static ChartScoreSummary Calculate(ChartNoteCounts counts, IEnumerable<JudgedNote> judgedNotes)
    {
        uint normalScore = 0;
        uint breakBonusScore = 0;
        uint dxScore = 0;
        var judgeCounts = CreateEmptyJudgeCountMap();

        foreach (var judgedNote in judgedNotes)
        {
            var score = GetScore(judgedNote.NoteType, judgedNote.Timing);
            normalScore += score.NormalScore;
            breakBonusScore += score.BreakBonusScore;
            dxScore += GetDxScore(judgedNote.Timing);
            judgeCounts[ToJudgeBox(judgedNote.Timing)]++;
        }

        var theoretical = CalculateTheoretical(counts);
        var achievementWithoutBreakBonus = theoretical.AllPerfectScore == 0
            ? 0.0m
            : decimal.Divide(normalScore * 100m, theoretical.AllPerfectScore);
        var breakAchievement = theoretical.BreakBonusScore == 0
            ? 0.0m
            : decimal.Divide(breakBonusScore, theoretical.BreakBonusScore);

        return new ChartScoreSummary(
            counts,
            TotalScore: normalScore + breakBonusScore,
            BreakBonusScore: breakBonusScore,
            AllPerfectScore: theoretical.AllPerfectScore,
            AllPerfectPlusScore: theoretical.AllPerfectPlusScore,
            DxScore: dxScore,
            TheoryDxScore: theoretical.TheoryDxScore,
            Achievement: achievementWithoutBreakBonus + breakAchievement,
            AchievementWithoutBreakBonus: achievementWithoutBreakBonus,
            BreakAchievement: breakAchievement,
            JudgeCounts: judgeCounts);
    }

    private static decimal Clamp(decimal value, decimal min, decimal max)
        => value < min ? min : value > max ? max : value;

    private static uint ClampToUInt(decimal value)
    {
        if (value <= 0m)
        {
            return 0U;
        }

        if (value >= uint.MaxValue)
        {
            return uint.MaxValue;
        }

        return (uint)value;
    }

    private static Dictionary<JudgeBox, int> CreateEmptyJudgeCountMap()
    {
        return new Dictionary<JudgeBox, int>
        {
            [JudgeBox.Miss] = 0,
            [JudgeBox.Good] = 0,
            [JudgeBox.Great] = 0,
            [JudgeBox.Perfect] = 0,
            [JudgeBox.Critical] = 0
        };
    }
}

public sealed record MusicDataChart(
    [property: JsonPropertyName("notes")] int[] Notes,
    [property: JsonPropertyName("charter")] string Charter)
{
    public ChartNoteCounts ToNoteCounts() => ChartNoteCounts.FromLegacyNotes(Notes);
}

public sealed record MusicDataEntry(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("charts")] List<MusicDataChart> Charts);

public static class MusicDataRepository
{
    public static IReadOnlyList<MusicDataEntry> Load(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var data = JsonSerializer.Deserialize<List<MusicDataEntry>>(stream, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            return data ?? [];
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Failed to parse music data file '{path}'. The JSON content appears to be incomplete or malformed.", ex);
        }
    }

    public static MusicDataEntry? FindById(IReadOnlyList<MusicDataEntry> entries, string id)
        => entries.FirstOrDefault(entry => string.Equals(entry.Id, id, StringComparison.OrdinalIgnoreCase));
}
