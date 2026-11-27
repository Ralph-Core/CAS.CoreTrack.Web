using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// The messages of the old forms (cas.opsportal.web.client/src/features/pip/utils/validation.js and
/// components/WeeklyCheckinLogModal.jsx:46-70), so the client shows the same text whichever side refuses.
/// </summary>
public static class PipMessages
{
	// validation.js:4-47
	public const string EmployeeRequired = "Employee is required";
	public const string L1ManagerRequired = "L1 Manager is required";
	public const string L2ManagerRequired = "L2 Manager is required";
	public const string PeriodStartRequired = "Period Start is required";
	public const string PeriodEndRequired = "Period End is required";
	public const string PeriodEndBeforeStart = "Period End cannot be before Period Start";
	public const string DurationStartRequired = "Duration Start is required";
	public const string DurationEndRequired = "Duration End is required";
	public const string DurationEndBeforeStart = "Duration End cannot be before Duration Start";
	public const string FirstMonthReviewRequired = "1st Month Review is required";
	public const string SupervisorSignatureRequired = "Supervisor signature is required";
	public const string EmployeeSignatureRequired = "Employee signature is required";
	public const string IssueRequired = "Performance Issue is required";
	public const string IssueDetailsRequired = "Performance Issue Detail is required";
	public const string AtLeastOneIssue = "At least one performance issue with details is required";

	// BR-PIP-001 (NEW: DECIMAL(5,2))
	public static readonly string PeriodTooLong =
		$"The PIP period is too long: the review length must be at most {PipRules.MaxReviewLength} weeks.";

	// BR-PIP-002 (NEW: the old form had no upper limit)
	public static readonly string TooManyIssues = $"A PIP holds at most {PipRules.MaxIssues} performance issues.";

	// Ruling R7: L1 / L2 must be employees HRIS knows.
	public const string L1ManagerUnknown = "The L1 Manager is not a valid employee. Choose another one.";
	public const string L2ManagerUnknown = "The L2 Manager is not a valid employee. Choose another one.";

	// WeeklyCheckinLogModal.jsx:46-70
	public const string CheckInDateRequired = "Check-in date is required";
	public const string WeeklyCheckoutDateRequired = "Weekly check-out date is required";
	public const string EvaluationStartRequired = "Evaluation period start is required";
	public const string EvaluationEndRequired = "Evaluation period end is required";
	public const string EvaluationEndBeforeStart = "Evaluation period end cannot be before its start";
	public const string ManagerSignatureRequired = "Manager/Team Leader signature is required";
	public const string NoteRequired = "Notes are required";

	// BR-PIP-003: the objective set
	public const string NotesInvalid = "The check-in notes are not valid. Reload the form.";
	public const string ObjectiveMissing = "Notes are required";
	public const string ObjectiveNotOffered = "This review objective is not available on this check-in. Reload the form.";
	public const string ObjectiveDuplicated = "Each review objective can have only one note.";

	// BR-PIP-003 (FR I3): a check-in needs at least one active review objective (409, a configuration state).
	public const string NoReviewObjectives = "No review objectives are configured. Ask an administrator to set them up.";

	// SEC M1: the check-in cap (409).
	public static readonly string TooManyCheckIns =
		$"This PIP already has the maximum of {PipRules.MaxCheckIns} weekly check-ins.";

	// SEC L1: L1 / L2 come from the manager picker and are never the PIP's subject.
	public const string L1ManagerNotOffered = "Choose the L1 Manager from the list of Team Leads and Managers.";
	public const string L2ManagerNotOffered = "Choose the L2 Manager from the list of Team Leads and Managers.";
	public const string L1ManagerIsSubject = "The employee on the PIP cannot be their own L1 Manager.";
	public const string L2ManagerIsSubject = "The employee on the PIP cannot be their own L2 Manager.";

	// SEC Info I1: dates SQL Server's DATETIME and the forms can hold.
	public const string DateOutOfRange = "Enter a date between January 1, 2000 and December 31, 2100.";

	/// <summary>The rich-text messages of one field (limits as BR-SCR-007).</summary>
	public static RichTextMessages RichText(string label, string required) => new(
		Required: required,
		TextTooLong: $"{label} must be 4,000 characters or fewer.",
		TooManyImages: $"{label} can hold at most 6 images.",
		BadImage: $"Images in {label.ToLowerInvariant()} must be PNG or JPEG.",
		ImageTooLarge: $"Each image in {label.ToLowerInvariant()} must be at most 1 MB and 2,000 × 4,000 pixels.",
		TooManyTables: $"{label} can hold at most 10 tables and 600 cells.",
		TooLarge: $"{label} is too large. Remove some images or tables.",
		Unsupported: $"{label} contains formatting that cannot be saved. Paste the content again.");

	public static readonly RichTextMessages Issue = RichText("Performance issue", IssueRequired);
	public static readonly RichTextMessages IssueDetails = RichText("Performance issue detail", IssueDetailsRequired);
	public static readonly RichTextMessages Note = RichText("The note", NoteRequired);
}

/// <summary>The rules create and update share.</summary>
internal static class PipValidation
{
	/// <summary>Ruling R7: L1 and L2 required; the period, duration and 1st month review; the issues bounded.</summary>
	public static void PipFields<T>(AbstractValidator<T> v,
		Func<T, int?> l1, Func<T, int?> l2,
		Func<T, DateOnly?> periodStart, Func<T, DateOnly?> periodEnd,
		Func<T, DateOnly?> durationStart, Func<T, DateOnly?> durationEnd,
		Func<T, DateOnly?> firstMonth, Func<T, DateOnly?> secondMonth, Func<T, IReadOnlyList<PipIssueRequest>?> issues)
	{
		v.RuleFor(x => l1(x)).Must(id => id is > 0).OverridePropertyName("L1ManagerId").WithMessage(PipMessages.L1ManagerRequired);
		v.RuleFor(x => l2(x)).Must(id => id is > 0).OverridePropertyName("L2ManagerId").WithMessage(PipMessages.L2ManagerRequired);

		v.RuleFor(x => periodStart(x)).NotNull().OverridePropertyName("PeriodStart").WithMessage(PipMessages.PeriodStartRequired);
		v.RuleFor(x => periodEnd(x)).NotNull().OverridePropertyName("PeriodEnd").WithMessage(PipMessages.PeriodEndRequired);
		// BR-PIP-001: End not before Start, and the computed length must fit DECIMAL(5,2).
		v.RuleFor(x => x)
			.Must(x => periodStart(x) is not { } s || periodEnd(x) is not { } e || e >= s)
			.OverridePropertyName("PeriodEnd").WithMessage(PipMessages.PeriodEndBeforeStart);
		v.RuleFor(x => x)
			.Must(x => periodStart(x) is not { } s || periodEnd(x) is not { } e || e < s
				|| PipRules.ReviewLengthWeeks(s, e) <= PipRules.MaxReviewLength)
			.OverridePropertyName("PeriodEnd").WithMessage(PipMessages.PeriodTooLong);

		v.RuleFor(x => durationStart(x)).NotNull().OverridePropertyName("DurationStart").WithMessage(PipMessages.DurationStartRequired);
		v.RuleFor(x => durationEnd(x)).NotNull().OverridePropertyName("DurationEnd").WithMessage(PipMessages.DurationEndRequired);
		v.RuleFor(x => x)
			.Must(x => durationStart(x) is not { } s || durationEnd(x) is not { } e || e >= s)
			.OverridePropertyName("DurationEnd").WithMessage(PipMessages.DurationEndBeforeStart);

		v.RuleFor(x => firstMonth(x)).NotNull().OverridePropertyName("FirstMonthEndReview").WithMessage(PipMessages.FirstMonthReviewRequired);

		// SEC Info I1: every date inside PipRules.MinDate..MaxDate (400 on that field), never SQL Server's DATETIME error.
		DateInRange(v, periodStart, "PeriodStart");
		DateInRange(v, periodEnd, "PeriodEnd");
		DateInRange(v, durationStart, "DurationStart");
		DateInRange(v, durationEnd, "DurationEnd");
		DateInRange(v, firstMonth, "FirstMonthEndReview");
		DateInRange(v, secondMonth, "SecondMonthEndReview");

		// BR-PIP-002: bounded, each raw field capped before anything parses it. Which rows are complete, half-filled or
		// empty is the service's call (it judges emptiness on the sanitised HTML, as the old isEmptyHtml).
		v.RuleFor(x => issues(x)).NotNull().OverridePropertyName("Issues").WithMessage(PipMessages.AtLeastOneIssue);
		v.RuleFor(x => issues(x))
			.Must(list => list is null || list.Count <= PipRules.MaxIssues)
			.OverridePropertyName("Issues").WithMessage(PipMessages.TooManyIssues);
		v.RuleFor(x => issues(x))
			.Must(list => list is null || list.All(i => i is null
				|| ((i.Issue?.Length ?? 0) <= PipRules.MaxRawRichTextLength && (i.IssueDetails?.Length ?? 0) <= PipRules.MaxRawRichTextLength)))
			.OverridePropertyName("Issues").WithMessage(PipMessages.Issue.TooLarge);
	}

	/// <summary>BR-PIP-003: the four dates (evaluation end not before start) and the notes bounded.</summary>
	public static void CheckInFields<T>(AbstractValidator<T> v,
		Func<T, DateOnly?> checkInDate, Func<T, DateOnly?> checkoutDate,
		Func<T, DateOnly?> evaluationStart, Func<T, DateOnly?> evaluationEnd,
		Func<T, IReadOnlyList<PipCheckInNoteRequest>?> notes)
	{
		v.RuleFor(x => checkInDate(x)).NotNull().OverridePropertyName("CheckInDate").WithMessage(PipMessages.CheckInDateRequired);
		v.RuleFor(x => checkoutDate(x)).NotNull().OverridePropertyName("WeeklyCheckoutDate").WithMessage(PipMessages.WeeklyCheckoutDateRequired);
		v.RuleFor(x => evaluationStart(x)).NotNull().OverridePropertyName("EvaluationStart").WithMessage(PipMessages.EvaluationStartRequired);
		v.RuleFor(x => evaluationEnd(x)).NotNull().OverridePropertyName("EvaluationEnd").WithMessage(PipMessages.EvaluationEndRequired);
		v.RuleFor(x => x)
			.Must(x => evaluationStart(x) is not { } s || evaluationEnd(x) is not { } e || e >= s)
			.OverridePropertyName("EvaluationEnd").WithMessage(PipMessages.EvaluationEndBeforeStart);

		// SEC Info I1: as the PIP's dates.
		DateInRange(v, checkInDate, "CheckInDate");
		DateInRange(v, checkoutDate, "WeeklyCheckoutDate");
		DateInRange(v, evaluationStart, "EvaluationStart");
		DateInRange(v, evaluationEnd, "EvaluationEnd");

		v.RuleFor(x => notes(x))
			.Must(list => list is not null && list.Count <= PipRules.MaxNotes
				&& list.All(n => n is not null && n.ObjectiveId > 0 && (n.Notes?.Length ?? 0) <= PipRules.MaxRawRichTextLength))
			.OverridePropertyName("Notes").WithMessage(PipMessages.NotesInvalid);
	}

	/// <summary>SEC Info I1: a date, when given, inside <see cref="PipRules.MinDate"/>..<see cref="PipRules.MaxDate"/>.</summary>
	private static void DateInRange<T>(AbstractValidator<T> v, Func<T, DateOnly?> date, string field) =>
		v.RuleFor(x => date(x))
			.Must(d => d is not { } value || (value >= PipRules.MinDate && value <= PipRules.MaxDate))
			.OverridePropertyName(field).WithMessage(PipMessages.DateOutOfRange);
}

/// <summary>Ruling R7 / old validation.js: employee, managers, dates, issues and the supervisor signature.</summary>
public sealed class CreatePipRequestValidator : AbstractValidator<CreatePipRequest>
{
	public CreatePipRequestValidator()
	{
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(PipMessages.EmployeeRequired);
		PipValidation.PipFields(this, x => x.L1ManagerId, x => x.L2ManagerId, x => x.PeriodStart, x => x.PeriodEnd,
			x => x.DurationStart, x => x.DurationEnd, x => x.FirstMonthEndReview, x => x.SecondMonthEndReview, x => x.Issues);
		ScorecardRules.Signature(RuleFor(x => x.SupervisorSignature), PipMessages.SupervisorSignatureRequired);
	}
}

/// <summary>Ruling R9: the fields an edit can change.</summary>
public sealed class UpdatePipRequestValidator : AbstractValidator<UpdatePipRequest>
{
	public UpdatePipRequestValidator() =>
		PipValidation.PipFields(this, x => x.L1ManagerId, x => x.L2ManagerId, x => x.PeriodStart, x => x.PeriodEnd,
			x => x.DurationStart, x => x.DurationEnd, x => x.FirstMonthEndReview, x => x.SecondMonthEndReview, x => x.Issues);
}

/// <summary>Ruling R10: a signature and the version the employee read.</summary>
public sealed class AcknowledgePipRequestValidator : AbstractValidator<AcknowledgePipRequest>
{
	public AcknowledgePipRequestValidator()
	{
		ScorecardRules.Signature(RuleFor(x => x.Signature), PipMessages.EmployeeSignatureRequired);
		RuleFor(x => x.Version).NotNull().WithMessage(RecordVersion.RequiredMessage);
	}
}

/// <summary>BR-PIP-003: the four dates, the notes and the manager signature.</summary>
public sealed class CreatePipCheckInRequestValidator : AbstractValidator<CreatePipCheckInRequest>
{
	public CreatePipCheckInRequestValidator()
	{
		PipValidation.CheckInFields(this, x => x.CheckInDate, x => x.WeeklyCheckoutDate, x => x.EvaluationStart,
			x => x.EvaluationEnd, x => x.Notes);
		ScorecardRules.Signature(RuleFor(x => x.ManagerSignature), PipMessages.ManagerSignatureRequired);
	}
}

/// <summary>BR-PIP-003: as create, without the signature (not asked again on edit).</summary>
public sealed class UpdatePipCheckInRequestValidator : AbstractValidator<UpdatePipCheckInRequest>
{
	public UpdatePipCheckInRequestValidator() =>
		PipValidation.CheckInFields(this, x => x.CheckInDate, x => x.WeeklyCheckoutDate, x => x.EvaluationStart,
			x => x.EvaluationEnd, x => x.Notes);
}

/// <summary>BR-PIP-005: a signature and the check-in version the employee read.</summary>
public sealed class AcknowledgePipCheckInRequestValidator : AbstractValidator<AcknowledgePipCheckInRequest>
{
	public AcknowledgePipCheckInRequestValidator()
	{
		ScorecardRules.Signature(RuleFor(x => x.Signature), PipMessages.EmployeeSignatureRequired);
		RuleFor(x => x.Version).NotNull().WithMessage(RecordVersion.RequiredMessage);
	}
}
