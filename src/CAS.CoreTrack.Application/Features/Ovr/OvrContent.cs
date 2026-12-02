using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Text;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>The four supervisor write-ups after sanitising, each non-empty (BR-OVR-003).</summary>
internal sealed record OvrWriteUps(string DiscussionSummary, string ViolationSummary, string SupervisorCommentsCommitments,
	string AdditionalNotes);

/// <summary>
/// The OVR's rich text through the shared sanitiser and the Scorecard's limits, in PIP's order: PreCheck the raw
/// value, sanitise (an <see cref="ArgumentException"/> is the guard refusing it: TooLarge), then the limits. Emptiness
/// is judged on the sanitised content (<see cref="RichText.IsEmpty"/>), so Quill's "&lt;p&gt;&lt;br&gt;&lt;/p&gt;" is
/// missing (BR-OVR-003) and an image or a table alone is content.
/// </summary>
internal sealed class OvrContent(IRichTextSanitizer sanitizer)
{
	/// <summary>BR-OVR-003: the four required write-ups; every missing or refused one is reported in ONE 400, keyed to its field.</summary>
	public OvrWriteUps WriteUps(string? discussion, string? violation, string? supervisorComments, string? additionalNotes)
	{
		var errors = new Dictionary<string, string[]>();
		var d = Clean("DiscussionSummary", discussion, OvrMessages.DiscussionSummary, errors);
		var v = Clean("ViolationSummary", violation, OvrMessages.ViolationSummary, errors);
		var s = Clean("SupervisorCommentsCommitments", supervisorComments, OvrMessages.SupervisorComments, errors);
		var n = Clean("AdditionalNotes", additionalNotes, OvrMessages.AdditionalNotes, errors);

		if (errors.Count > 0) throw new ValidationException(errors);
		return new OvrWriteUps(d!, v!, s!, n!);
	}

	/// <summary>BR-OVR-004: the employee's comments, required with the signature.</summary>
	public string EmployeeComments(string? raw)
	{
		var errors = new Dictionary<string, string[]>();
		var clean = Clean("EmployeeCommentsCommitments", raw, OvrMessages.EmployeeComments, errors);
		return errors.Count > 0 ? throw new ValidationException(errors) : clean!;
	}

	private string? Clean(string field, string? raw, RichTextMessages messages, Dictionary<string, string[]> errors)
	{
		if (RichText.PreCheck(raw, OvrRules.RichTextLimits, messages) is { } refused)
		{
			errors[field] = [refused];
			return null;
		}

		RichTextContent content;
		try
		{
			content = sanitizer.Sanitize(raw);
		}
		catch (ArgumentException)
		{
			errors[field] = [messages.TooLarge];
			return null;
		}

		if (RichText.IsEmpty(content))
		{
			errors[field] = [messages.Required];
			return null;
		}

		if (RichText.Check(content, OvrRules.RichTextLimits, messages) is { } message)
		{
			errors[field] = [message];
			return null;
		}

		return content.Html;
	}
}

/// <summary>
/// The caller's flags on a report, decided by the SAME checks the endpoints run: the action's permission, then the
/// record scope (a refusal is a 409 there, false here).
/// </summary>
internal sealed class OvrAccess(IRecordScope scope, ICurrentUser currentUser, IEmployeeDirectory directory)
{
	public async Task<OvrDetailDto> WithFlagsAsync(OvrDetailDto detail, OvrHeader header, CancellationToken ct)
	{
		var canEditAny = await currentUser.HasPermissionAsync(OvrPermissions.Edit, ct);
		var canDeleteAny = await currentUser.HasPermissionAsync(OvrPermissions.Delete, ct);
		var canSignAny = await currentUser.HasPermissionAsync(OvrPermissions.Acknowledge, ct);
		var me = await directory.CurrentEmployeeIdAsync(ct);
		var reference = OvrReader.Ref(header.ReportId);

		return detail with
		{
			CanEdit = canEditAny && await Allowed(() => scope.EnsureCanEditAsync(OvrReader.Policy, reference, header, ct)),
			CanDelete = canDeleteAny && await Allowed(() => scope.EnsureCanDeleteAsync(OvrReader.Policy, reference, header, ct)),
			// BR-OVR-004 / BR-ACC-002: the subject, once.
			CanAcknowledge = canSignAny && me == header.SubjectEmployeeId && !header.IsSignedByEmployee,
			// Rulings R10 / R12: the edit set without the employee-signed lock, while Pending, once.
			CanSupervisorSign = canEditAny && !header.IsSignedBySupervisor
				&& header.Status == Common.Records.RecordStatus.Pending
				&& await Allowed(() => scope.EnsureCanEditAsync(OvrReader.Policy, reference, OvrSigning.SupervisorSignRecord(header), ct))
		};
	}

	/// <summary>The check passes; a refusal (409, or 404 should the record have gone) is false.</summary>
	private static async Task<bool> Allowed(Func<Task> check)
	{
		try
		{
			await check();
			return true;
		}
		catch (Exception ex) when (ex is ConflictException or NotFoundException)
		{
			return false;
		}
	}
}

/// <summary>The OVR permission strings (<c>&lt;module&gt;.&lt;action&gt;</c>); the client uses the identical strings.</summary>
public static class OvrPermissions
{
	public const string View = "ovr.view";
	public const string Create = "ovr.create";
	public const string Edit = "ovr.edit";
	public const string Delete = "ovr.delete";
	public const string Acknowledge = "ovr.acknowledge";
}

/// <summary>BR-OVR-006: the OVR setup permission strings; Admin-only grants, plus the real-ADMIN check in <c>OvrSetupAccess</c>.</summary>
public static class OvrSettingsPermissions
{
	public const string View = "ovrsettings.view";
	public const string Create = "ovrsettings.create";
	public const string Edit = "ovrsettings.edit";
	public const string Delete = "ovrsettings.delete";
}
