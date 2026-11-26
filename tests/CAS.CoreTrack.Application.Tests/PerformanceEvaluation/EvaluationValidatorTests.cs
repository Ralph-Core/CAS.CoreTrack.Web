using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.PerformanceEvaluations;
using FluentValidation.Results;

namespace CAS.CoreTrack.Application.Tests.PerformanceEvaluation;

/// <summary>The request validators (no database): BR-PEV-001 score range, BR-PEV-005, BR-PEV-006, BR-SCR-001 fields.</summary>
public sealed class EvaluationValidatorTests
{
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly DateTime Seen = new(2026, 12, 3, 10, 0, 0);

	private static CreateEvaluationRequest Valid() => new()
	{
		DepartmentId = 19,
		EmployeeId = 10,
		EvaluationDate = new DateOnly(2026, 12, 3),
		PeriodStartDate = new DateOnly(2026, 11, 1),
		PeriodEndDate = new DateOnly(2026, 11, 30),
		Responses = [new() { CriterionId = 1, Score = 3 }, new() { CriterionId = 2, Score = 4.5m }],
		Strengths = "S",
		AreasForImprovement = "A",
		SupervisorSignature = Png
	};

	private static ValidationResult Validate(CreateEvaluationRequest request) => new CreateEvaluationRequestValidator().Validate(request);

	private static IEnumerable<string> Messages(ValidationResult result, string property) =>
		result.Errors.Where(e => e.PropertyName == property).Select(e => e.ErrorMessage);

	[Fact]
	public void A_complete_request_is_valid() => Assert.True(Validate(Valid()).IsValid);

	[Theory]
	[InlineData(-0.5)]
	[InlineData(5.5)]
	[InlineData(3.333)]
	public void BR_PEV_001_a_score_outside_0_to_5_or_finer_than_2_decimals_is_refused(double score)
	{
		var result = Validate(Valid() with { Responses = [new() { CriterionId = 1, Score = (decimal)score }] });

		Assert.Equal([EvaluationMessages.ScoreOutOfRange], Messages(result, "Responses"));
	}

	[Theory]
	[InlineData(0)]
	[InlineData(5)]
	[InlineData(2.5)]
	public void BR_PEV_001_the_ends_and_half_steps_are_accepted(double score) =>
		Assert.True(Validate(Valid() with { Responses = [new() { CriterionId = 1, Score = (decimal)score }] }).IsValid);

	[Fact]
	public void BR_PEV_001_no_scores_an_unscored_criterion_and_a_repeat_are_refused()
	{
		Assert.Equal([EvaluationMessages.ScoresRequired], Messages(Validate(Valid() with { Responses = [] }), "Responses"));
		Assert.Equal([EvaluationMessages.ScoresRequired], Messages(Validate(Valid() with { Responses = null }), "Responses"));
		Assert.Equal([EvaluationMessages.ScoresRequired],
			Messages(Validate(Valid() with { Responses = [new() { CriterionId = 1, Score = null }] }), "Responses"));
		Assert.Equal([EvaluationMessages.ScoresDuplicated],
			Messages(Validate(Valid() with { Responses = [new() { CriterionId = 1, Score = 1 }, new() { CriterionId = 1, Score = 2 }] }), "Responses"));
		Assert.Equal([EvaluationMessages.CommentTooLong],
			Messages(Validate(Valid() with { Responses = [new() { CriterionId = 1, Score = 1, Comment = new string('x', 4001) }] }), "Responses"));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	public void BR_PEV_006_strengths_and_areas_are_required_remarks_are_not(string? empty)
	{
		var result = Validate(Valid() with { Strengths = empty, AreasForImprovement = empty, AdditionalRemarks = empty });

		Assert.Equal(["Strengths are required."], Messages(result, "Strengths"));
		Assert.Equal(["Areas for improvement are required."], Messages(result, "AreasForImprovement"));
		Assert.Empty(Messages(result, "AdditionalRemarks"));
	}

	[Fact]
	public void BR_SCR_001_the_header_fields_and_the_supervisor_signature_are_required()
	{
		var result = Validate(Valid() with
		{
			DepartmentId = 0, EmployeeId = 0, EvaluationDate = null, PeriodEndDate = null, SupervisorSignature = null
		});

		Assert.Equal(["Campaign/Department is required."], Messages(result, "DepartmentId"));
		Assert.Equal(["Employee is required."], Messages(result, "EmployeeId"));
		Assert.Equal(["Evaluation date is required."], Messages(result, "EvaluationDate"));
		Assert.Equal(["Evaluation period is required."], Messages(result, "PeriodStartDate"));
		Assert.Equal(["Supervisor signature is required."], Messages(result, "SupervisorSignature"));
	}

	[Fact]
	public void BR_PEV_005_acknowledgement_needs_a_valid_signature_and_the_version_read()
	{
		var validator = new AcknowledgeEvaluationRequestValidator();

		Assert.True(validator.Validate(new AcknowledgeEvaluationRequest { Signature = Png, Version = Seen }).IsValid);
		Assert.Equal(["Employee signature is required.", RecordVersion.RequiredMessage],
			validator.Validate(new AcknowledgeEvaluationRequest()).Errors.Select(e => e.ErrorMessage));
	}
}
