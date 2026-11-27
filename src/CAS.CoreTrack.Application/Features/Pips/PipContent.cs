using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Common.Text;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>A performance issue after sanitising: both fields non-empty (BR-PIP-002).</summary>
internal sealed record PipCleanIssue(string Issue, string IssueDetails);

/// <summary>
/// The PIP's rich text (Issue, IssueDetails, check-in notes) through the shared sanitiser and the Scorecard's limits,
/// in its order (BR-SCR-007 / Coaching's PerfConcerns pattern): PreCheck the raw value, sanitise (an
/// <see cref="ArgumentException"/> is the guard refusing it: TooLarge), then the limits. Emptiness is judged on the
/// sanitised content (<see cref="RichText.IsEmpty"/>): Quill's "&lt;p&gt;&lt;br&gt;&lt;/p&gt;" is empty, an image or a
/// table alone is content, as the old <c>DocumentHelper.IsHtmlEmpty</c>.
/// </summary>
internal sealed class PipContent(IRichTextSanitizer sanitizer)
{
	/// <summary>
	/// BR-PIP-002 / ruling R8: every raw field is checked first; then a fully empty row is dropped, a row with exactly one
	/// empty field is refused on that field (<c>Issues[i].Issue</c> / <c>Issues[i].IssueDetails</c>), and at least one
	/// complete row is required (<c>Issues</c>).
	/// </summary>
	public List<PipCleanIssue> Issues(IReadOnlyList<PipIssueRequest>? rows)
	{
		rows ??= [];
		for (var i = 0; i < rows.Count; i++)
		{
			PreCheck($"Issues[{i}].Issue", rows[i]?.Issue, PipMessages.Issue);
			PreCheck($"Issues[{i}].IssueDetails", rows[i]?.IssueDetails, PipMessages.IssueDetails);
		}

		var clean = new List<PipCleanIssue>();
		for (var i = 0; i < rows.Count; i++)
		{
			var issue = Sanitize($"Issues[{i}].Issue", rows[i]?.Issue, PipMessages.Issue);
			var details = Sanitize($"Issues[{i}].IssueDetails", rows[i]?.IssueDetails, PipMessages.IssueDetails);
			var (issueEmpty, detailsEmpty) = (RichText.IsEmpty(issue), RichText.IsEmpty(details));

			if (issueEmpty && detailsEmpty) continue; // DataEntry.jsx:103-106: an empty card is not sent
			if (issueEmpty) throw Refused($"Issues[{i}].Issue", PipMessages.IssueRequired);
			if (detailsEmpty) throw Refused($"Issues[{i}].IssueDetails", PipMessages.IssueDetailsRequired);

			Check($"Issues[{i}].Issue", issue, PipMessages.Issue);
			Check($"Issues[{i}].IssueDetails", details, PipMessages.IssueDetails);
			clean.Add(new PipCleanIssue(issue.Html, details.Html));
		}

		return clean.Count > 0 ? clean : throw Refused("Issues", PipMessages.AtLeastOneIssue);
	}

	/// <summary>BR-PIP-003: one required rich note, keyed to its objective (<c>Notes.{objectiveId}</c>).</summary>
	public string Note(int objectiveId, string? raw)
	{
		var field = NoteKey(objectiveId);
		PreCheck(field, raw, PipMessages.Note);
		var content = Sanitize(field, raw, PipMessages.Note);
		if (RichText.Check(content, PipRules.RichTextLimits, PipMessages.Note) is { } message) throw Refused(field, message);
		return content.Html;
	}

	/// <summary>The 400 key of an objective's note: the objective id, so a missing objective has a key too.</summary>
	public static string NoteKey(int objectiveId) => $"Notes.{objectiveId}";

	public static ValidationException Refused(string field, string message) =>
		new(new Dictionary<string, string[]> { [field] = [message] });

	private static void PreCheck(string field, string? raw, RichTextMessages messages)
	{
		if (RichText.PreCheck(raw, PipRules.RichTextLimits, messages) is { } refused) throw Refused(field, refused);
	}

	private RichTextContent Sanitize(string field, string? raw, RichTextMessages messages)
	{
		try
		{
			return sanitizer.Sanitize(raw);
		}
		catch (ArgumentException)
		{
			throw Refused(field, messages.TooLarge);
		}
	}

	private static void Check(string field, RichTextContent content, RichTextMessages messages)
	{
		if (RichText.Check(content, PipRules.RichTextLimits, messages) is { } message) throw Refused(field, message);
	}
}

/// <summary>
/// The caller's flags on a PIP and its check-ins (ruling R15), decided by the SAME checks the endpoints run: the
/// action's permission, then the record scope under the action's policy (a refusal is a 409 there, false here).
/// </summary>
internal sealed class PipAccess(IRecordScope scope, ICurrentUser currentUser, IEmployeeDirectory directory)
{
	public async Task<PipDetailDto> WithFlagsAsync(PipDetailDto detail, PipHeader header, CancellationToken ct)
	{
		var canEditAny = await currentUser.HasPermissionAsync("pip.edit", ct);
		var canDeleteAny = await currentUser.HasPermissionAsync("pip.delete", ct);
		var canSignAny = await currentUser.HasPermissionAsync("pip.acknowledge", ct);
		var me = await directory.CurrentEmployeeIdAsync(ct);
		var isSubject = me == header.SubjectEmployeeId;
		var reference = PipReader.Ref(header.SessionId);

		// BR-PIP-005: adding is not stopped by the PIP's signature, so the add check sees the PIP unsigned.
		var addRecord = new ScopedRecord(header.SubjectEmployeeId, header.CreatedBy, header.DepartmentId, IsSignedByEmployee: false);

		var checkIns = new List<PipCheckInDto>();
		foreach (var checkIn in detail.CheckIns)
		{
			var record = new ScopedRecord(header.SubjectEmployeeId, header.CreatedBy, header.DepartmentId, checkIn.IsSignedByEmployee);
			var checkInRef = PipReader.CheckInRef(checkIn.CheckInId);
			checkIns.Add(checkIn with
			{
				CanEdit = canEditAny && await Allowed(() => scope.EnsureCanEditAsync(PipReader.CheckInPolicy, checkInRef, record, ct)),
				CanDelete = canDeleteAny && await Allowed(() => scope.EnsureCanDeleteAsync(PipReader.CheckInPolicy, checkInRef, record, ct)),
				CanAcknowledge = canSignAny && isSubject && !checkIn.IsSignedByEmployee
			});
		}

		return detail with
		{
			CanEdit = canEditAny && await Allowed(() => scope.EnsureCanEditAsync(PipReader.Policy, reference, header, ct)),
			// BR-PIP-008 (FR I2): the delete endpoint's record (an employee-signed live check-in counts as signed).
			CanDelete = canDeleteAny && await Allowed(() => scope.EnsureCanDeleteAsync(PipReader.Policy, reference,
				PipSigning.DeleteRecord(header, header.AnyCheckInSignedByEmployee), ct)),
			CanAddCheckIn = canEditAny && await Allowed(() => scope.EnsureCanEditAsync(PipReader.CheckInPolicy, reference, addRecord, ct)),
			// BR-ACC-002 / ruling R10: the subject, once (the lifecycle's own checks: the subject signs, not twice).
			CanAcknowledge = canSignAny && isSubject && !header.IsSignedByEmployee,
			CheckIns = checkIns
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
