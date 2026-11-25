using CAS.CoreTrack.Application.Features.PerformanceEvaluations;

namespace CAS.CoreTrack.Application.Tests.PerformanceEvaluation;

/// <summary>BR-PEV-001 to BR-PEV-004: the evaluation arithmetic, on plain numbers (no database).</summary>
public class EvaluationScoringTests
{
	private static readonly RatingBand[] Bands =
	[
		new(1, 0m, "Unsatisfactory"),
		new(2, 2.000m, "Needs Improvement/Marginal"),
		new(3, 3.000m, "Meets"),
		new(4, 4.000m, "Exceeds"),
		new(5, 4.900m, "Outstanding"),
	];

	private static ScoredSection Section(decimal percentage, params decimal[] scores) => new(percentage, scores);

	[Fact]
	public void BR_PEV_002_section_rating_is_average_times_weight()
	{
		Assert.Equal(0.900m, EvaluationScoring.SectionRating([3m, 3m, 3m], 30m));
		Assert.Equal(1.400m, EvaluationScoring.SectionRating([4m, 4m, 4m, 4m, 4m], 35m));
		Assert.Equal(1.750m, EvaluationScoring.SectionRating([5m, 5m, 5m, 5m], 35m));
	}

	[Fact]
	public void BR_PEV_002_acceptance_overall_is_4050()
	{
		var overall = EvaluationScoring.Overall(
			[Section(30m, 3, 3, 3), Section(35m, 4, 4, 4, 4, 4), Section(35m, 5, 5, 5, 5)]);
		Assert.Equal(4.050m, overall);
	}

	[Fact]
	public void BR_PEV_002_unrounded_averages_give_2900_not_2901()
	{
		// 8/3, 15/5, 12/4 at 30/35/35: rounding a section to 2 decimals first would give 2.901.
		var overall = EvaluationScoring.Overall(
			[Section(30m, 3, 3, 2), Section(35m, 3, 3, 3, 3, 3), Section(35m, 3, 3, 3, 3)]);
		Assert.Equal(2.900m, overall);
	}

	[Fact]
	public void BR_PEV_002_unscored_section_adds_zero_and_is_not_rescaled()
	{
		var overall = EvaluationScoring.Overall([Section(30m), Section(35m, 4, 4), Section(35m, 5, 5)]);
		Assert.Equal(3.150m, overall); // 1.40 + 1.75, divisor stays 100
	}

	[Fact]
	public void BR_PEV_002_no_usable_weights_falls_back_to_plain_average()
	{
		var overall = EvaluationScoring.Overall([Section(0m, 2, 4), Section(0m, 3, 3)]);
		Assert.Equal(3.000m, overall);
	}

	[Fact]
	public void BR_PEV_003_overall_rounds_once_away_from_zero()
	{
		Assert.Equal(4.900m, EvaluationScoring.Overall([Section(100m, 4.8995m)]));
		Assert.Equal(3.000m, EvaluationScoring.Overall([Section(100m, 3.0004m)]));
	}

	[Fact]
	public void BR_PEV_003_boundary_400_is_exceeds()
	{
		var overall = EvaluationScoring.Overall([Section(100m, 4m, 4m)]);
		Assert.Equal(4.000m, overall);
		Assert.Equal("Exceeds", EvaluationScoring.Band(overall, Bands)!.Label);
	}

	[Fact]
	public void BR_PEV_003_boundary_490_is_outstanding()
	{
		var overall = EvaluationScoring.Overall([Section(100m, 4.8995m)]);
		Assert.Equal("Outstanding", EvaluationScoring.Band(overall, Bands)!.Label);
	}

	[Theory]
	[InlineData("1.999", "Unsatisfactory")]
	[InlineData("2.0", "Needs Improvement/Marginal")]
	[InlineData("2.999", "Needs Improvement/Marginal")]
	[InlineData("3.0", "Meets")]
	[InlineData("3.999", "Meets")]
	[InlineData("4.0", "Exceeds")]
	[InlineData("4.899", "Exceeds")]
	[InlineData("4.9", "Outstanding")]
	[InlineData("5.0", "Outstanding")]
	public void BR_PEV_004_each_band(string overall, string expected)
	{
		var band = EvaluationScoring.Band(decimal.Parse(overall, System.Globalization.CultureInfo.InvariantCulture), Bands);
		Assert.Equal(expected, band!.Label);
	}

	[Fact]
	public void BR_PEV_004_no_band_reached_is_null()
	{
		Assert.Null(EvaluationScoring.Band(1m, [new RatingBand(2, 2m, "Needs")]));
		Assert.Null(EvaluationScoring.Band(3m, []));
	}

	[Fact]
	public void BR_PEV_001_weights_sum_to_100()
	{
		Assert.True(EvaluationScoring.WeightsSumTo100([30m, 35m, 35m]));
		Assert.False(EvaluationScoring.WeightsSumTo100([30m, 35m, 30m]));
		Assert.False(EvaluationScoring.WeightsSumTo100([]));
	}
}
