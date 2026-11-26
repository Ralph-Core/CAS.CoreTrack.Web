using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// The messages of the old form (cas.opsportal.web.client/src/features/scorecard/utils/formSchema.js and
/// pages/EmployeeAcknowledgement.jsx), so the client shows the same text whichever side refuses.
/// </summary>
public static class ScorecardMessages
{
	public const string DepartmentRequired = "Campaign/Department is required.";          // formSchema.js:19
	public const string EmployeeRequired = "Employee is required.";                         // :20
	public const string EvaluationDateRequired = "Evaluation date is required.";            // :21
	public const string PeriodRequired = "Evaluation period is required.";                  // :41-42, start <= end at :53
	public const string SupervisorCommentsRequired = "Supervisor comments are required.";   // :57-60
	public const string SupervisorSignatureRequired = "Supervisor signature is required.";  // :61-64
	public const string AgentCommentsRequired = "Agent comments/commitments are required."; // EmployeeAcknowledgement.jsx:28-31
	public const string EmployeeSignatureRequired = "Employee signature is required.";      // :32-35

	// SEC L5: bounds the old form did not have.
	public const string SupervisorCommentsTooLong = "Supervisor comments must be 4,000 characters or fewer.";
	// BR-SCR-007: rich Supervisor Comments. Task 7 copies these strings to the client.
	public const string SupervisorCommentsTooManyImages = "Supervisor comments can hold at most 6 images.";
	public const string SupervisorCommentsBadImage = "Images in supervisor comments must be PNG or JPEG.";
	public const string SupervisorCommentsImageTooLarge = "Each image in supervisor comments must be at most 1 MB and 2,000 × 4,000 pixels.";
	public const string SupervisorCommentsTooManyTables = "Supervisor comments can hold at most 10 tables and 600 cells.";
	public const string SupervisorCommentsTooLarge = "Supervisor comments are too large. Remove some images or tables.";
	public const string SupervisorCommentsUnsupported = "Supervisor comments contain formatting that cannot be saved. Paste the content again.";
	public const string AgentCommentsTooLong = "Agent comments/commitments must be 4,000 characters or fewer.";
	public const string PeriodTooLong = "Evaluation period must be 366 days or fewer.";
}

internal static class ScorecardRules
{
	/// <summary>SEC L5: each comment field holds at most this many characters.</summary>
	public const int MaxCommentLength = 4000;

	/// <summary>
	/// BR-SCR-007: the raw Supervisor Comments ceiling, checked by the validators before anything parses the value.
	/// Above the 10,000,000-character sanitised limit so the service's own message answers first for real content.
	/// </summary>
	public const int MaxRawSupervisorCommentsLength = 12_000_000;

	/// <summary>BR-SCR-007: nesting and start-tag caps are within the sanitiser guard's (depth 100, 5,000 tags).</summary>
	public static readonly RichTextLimits SupervisorCommentLimits = new(
		MaxTextLength: MaxCommentLength, MaxImages: 6, MaxImageBytes: 1_048_576, MaxImageWidth: 2000, MaxImageHeight: 4000,
		MaxTables: 10, MaxCells: 600, MaxTotalLength: 10_000_000, MaxNestingDepth: 100, MaxTags: 5000);

	public static readonly RichTextMessages SupervisorCommentMessages = new(
		Required: ScorecardMessages.SupervisorCommentsRequired,
		TextTooLong: ScorecardMessages.SupervisorCommentsTooLong,
		TooManyImages: ScorecardMessages.SupervisorCommentsTooManyImages,
		BadImage: ScorecardMessages.SupervisorCommentsBadImage,
		ImageTooLarge: ScorecardMessages.SupervisorCommentsImageTooLarge,
		TooManyTables: ScorecardMessages.SupervisorCommentsTooManyTables,
		TooLarge: ScorecardMessages.SupervisorCommentsTooLarge,
		Unsupported: ScorecardMessages.SupervisorCommentsUnsupported);

	/// <summary>SEC L5: a period spans at most this many days, both ends included (a leap year fits).</summary>
	public const int MaxPeriodDays = 366;

	/// <summary>
	/// BR-SCR-001: a period needs both dates, start on or before end; one message for all three. SEC L5: a
	/// valid period is also at most <see cref="MaxPeriodDays"/> long (it bounds the Summary Report queries).
	/// </summary>
	public static void Period<T>(AbstractValidator<T> validator, Func<T, DateOnly?> start, Func<T, DateOnly?> end)
	{
		validator.RuleFor(x => x)
			.Must(x => start(x) is { } s && end(x) is { } e && s <= e)
			.OverridePropertyName("PeriodStartDate")
			.WithMessage(ScorecardMessages.PeriodRequired);

		// Only for an otherwise valid period, so a missing or reversed one keeps its single message.
		validator.RuleFor(x => x)
			.Must(x => start(x) is not { } s || end(x) is not { } e || s > e || e.DayNumber - s.DayNumber + 1 <= MaxPeriodDays)
			.OverridePropertyName("PeriodStartDate")
			.WithMessage(ScorecardMessages.PeriodTooLong);
	}

	/// <summary>A required D5 signature: missing gets the form's message, a bad image the shared one.</summary>
	public static void Signature<T>(IRuleBuilder<T, string?> rule, string requiredMessage) =>
		rule.Custom((value, context) =>
		{
			if (string.IsNullOrWhiteSpace(value))
			{
				context.AddFailure(requiredMessage);
				return;
			}

			var message = SignatureImage.Validate(value);
			if (message is not null) context.AddFailure(message);
		});
}

/// <summary>BR-SCR-001: department, employee, evaluation date, period, supervisor comments, supervisor signature.</summary>
public sealed class CreateScorecardRequestValidator : AbstractValidator<CreateScorecardRequest>
{
	public CreateScorecardRequestValidator()
	{
		RuleFor(x => x.DepartmentId).GreaterThan(0).WithMessage(ScorecardMessages.DepartmentRequired);
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(ScorecardMessages.EmployeeRequired);
		RuleFor(x => x.EvaluationDate).NotNull().WithMessage(ScorecardMessages.EvaluationDateRequired);
		ScorecardRules.Period(this, x => x.PeriodStartDate, x => x.PeriodEndDate);
		// formSchema.js:59 trims first: comments of spaces are missing.
		RuleFor(x => x.SupervisorComments).Must(c => !string.IsNullOrWhiteSpace(c))
			.WithMessage(ScorecardMessages.SupervisorCommentsRequired);
		RuleFor(x => x.SupervisorComments).MaximumLength(ScorecardRules.MaxRawSupervisorCommentsLength)
			.WithMessage(ScorecardMessages.SupervisorCommentsTooLarge); // BR-SCR-007; the 4,000 text cap is the service's
		ScorecardRules.Signature(RuleFor(x => x.SupervisorSignature), ScorecardMessages.SupervisorSignatureRequired);
	}
}

/// <summary>BR-SCR-001 for the fields an edit can change.</summary>
public sealed class UpdateScorecardRequestValidator : AbstractValidator<UpdateScorecardRequest>
{
	public UpdateScorecardRequestValidator()
	{
		RuleFor(x => x.EvaluationDate).NotNull().WithMessage(ScorecardMessages.EvaluationDateRequired);
		ScorecardRules.Period(this, x => x.PeriodStartDate, x => x.PeriodEndDate);
		RuleFor(x => x.SupervisorComments).Must(c => !string.IsNullOrWhiteSpace(c))
			.WithMessage(ScorecardMessages.SupervisorCommentsRequired);
		RuleFor(x => x.SupervisorComments).MaximumLength(ScorecardRules.MaxRawSupervisorCommentsLength)
			.WithMessage(ScorecardMessages.SupervisorCommentsTooLarge); // BR-SCR-007; the 4,000 text cap is the service's
	}
}

/// <summary>BR-SCR-004: comments or commitments, and a signature, are both required; so is the version the employee read (SEC M4).</summary>
public sealed class AcknowledgeScorecardRequestValidator : AbstractValidator<AcknowledgeScorecardRequest>
{
	public AcknowledgeScorecardRequestValidator()
	{
		RuleFor(x => x.AgentComments).Must(c => !string.IsNullOrWhiteSpace(c))
			.WithMessage(ScorecardMessages.AgentCommentsRequired);
		RuleFor(x => x.AgentComments).MaximumLength(ScorecardRules.MaxCommentLength)
			.WithMessage(ScorecardMessages.AgentCommentsTooLong); // SEC L5
		ScorecardRules.Signature(RuleFor(x => x.Signature), ScorecardMessages.EmployeeSignatureRequired);
		RuleFor(x => x.Version).NotNull().WithMessage(RecordVersion.RequiredMessage);
	}
}

/// <summary>The preview needs an employee and a valid period, as the form does before it asks.</summary>
public sealed class ScorecardSummaryReportRequestValidator : AbstractValidator<ScorecardSummaryReportRequest>
{
	public ScorecardSummaryReportRequestValidator()
	{
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(ScorecardMessages.EmployeeRequired);
		ScorecardRules.Period(this, x => x.PeriodStartDate, x => x.PeriodEndDate);
	}
}
