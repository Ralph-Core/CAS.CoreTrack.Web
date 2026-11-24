using CAS.CoreTrack.Infrastructure.Documents.Pdf;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>The scorecard PDF's decisions that are not visible in the rendered bytes (FR Minor 2, FR Minor 4).</summary>
public sealed class ScorecardDocumentTests
{
	// ---- FR Minor 2: the row tint needs the "tier" prefix, as the client (sfr3.ts metricTone) ----

	[Theory]
	[InlineData("Tier: Green", "#F0FDF4")]
	[InlineData("PPH: 1.4 Points: 40 Tier: Yellow", "#FFFBEB")]
	[InlineData("tier-red", "#FEF2F2")]
	[InlineData("TIER RED", "#FEF2F2")]
	public void BR_SCR_003_metric_row_tint_follows_the_tier(string notes, string tint) =>
		Assert.Equal(tint, ScorecardDocument.TierColor(notes));

	[Theory]
	[InlineData("Hours entered late")]   // "entered" contains "red"
	[InlineData("Green light from the TL")]
	[InlineData("PPH: 1.4")]
	[InlineData("")]
	public void BR_SCR_003_a_colour_word_without_the_tier_prefix_does_not_tint(string notes) =>
		Assert.Null(ScorecardDocument.TierColor(notes));

	// ---- FR Minor 4: no SFR3 section at all when neither card applies (old template) ----

	[Theory]
	[InlineData(false, false, false)]
	[InlineData(true, false, true)]
	[InlineData(false, true, true)]
	[InlineData(true, true, true)]
	public void BR_SCR_003_the_sfr3_section_appears_only_when_a_card_applies(bool metrics, bool aggregates, bool shown)
	{
		using var document = new ScorecardDocument(QuestPdfRendererTests.Detail(metrics, aggregates));

		Assert.Equal(shown, document.HasSfr3Section);
	}
}
