using CAS.CoreTrack.Application.Common.Records;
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
}

internal static class ScorecardRules
{
	/// <summary>BR-SCR-001: a period needs both dates, start on or before end; one message for all three.</summary>
	public static void Period<T>(AbstractValidator<T> validator, Func<T, DateOnly?> start, Func<T, DateOnly?> end) =>
		validator.RuleFor(x => x)
			.Must(x => start(x) is { } s && end(x) is { } e && s <= e)
			.OverridePropertyName("PeriodStartDate")
			.WithMessage(ScorecardMessages.PeriodRequired);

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
	}
}

/// <summary>BR-SCR-004: comments or commitments, and a signature, are both required.</summary>
public sealed class AcknowledgeScorecardRequestValidator : AbstractValidator<AcknowledgeScorecardRequest>
{
	public AcknowledgeScorecardRequestValidator()
	{
		RuleFor(x => x.AgentComments).Must(c => !string.IsNullOrWhiteSpace(c))
			.WithMessage(ScorecardMessages.AgentCommentsRequired);
		ScorecardRules.Signature(RuleFor(x => x.Signature), ScorecardMessages.EmployeeSignatureRequired);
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
