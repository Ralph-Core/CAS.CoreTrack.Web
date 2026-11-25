namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>One template section as scored: its weight as a percentage (30 = 30%) and its criterion scores.</summary>
public sealed record ScoredSection(decimal Percentage, IReadOnlyList<decimal> Scores);

/// <summary>A rating band as data (<c>pev.RatingScales</c>): the minimum overall that reaches it.</summary>
public sealed record RatingBand(int RatingId, decimal MinScore, string Label);

/// <summary>
/// Evaluation arithmetic (BR-PEV-001 to BR-PEV-004), pure and in <c>decimal</c>. Ported from the old portal's
/// <c>Core/Models/Components/EvaluationScoring.cs</c>; the client mirrors it and must give the same answers.
/// </summary>
public static class EvaluationScoring
{
	/// <summary>Decimal places of the stored overall (decimal(6,3)).</summary>
	public const int OverallDecimals = 3;

	private const decimal WeightDivisor = 100m;

	/// <summary>
	/// BR-PEV-002: a section's rating is its unrounded average times its weight (30% = 0.30). Never rounded
	/// here (BR-PEV-003); a section with no scores contributes 0.
	/// </summary>
	public static decimal SectionRating(IReadOnlyCollection<decimal> scores, decimal percentage)
		=> scores.Count == 0 ? 0m : scores.Average() * percentage / WeightDivisor;

	/// <summary>
	/// BR-PEV-002: the sum of the section ratings over a literal divisor of 100 (an unscored section adds 0
	/// and the others are not re-weighted); with no usable weight, the plain average of every criterion score.
	/// BR-PEV-003: rounded once, at the end, to 3 decimals, half away from zero.
	/// </summary>
	public static decimal Overall(IReadOnlyCollection<ScoredSection> sections)
	{
		decimal overall;
		if (sections.Any(s => s.Percentage > 0m))
		{
			overall = sections.Sum(s => SectionRating(s.Scores.ToArray(), s.Percentage));
		}
		else
		{
			// BR-PEV-002: flat-mean fallback (old portal).
			var all = sections.SelectMany(s => s.Scores).ToArray();
			overall = all.Length == 0 ? 0m : all.Average();
		}

		// BR-PEV-003
		return Math.Round(overall, OverallDecimals, MidpointRounding.AwayFromZero);
	}

	/// <summary>
	/// BR-PEV-004: the highest band whose minimum the (already rounded) overall reaches, so a boundary score
	/// gets the higher band and the old bands' gaps (4.89 to 4.90) cannot occur. Null when none is reached.
	/// </summary>
	public static RatingBand? Band(decimal overall, IEnumerable<RatingBand> bands)
		=> bands.Where(b => overall >= b.MinScore).OrderByDescending(b => b.MinScore).FirstOrDefault();

	/// <summary>BR-PEV-001: a template's section weights must add up to exactly 100.</summary>
	public static bool WeightsSumTo100(IReadOnlyCollection<decimal> percentages)
		=> percentages.Count > 0 && percentages.Sum() == WeightDivisor;
}
