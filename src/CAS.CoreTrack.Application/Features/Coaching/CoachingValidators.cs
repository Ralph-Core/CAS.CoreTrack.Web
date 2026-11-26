using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>
/// The messages of the old form and acknowledgement page (cas.opsportal.web.client/src/features/coaching/utils/validation.js
/// and pages/EmployeeAcknowledgement.jsx), so the client shows the same text whichever side refuses.
/// </summary>
public static class CoachingMessages
{
	public const string EmployeeRequired = "Employee Name is required.";                          // validation.js:4-43
	public const string PerfConcernsRequired = "Performance Concerns or Issues are required.";
	public const string SupervisorNotesRequired = "Supervisor Notes are required.";
	public const string SupervisorSignatureRequired = "Supervisor signature is required.";
	public const string EmployeeResponseRequired = "Employee response is required";              // EmployeeAcknowledgement.jsx:33-39
	public const string EmployeeCommitmentRequired = "Employee commitment is required";
	public const string EmployeeSignatureRequired = "Employee signature is required";

	/// <summary>BR-CCH-002: the old form's wording, "General Coaching" for Follow Through and plain for the other three.</summary>
	public static string OthersRequired(string categoryCode) =>
		string.Equals(categoryCode, CoachingRules.FollowThroughCode, StringComparison.OrdinalIgnoreCase)
			? "Please specify General Coaching."
			: "Please specify.";

	// BR-CCH-006
	public const string DepartmentMismatch = "The employee's Campaign/Department has changed. Reload the form.";

	// BR-CCH-005 / ruling R8
	public const string ItemNotOffered = "This checklist item is not available for this log. Reload the form.";
	public const string TicksDuplicated = "Each checklist item can be ticked only once.";
	public const string TicksInvalid = "The checklist ticks are not valid. Reload the form.";
	public const string SpecificsTooLong = "Each \"Others\" text must be 4,000 characters or fewer.";

	// BR-CCH-003
	public static readonly string TooManyFiles =
		$"A coaching log holds at most {CoachingRules.MaxAttachments} supporting documents.";
	public static readonly string TooManyUploads =
		$"A coaching log can take at most {CoachingRules.MaxUploadsPerLog} supporting documents in all, removed ones " +
		"included. This log has reached that limit; attach further documents to a new coaching log.";
	public const string AttachmentNotFound = "A supporting document to remove is not on this log. Reload the page.";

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

	public static readonly RichTextMessages PerfConcerns = RichText("Performance concerns", PerfConcernsRequired);
	public static readonly RichTextMessages SupervisorNotes = RichText("Supervisor notes", SupervisorNotesRequired);
	public static readonly RichTextMessages EmployeeResponse = RichText("Employee response", EmployeeResponseRequired);
	public static readonly RichTextMessages EmployeeCommitment = RichText("Employee commitment", EmployeeCommitmentRequired);
}

internal static class CoachingRules
{
	/// <summary>The Follow Through category's code (seed, Coaching_Schema.sql section 6); used for its "Others" message only.</summary>
	public const string FollowThroughCode = "FTC";

	/// <summary>BR-CCH-003 / ruling R3: at most this many live PDFs per log.</summary>
	public const int MaxAttachments = 5;

	/// <summary>
	/// Plan 04 SEC M1: at most this many uploads per log over its life, removed ones included (a removed file is kept
	/// on disk, ADR 0002), so add-and-remove cycles cannot grow the store without bound.
	/// </summary>
	public const int MaxUploadsPerLog = 20;

	/// <summary>SEC L5: bounds the posted ticks (19 items are seeded; this is far above any form).</summary>
	public const int MaxTicks = 200;

	/// <summary>SEC L5: bounds the removed-attachment list.</summary>
	public const int MaxRemovedAttachments = 50;

	/// <summary>SEC L5: each "Others" text (plain text, cch.ItemRecords.Specifics).</summary>
	public const int MaxSpecificsLength = ScorecardRules.MaxCommentLength;

	/// <summary>
	/// Every rich field (PerfConcerns, SupervisorNotes, EmployeeResponse, EmployeeCommitment) is an editor in the old
	/// portal (DataEntry.jsx and EmployeeAcknowledgement.jsx:700-736, Field.Editor), so each gets the Scorecard's
	/// Supervisor Comments limits (BR-SCR-007, ruling R6) and the same order: PreCheck, sanitise, Check.
	/// </summary>
	public static readonly RichTextLimits RichTextLimits = ScorecardRules.SupervisorCommentLimits;

	/// <summary>Raw ceiling checked before anything parses a field (as ScorecardRules.MaxRawSupervisorCommentsLength).</summary>
	public const int MaxRawRichTextLength = ScorecardRules.MaxRawSupervisorCommentsLength;

	/// <summary>The posted ticks, shared by create and update: bounded, no duplicates, ids present, text capped.</summary>
	public static void Ticks<T>(AbstractValidator<T> validator, Func<T, IReadOnlyList<CoachingTickRequest>?> ticks)
	{
		validator.RuleFor(x => ticks(x))
			.Must(t => t is null || (t.Count <= MaxTicks && t.All(i => i is not null && i.CategoryId > 0 && i.ItemId > 0)))
			.OverridePropertyName("Ticks")
			.WithMessage(CoachingMessages.TicksInvalid);
		validator.RuleFor(x => ticks(x))
			.Must(t => t is null || t.Where(i => i is not null).Select(i => (i.CategoryId, i.ItemId)).Distinct().Count()
				== t.Count(i => i is not null))
			.OverridePropertyName("Ticks")
			.WithMessage(CoachingMessages.TicksDuplicated);
		validator.RuleFor(x => ticks(x))
			.Must(t => t is null || t.All(i => i?.Specifics is null || i.Specifics.Length <= MaxSpecificsLength))
			.OverridePropertyName("Ticks")
			.WithMessage(CoachingMessages.SpecificsTooLong); // SEC L5
	}

	/// <summary>A required rich field: blank is missing (the old Yup required), and the raw value is capped.</summary>
	public static void RichField<T>(AbstractValidator<T> validator, Func<T, string?> value, string property, RichTextMessages messages)
	{
		validator.RuleFor(x => value(x)).Must(v => !string.IsNullOrWhiteSpace(v))
			.OverridePropertyName(property).WithMessage(messages.Required);
		validator.RuleFor(x => value(x)).MaximumLength(MaxRawRichTextLength)
			.OverridePropertyName(property).WithMessage(messages.TooLarge);
	}
}

/// <summary>Ruling R11 / old validation.js: employee, concerns, notes and the supervisor signature; ticks well-formed.</summary>
public sealed class CreateCoachingRequestValidator : AbstractValidator<CreateCoachingRequest>
{
	public CreateCoachingRequestValidator()
	{
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(CoachingMessages.EmployeeRequired);
		RuleFor(x => x.DepartmentId).Must(d => d is null or > 0).WithMessage(CoachingMessages.DepartmentMismatch);
		CoachingRules.Ticks(this, x => x.Ticks);
		CoachingRules.RichField(this, x => x.PerfConcerns, nameof(CreateCoachingRequest.PerfConcerns), CoachingMessages.PerfConcerns);
		CoachingRules.RichField(this, x => x.SupervisorNotes, nameof(CreateCoachingRequest.SupervisorNotes), CoachingMessages.SupervisorNotes);
		ScorecardRules.Signature(RuleFor(x => x.SupervisorSignature), CoachingMessages.SupervisorSignatureRequired);
	}
}

/// <summary>The fields an edit can change.</summary>
public sealed class UpdateCoachingRequestValidator : AbstractValidator<UpdateCoachingRequest>
{
	public UpdateCoachingRequestValidator()
	{
		CoachingRules.Ticks(this, x => x.Ticks);
		CoachingRules.RichField(this, x => x.PerfConcerns, nameof(UpdateCoachingRequest.PerfConcerns), CoachingMessages.PerfConcerns);
		CoachingRules.RichField(this, x => x.SupervisorNotes, nameof(UpdateCoachingRequest.SupervisorNotes), CoachingMessages.SupervisorNotes);
		RuleFor(x => x.RemovedAttachmentIds)
			.Must(ids => ids is null || (ids.Count <= CoachingRules.MaxRemovedAttachments && ids.All(id => id > 0)))
			.WithMessage(CoachingMessages.AttachmentNotFound);
	}
}

/// <summary>BR-CCH-004: response, commitment and signature are all required; so is the version the employee read.</summary>
public sealed class AcknowledgeCoachingRequestValidator : AbstractValidator<AcknowledgeCoachingRequest>
{
	public AcknowledgeCoachingRequestValidator()
	{
		CoachingRules.RichField(this, x => x.EmployeeResponse, nameof(AcknowledgeCoachingRequest.EmployeeResponse), CoachingMessages.EmployeeResponse);
		CoachingRules.RichField(this, x => x.EmployeeCommitment, nameof(AcknowledgeCoachingRequest.EmployeeCommitment), CoachingMessages.EmployeeCommitment);
		ScorecardRules.Signature(RuleFor(x => x.Signature), CoachingMessages.EmployeeSignatureRequired);
		RuleFor(x => x.Version).NotNull().WithMessage(RecordVersion.RequiredMessage);
	}
}
