using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>The OVR's sizes and rich-text limits (pure; no I/O).</summary>
public static class OvrRules
{
	/// <summary>BR-OVR-002: at most two team leads (TeamLead1Id, TeamLead2Id).</summary>
	public const int MaxTeamLeads = 2;

	/// <summary>
	/// BR-OVR-002 (provisional, open question (aw)): at least one team lead, as the module's acceptance criteria say
	/// ("given none, then 400").
	/// </summary>
	public const int MinTeamLeads = 1;

	/// <summary>A size bound on each tick list (the setup lists are dozens of rows; the old form had no bound).</summary>
	public const int MaxTicks = 100;

	/// <summary>ovr.ViolationRecords.Specifics is NVARCHAR(500).</summary>
	public const int MaxViolationSpecificsLength = 500;

	/// <summary>ovr.OffenseRecords.Specifics is NVARCHAR(300).</summary>
	public const int MaxOffenseSpecificsLength = 300;

	/// <summary>Every write-up is an editor with tables and pasted screenshots: the Scorecard's comment limits (BR-SCR-007), as PIP.</summary>
	public static readonly RichTextLimits RichTextLimits = ScorecardRules.SupervisorCommentLimits;

	/// <summary>Raw ceiling the validators check before anything parses a rich field.</summary>
	public const int MaxRawRichTextLength = ScorecardRules.MaxRawSupervisorCommentsLength;
}

/// <summary>The OVR messages; the client shows the same text whichever side refuses.</summary>
public static class OvrMessages
{
	public const string EmployeeRequired = "Employee is required";
	public const string TeamLeadRequired = "Team Lead is required";
	public static readonly string TooManyTeamLeads = $"Select up to {OvrRules.MaxTeamLeads} team leads.";
	public const string TeamLeadRepeated = "Select each team lead once.";
	public const string TeamLeadIsSubject = "The employee on the report cannot be their own team lead.";
	public const string TeamLeadNotOffered = "Choose the team lead from the list of Team Leads and Managers.";

	// BR-OVR-001: the cascade (400 keyed to the tick).
	public const string Repeated = "Each choice can be ticked only once.";
	public static readonly string TooManyTicks = $"At most {OvrRules.MaxTicks} choices can be ticked.";
	public const string ViolationNotOffered = "This violation is not available. Reload the form.";
	public const string LevelNotOffered = "This offense level is not offered for the ticked violations.";

	/// <summary>Ruling R14: a ticked level is stored only through its policy violations, so it needs one.</summary>
	public const string LevelWithoutItem = "Tick a policy violation under this offense level.";
	public const string ItemNotOffered = "This policy violation is not offered for the ticked violations and offense levels.";
	public const string SanctionNotOffered = "This sanction is not offered for the ticked violations and offense levels.";

	// BR-OVR-002: "Please specify:"
	public const string SpecificsRequired = "Please specify.";
	public static readonly string ViolationSpecificsTooLong =
		$"The details must be {OvrRules.MaxViolationSpecificsLength} characters or fewer.";
	public static readonly string OffenseSpecificsTooLong =
		$"The details must be {OvrRules.MaxOffenseSpecificsLength} characters or fewer.";

	// BR-OVR-003 / BR-OVR-004: the write-ups (labels of the old form, DataEntry.jsx:308-343).
	public const string DiscussionSummaryRequired = "Summary of Discussion is required";
	public const string ViolationSummaryRequired = "Summary of Violation is required";
	public const string SupervisorCommentsRequired = "Supervisor Comments and Commitments is required";
	public const string AdditionalNotesRequired = "Note, Follow-up review plan date(s), etc. is required";
	public const string EmployeeCommentsRequired = "Employee Comments and Commitments is required";
	public const string EmployeeSignatureRequired = "Employee signature is required";
	public const string SupervisorSignatureRequired = "Supervisor signature is required";

	/// <summary>The rich-text messages of one field (limits as BR-SCR-007).</summary>
	public static RichTextMessages RichText(string label, string required) => new(
		Required: required,
		TextTooLong: $"{label} must be 4,000 characters or fewer.",
		TooManyImages: $"{label} can hold at most 6 images.",
		BadImage: $"Images in {label} must be PNG or JPEG.",
		ImageTooLarge: $"Each image in {label} must be at most 1 MB and 2,000 × 4,000 pixels.",
		TooManyTables: $"{label} can hold at most 10 tables and 600 cells.",
		TooLarge: $"{label} is too large. Remove some images or tables.",
		Unsupported: $"{label} contains formatting that cannot be saved. Paste the content again.");

	public static readonly RichTextMessages DiscussionSummary = RichText("Summary of Discussion", DiscussionSummaryRequired);
	public static readonly RichTextMessages ViolationSummary = RichText("Summary of Violation", ViolationSummaryRequired);
	public static readonly RichTextMessages SupervisorComments =
		RichText("Supervisor Comments and Commitments", SupervisorCommentsRequired);
	public static readonly RichTextMessages AdditionalNotes =
		RichText("Note, Follow-up review plan date(s), etc.", AdditionalNotesRequired);
	public static readonly RichTextMessages EmployeeComments =
		RichText("Employee Comments and Commitments", EmployeeCommentsRequired);
}

/// <summary>The rules create and update share (shape only; the cascade and the people are the service's).</summary>
internal static class OvrValidation
{
	public static void ReportFields<T>(AbstractValidator<T> v,
		Func<T, IReadOnlyList<int>?> teamLeads,
		Func<T, IReadOnlyList<OvrViolationTickRequest>?> violations,
		Func<T, IReadOnlyList<int>?> levels,
		Func<T, IReadOnlyList<OvrOffenseTickRequest>?> items,
		Func<T, IReadOnlyList<int>?> sanctions,
		params Func<T, string?>[] writeUps)
	{
		// BR-OVR-002: one or two team leads, each once (the acceptance criteria: none is 400, three is refused).
		v.RuleFor(x => teamLeads(x))
			.Must(list => list is { Count: >= OvrRules.MinTeamLeads } && list.All(id => id > 0))
			.OverridePropertyName("TeamLeadIds").WithMessage(OvrMessages.TeamLeadRequired);
		v.RuleFor(x => teamLeads(x))
			.Must(list => list is null || list.Count <= OvrRules.MaxTeamLeads)
			.OverridePropertyName("TeamLeadIds").WithMessage(OvrMessages.TooManyTeamLeads);
		v.RuleFor(x => teamLeads(x))
			.Must(list => list is null || list.Distinct().Count() == list.Count)
			.OverridePropertyName("TeamLeadIds").WithMessage(OvrMessages.TeamLeadRepeated);

		// BR-OVR-001: bounded lists, each id once (UNIQUE per report); whether a tick is offered is the cascade's.
		Ticks(v, x => violations(x)?.Select(t => t?.ViolationTypeId ?? 0).ToList(), "Violations");
		Ticks(v, levels, "OffenseLevelIds");
		Ticks(v, x => items(x)?.Select(t => t?.OffenseItemId ?? 0).ToList(), "OffenseItems");
		Ticks(v, sanctions, "SanctionTypeIds");

		// BR-OVR-002: the "Please specify:" text fits its column.
		v.RuleFor(x => violations(x))
			.Must(list => list is null || list.All(t => (t?.Specifics?.Trim().Length ?? 0) <= OvrRules.MaxViolationSpecificsLength))
			.OverridePropertyName("Violations").WithMessage(OvrMessages.ViolationSpecificsTooLong);
		v.RuleFor(x => items(x))
			.Must(list => list is null || list.All(t => (t?.Specifics?.Trim().Length ?? 0) <= OvrRules.MaxOffenseSpecificsLength))
			.OverridePropertyName("OffenseItems").WithMessage(OvrMessages.OffenseSpecificsTooLong);

		// BR-OVR-003: each raw write-up is capped before anything parses it; emptiness is judged on the sanitised HTML
		// by the service (Quill's "<p><br></p>" is empty).
		v.RuleFor(x => x)
			.Must(x => writeUps.All(w => (w(x)?.Length ?? 0) <= OvrRules.MaxRawRichTextLength))
			.OverridePropertyName("WriteUps").WithMessage(OvrMessages.DiscussionSummary.TooLarge);
	}

	private static void Ticks<T>(AbstractValidator<T> v, Func<T, IReadOnlyList<int>?> ids, string field)
	{
		v.RuleFor(x => ids(x))
			.Must(list => list is null || list.Count <= OvrRules.MaxTicks)
			.OverridePropertyName(field).WithMessage(OvrMessages.TooManyTicks);
		v.RuleFor(x => ids(x))
			.Must(list => list is null || (list.All(id => id > 0) && list.Distinct().Count() == list.Count))
			.OverridePropertyName(field).WithMessage(OvrMessages.Repeated);
	}
}

/// <summary>BR-OVR-001/002/003: employee, team leads, ticks and write-ups; the supervisor signature is optional.</summary>
public sealed class CreateOvrRequestValidator : AbstractValidator<CreateOvrRequest>
{
	public CreateOvrRequestValidator()
	{
		RuleFor(x => x.EmployeeId).GreaterThan(0).WithMessage(OvrMessages.EmployeeRequired);
		OvrValidation.ReportFields(this, x => x.TeamLeadIds, x => x.Violations, x => x.OffenseLevelIds, x => x.OffenseItems,
			x => x.SanctionTypeIds, x => x.DiscussionSummary, x => x.ViolationSummary, x => x.SupervisorCommentsCommitments,
			x => x.AdditionalNotes);
		// BR-OVR-003: optional; when sent it must be a valid signature (the lifecycle checks the image as well).
		When(x => !string.IsNullOrWhiteSpace(x.SupervisorSignature), () =>
			ScorecardRules.Signature(RuleFor(x => x.SupervisorSignature), OvrMessages.SupervisorSignatureRequired));
	}
}

/// <summary>BR-SIG-002: the fields an edit can change.</summary>
public sealed class UpdateOvrRequestValidator : AbstractValidator<UpdateOvrRequest>
{
	public UpdateOvrRequestValidator() =>
		OvrValidation.ReportFields(this, x => x.TeamLeadIds, x => x.Violations, x => x.OffenseLevelIds, x => x.OffenseItems,
			x => x.SanctionTypeIds, x => x.DiscussionSummary, x => x.ViolationSummary, x => x.SupervisorCommentsCommitments,
			x => x.AdditionalNotes);
}

/// <summary>BR-OVR-004: the comment (emptiness judged by the service on the sanitised HTML), the signature and the version.</summary>
public sealed class AcknowledgeOvrRequestValidator : AbstractValidator<AcknowledgeOvrRequest>
{
	public AcknowledgeOvrRequestValidator()
	{
		RuleFor(x => x.EmployeeCommentsCommitments).NotEmpty().WithMessage(OvrMessages.EmployeeCommentsRequired);
		RuleFor(x => x.EmployeeCommentsCommitments)
			.Must(c => (c?.Length ?? 0) <= OvrRules.MaxRawRichTextLength)
			.WithMessage(OvrMessages.EmployeeComments.TooLarge);
		ScorecardRules.Signature(RuleFor(x => x.Signature), OvrMessages.EmployeeSignatureRequired);
		RuleFor(x => x.Version).NotNull().WithMessage(RecordVersion.RequiredMessage);
	}
}

/// <summary>BR-OVR-004 / ruling R12: a signature.</summary>
public sealed class SupervisorSignOvrRequestValidator : AbstractValidator<SupervisorSignOvrRequest>
{
	public SupervisorSignOvrRequestValidator() =>
		ScorecardRules.Signature(RuleFor(x => x.Signature), OvrMessages.SupervisorSignatureRequired);
}
