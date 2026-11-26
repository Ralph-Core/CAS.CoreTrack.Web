using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// Turns posted scores into pev.Responses rows and the overall (ruling S3), with <see cref="EvaluationScoring"/>
/// doing the arithmetic. The validator has already checked each score (0 to 5, 2 decimals) and that no criterion
/// repeats; this checks the posted set against the form, which needs the database.
/// </summary>
internal static class EvaluationScoreSheet
{
	/// <summary>
	/// A new evaluation (BR-PEV-008): one row per criterion of the form, each with its section's id and LIVE weight
	/// copied on. Every criterion of the form must be posted exactly once, and nothing else (400).
	/// </summary>
	public static (List<EvaluationResponse> Rows, decimal Overall) Score(
		EvaluationForm form, IReadOnlyList<EvaluationScoreRequest> posted, DateTime now)
	{
		var byCriterion = Match(form.CriterionIds, posted);

		var rows = form.Sections.SelectMany(section => section.Criteria.Select(criterion =>
		{
			var score = byCriterion[criterion.CriterionId];
			return new EvaluationResponse
			{
				SectionId = section.SectionId,
				SectionPercentage = section.Percentage, // BR-PEV-008: the weight snapshot
				CriterionId = criterion.CriterionId,
				Score = score.Score!.Value,
				Comment = Note(score.Comment),
				CreatedAt = now // D6: never the column default
			};
		})).ToList();

		return (rows, Overall(rows));
	}

	/// <summary>
	/// An edit (BR-PEV-008, test BR_PEV_008_template_change_does_not_alter_saved_result): the SAVED rows are
	/// re-scored in place and the overall is computed from their SAVED section weights, never the live template.
	/// The posted set must be exactly the saved criteria (400).
	/// </summary>
	public static decimal Rescore(ICollection<EvaluationResponse> saved, IReadOnlyList<EvaluationScoreRequest> posted, DateTime now)
	{
		var byCriterion = Match(saved.Select(r => r.CriterionId), posted);

		foreach (var row in saved)
		{
			var score = byCriterion[row.CriterionId];
			var comment = Note(score.Comment);
			if (row.Score == score.Score!.Value && row.Comment == comment) continue;

			row.Score = score.Score.Value;
			row.Comment = comment;
			row.UpdatedAt = now; // D6
		}

		return Overall(saved);
	}

	/// <summary>
	/// BR-PEV-002 / BR-PEV-003 over saved rows: grouped by their saved section, each section's saved weight (the
	/// first row's, by id, if migrated rows ever disagree), rounded once.
	/// </summary>
	public static decimal Overall(IEnumerable<EvaluationResponse> rows) =>
		EvaluationScoring.Overall(rows
			.GroupBy(r => r.SectionId)
			.Select(g => new ScoredSection(
				g.OrderBy(r => r.EvaluationResponseId).First().SectionPercentage,
				g.Select(r => r.Score).ToList()))
			.ToList());

	/// <summary>
	/// BR-PEV-004: the band of a rounded overall. 409 when no active band reaches it (a rating-scale setup gap):
	/// an evaluation is never saved without its label.
	/// </summary>
	public static RatingBand Band(decimal overall, IReadOnlyList<EvaluationRatingBandDto> bands) =>
		EvaluationScoring.Band(overall, bands.Select(b => new RatingBand(b.RatingId, b.MinScore, b.Label)))
		?? throw new ConflictException(EvaluationTemplates.NoBandMessage);

	private static Dictionary<int, EvaluationScoreRequest> Match(IEnumerable<int> expected, IReadOnlyList<EvaluationScoreRequest> posted)
	{
		var wanted = expected.ToHashSet();
		var byCriterion = posted.ToDictionary(p => p.CriterionId);
		if (wanted.Count == 0 || !wanted.SetEquals(byCriterion.Keys))
			throw new ValidationException(new Dictionary<string, string[]>
			{
				["Responses"] = [EvaluationMessages.ScoresDoNotMatchForm]
			});
		return byCriterion;
	}

	/// <summary>A blank note is no note.</summary>
	private static string? Note(string? comment) => string.IsNullOrWhiteSpace(comment) ? null : comment;
}
