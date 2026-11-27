using System.Globalization;
using CAS.CoreTrack.Application.Features.Pips;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>PipRules, pure: the review length (BR-PIP-001, ruling R6) and completion (BR-PIP-004, ruling R13).</summary>
public sealed class PipRulesTests
{
	private static DateOnly D(string value) => DateOnly.Parse(value, CultureInfo.InvariantCulture);

	[Fact]
	public void BR_PIP_001_review_length_keeps_decimals()
	{
		// Ruling R6 with real dates: inclusive days / 7, two decimals, never rounded to whole weeks.
		Assert.Equal(1.57m, PipRules.ReviewLengthWeeks(D("2026-12-01"), D("2026-12-11")));  // 11 days: 1.57, not 2
		Assert.Equal(2.00m, PipRules.ReviewLengthWeeks(D("2026-12-01"), D("2026-12-14")));  // 14 days
		Assert.Equal(0.14m, PipRules.ReviewLengthWeeks(D("2026-12-01"), D("2026-12-01")));  // one day
		// The stored scale is 2 (DECIMAL(5,2)): 2.00 keeps its two decimals.
		Assert.Equal("2.00", PipRules.ReviewLengthWeeks(D("2026-12-01"), D("2026-12-14")).ToString(CultureInfo.InvariantCulture));
	}

	[Theory]
	[InlineData("2026-12-01", "2026-12-04", "0.57")]   // 4/7 = 0.5714
	[InlineData("2026-12-01", "2026-12-06", "0.86")]   // 6/7 = 0.8571
	[InlineData("2026-12-01", "2026-12-07", "1.00")]   // 7/7
	[InlineData("2026-12-01", "2026-12-09", "1.29")]   // 9/7 = 1.2857
	[InlineData("2026-12-01", "2027-02-28", "12.86")]  // 90/7 = 12.857
	public void BR_PIP_001_review_length_is_inclusive_days_over_seven_to_two_decimals(string start, string end, string expected) =>
		Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), PipRules.ReviewLengthWeeks(D(start), D(end)));

	[Fact]
	public void BR_PIP_001_the_longest_period_that_fits_decimal_5_2()
	{
		var start = D("2026-01-01");
		Assert.Equal(999.86m, PipRules.ReviewLengthWeeks(start, start.AddDays(6998)));   // 6,999 days
		Assert.True(PipRules.ReviewLengthWeeks(start, start.AddDays(7000)) > PipRules.MaxReviewLength); // 7,001 days
	}

	[Fact]
	public void BR_PIP_004_completed_needs_the_pip_signature_and_every_live_checkin_signed()
	{
		Assert.True(PipRules.IsCompleted(true, []));                 // signed, no check-in
		Assert.True(PipRules.IsCompleted(true, [true, true]));
		Assert.False(PipRules.IsCompleted(true, [true, false]));     // one unsigned live check-in
		Assert.False(PipRules.IsCompleted(false, []));               // the PIP itself unsigned
		Assert.False(PipRules.IsCompleted(false, [true]));
	}

	[Fact]
	public void BR_PIP_002_a_new_form_offers_four_issues_and_holds_at_most_twenty()
	{
		Assert.Equal(4, PipRules.DefaultIssueCount);
		Assert.Equal(20, PipRules.MaxIssues);
		Assert.Equal(999.99m, PipRules.MaxReviewLength);
	}
}
