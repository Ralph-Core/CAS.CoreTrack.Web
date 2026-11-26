using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// The messages of the old form (cas.opsportal.web.client/src/features/performance_evaluation/utils/formSchema.js),
/// so the client shows the same text whichever side refuses. Task 5 copies these strings to the client.
/// </summary>
public static class EvaluationMessages
{
	// BR-PEV-006 / BR-SCR-001: the same required fields and wording as the Scorecard form (formSchema.js:19-45).
	public const string DepartmentRequired = ScorecardMessages.DepartmentRequired;
	public const string EmployeeRequired = ScorecardMessages.EmployeeRequired;
	public const string EvaluationDateRequired = ScorecardMessages.EvaluationDateRequired;
	public const string SupervisorSignatureRequired = ScorecardMessages.SupervisorSignatureRequired; // DataEntry.jsx:216-219
	public const string EmployeeSignatureRequired = ScorecardMessages.EmployeeSignatureRequired;

	public const string StrengthsRequired = "Strengths are required.";                          // formSchema.js:61-64
	public const string AreasForImprovementRequired = "Areas for improvement are required.";    // formSchema.js:65-72

	// BR-PEV-001 / S3: every criterion of the form is scored once, 0 to 5.
	public const string ScoresRequired = "Score every criterion from 0 to 5.";
	public const string ScoreOutOfRange = "Each score must be from 0 to 5, with at most 2 decimals.";
	public const string ScoresDuplicated = "Each criterion can be scored only once.";
	public const string ScoresDoNotMatchForm = "The scores do not match this evaluation's form. Reload the page and score every criterion.";
	public const string CommentTooLong = "Each note must be 4,000 characters or fewer.";

	/// <summary>The rich-text messages of one Developmental Action Plan field (BR-PEV-006, limits as BR-SCR-007).</summary>
	public static RichTextMessages RichText(string label, string required) => new(
		Required: required,
		TextTooLong: $"{label} must be 4,000 characters or fewer.",
		TooManyImages: $"{label} can hold at most 6 images.",
		BadImage: $"Images in {label.ToLowerInvariant()} must be PNG or JPEG.",
		ImageTooLarge: $"Each image in {label.ToLowerInvariant()} must be at most 1 MB and 2,000 × 4,000 pixels.",
		TooManyTables: $"{label} can hold at most 10 tables and 600 cells.",
		TooLarge: $"{label} is too large. Remove some images or tables.",
		Unsupported: $"{label} contains formatting that cannot be saved. Paste the content again.");

	public static readonly RichTextMessages Strengths = RichText("Strengths", StrengthsRequired);
	public static readonly RichTextMessages AreasForImprovement = RichText("Areas for improvement", AreasForImprovementRequired);

	/// <summary>Additional Remarks is optional (formSchema.js:73): its Required message is never shown.</summary>
	public static readonly RichTextMessages AdditionalRemarks = RichText("Additional remarks", string.Empty);
}

internal static class EvaluationRules
{
	public const decimal MinScore = 0m;  // SCORE_CONSTANTS.MIN_SCORE (old constants/index.js:118)
	public const decimal MaxScore = 5m;  // SCORE_CONSTANTS.MAX_SCORE (:119)

	/// <summary>SEC L5: bounds the posted list (a template has a handful of criteria; this is far above any form).</summary>
	public const int MaxResponses = 200;

	/// <summary>
	/// The Developmental Action Plan fields are rich (old DevelopmentalActionPlan.jsx: Field.Editor with images), so
	/// each gets the Scorecard's Supervisor Comments limits (BR-SCR-007) and the same order: PreCheck, sanitise, Check.
	/// </summary>
	public static readonly RichTextLimits RichTextLimits = ScorecardRules.SupervisorCommentLimits;

	/// <summary>Raw ceiling checked before anything parses a field (as ScorecardRules.MaxRawSupervisorCommentsLength).</summary>
	public const int MaxRawRichTextLength = ScorecardRules.MaxRawSupervisorCommentsLength;

	/// <summary>0 to 5 with at most 2 decimals, so decimal(4,2) stores exactly what was scored.</summary>
	public static bool IsValidScore(decimal? score) =>
		score is { } s && s >= MinScore && s <= MaxScore && decimal.Round(s, 2) == s;

	/// <summary>The posted scores, shared by create and update.</summary>
	public static void Responses<T>(AbstractValidator<T> validator, Func<T, IReadOnlyList<EvaluationScoreRequest>?> responses)
	{
		validator.RuleFor(x => responses(x))
			.Must(r => r is { Count: > 0 })
			.OverridePropertyName("Responses")
			.WithMessage(EvaluationMessages.ScoresRequired);
		validator.RuleFor(x => responses(x))
			.Must(r => r is null || r.Count <= MaxResponses)
			.OverridePropertyName("Responses")
			.WithMessage(EvaluationMessages.ScoresDoNotMatchForm);
		validator.RuleFor(x => responses(x))
			.Must(r => r is null || r.Select(i => i?.CriterionId).Distinct().Count() == r.Count)
			.OverridePropertyName("Responses")
			.WithMessage(EvaluationMessages.ScoresDuplicated);
		// An unscored criterion is missing (the old form posts blanks as 0, DataEntry.jsx:150-170).
		validator.RuleFor(x => responses(x))
			.Must(r => r is null || r.All(i => i is not null && i.CriterionId > 0 && i.Score is not null))
			.OverridePropertyName("Responses")
			.WithMessage(EvaluationMessages.ScoresRequired);
		validator.RuleFor(x => responses(x))
			.Must(r => r is null || r.All(i => i?.Score is null || IsValidScore(i.Score)))
			.OverridePropertyName("Responses")
			.WithMessage(EvaluationMessages.ScoreOutOfRange);
		validator.RuleFor(x => responses(x))
			.Must(r => r is null || r.All(i => i?.Comment is null || i.Comment.Length <= ScorecardRules.MaxCommentLength))
			.OverridePropertyName("Responses")
			.WithMessage(EvaluationMessages.CommentTooLong); // SEC L5
	}

	/// <summary>BR-PEV-006: Strengths and Areas required (spaces only = missing); all three raw-capped.</summary>
	public static void ActionPlan<T>(AbstractValidator<T> validator, Func<T, string?> strengths, Func<T, string?> areas,
		Func<T, string?> remarks)
	{
		validator.RuleFor(x => strengths(x)).Must(v => !string.IsNullOrWhiteSpace(v))
			.OverridePropertyName("Strengths").WithMessage(EvaluationMessages.StrengthsRequired);
		validator.RuleFor(x => strengths(x)).MaximumLength(MaxRawRichTextLength)
			.OverridePropertyName("Strengths").WithMessage(EvaluationMessages.Strengths.TooLarge);
		validator.RuleFor(x => areas(x)).Must(v => !string.IsNullOrWhiteSpace(v))
			.OverridePropertyName("AreasForImprovement").WithMessage(EvaluationMessages.AreasForImprovementRequired);
		validator.RuleFor(x => areas(x)).MaximumLength(MaxRawRichTextLength)
			.OverridePropertyName("AreasForImprovement").WithMessage(EvaluationMessages.AreasForImprovement.TooLarge);
		validator.RuleFor(x => remarks(x)).MaximumLength(MaxRawRichTextLength)
			.OverridePropertyName("AdditionalRemarks").WithMessage(EvaluationMessages.AdditionalRemarks.TooLarge);
	}
}

/// <summary>BR-PEV-006 / BR-SCR-001: department, employee, date, period, scores, action plan, supervisor signature.</summary>
public sealed class CreateEvaluationRequestValidator : AbstractValidator<CreateEvaluationRequest>
{
	public CreateEvaluationRequestValidator()
	{
		RuleFor(x => x.DepartmentId).GreaterThan(0).WithMessage(EvaluationMessages.DepartmentRequired);
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(EvaluationMessages.EmployeeRequired);
		RuleFor(x => x.EvaluationDate).NotNull().WithMessage(EvaluationMessages.EvaluationDateRequired);
		ScorecardRules.Period(this, x => x.PeriodStartDate, x => x.PeriodEndDate);
		EvaluationRules.Responses(this, x => x.Responses);
		EvaluationRules.ActionPlan(this, x => x.Strengths, x => x.AreasForImprovement, x => x.AdditionalRemarks);
		ScorecardRules.Signature(RuleFor(x => x.SupervisorSignature), EvaluationMessages.SupervisorSignatureRequired);
	}
}

/// <summary>BR-PEV-006 for the fields an edit can change.</summary>
public sealed class UpdateEvaluationRequestValidator : AbstractValidator<UpdateEvaluationRequest>
{
	public UpdateEvaluationRequestValidator()
	{
		RuleFor(x => x.EvaluationDate).NotNull().WithMessage(EvaluationMessages.EvaluationDateRequired);
		ScorecardRules.Period(this, x => x.PeriodStartDate, x => x.PeriodEndDate);
		EvaluationRules.Responses(this, x => x.Responses);
		EvaluationRules.ActionPlan(this, x => x.Strengths, x => x.AreasForImprovement, x => x.AdditionalRemarks);
	}
}

/// <summary>BR-PEV-005: the signature alone, plus the version the employee read (SEC M4; not a form field).</summary>
public sealed class AcknowledgeEvaluationRequestValidator : AbstractValidator<AcknowledgeEvaluationRequest>
{
	public AcknowledgeEvaluationRequestValidator()
	{
		ScorecardRules.Signature(RuleFor(x => x.Signature), EvaluationMessages.EmployeeSignatureRequired);
		RuleFor(x => x.Version).NotNull().WithMessage(RecordVersion.RequiredMessage);
	}
}

/// <summary>The preview needs an employee and a valid period, as the form does before it asks.</summary>
public sealed class EvaluationSummaryReportRequestValidator : AbstractValidator<EvaluationSummaryReportRequest>
{
	public EvaluationSummaryReportRequestValidator()
	{
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(EvaluationMessages.EmployeeRequired);
		ScorecardRules.Period(this, x => x.PeriodStartDate, x => x.PeriodEndDate);
	}
}
