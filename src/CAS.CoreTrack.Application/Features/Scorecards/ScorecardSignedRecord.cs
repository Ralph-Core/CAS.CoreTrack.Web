using System.Collections;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Scr;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// Scorecard's signature roles and completion rule, declared once (BR-SIG-001). Lowercase, as the
/// migrated scr.Signatures rows store them; the lifecycle compares case-insensitively.
/// </summary>
public static class ScorecardSigning
{
	public const string Employee = "employee";
	public const string Supervisor = "supervisor";

	public static readonly SignatureRoles Roles = new(Employee, Supervisor);

	/// <summary>BR-SIG-001: the employee's signature completes a scorecard.</summary>
	public static readonly CompletionRule Completion = CompletionRule.EmployeeOnly(Employee);

	/// <summary>
	/// The employee has signed: a live 'employee' signature, or a stored Completed status (a migrated
	/// Completed row is locked whatever its signatures say).
	/// </summary>
	public static bool IsSignedByEmployee(Scorecard scorecard) =>
		scorecard.Status == RecordStatus.Completed
		|| scorecard.Signatures.Any(s => !s.IsDeleted && SignatureRoles.Same(s.Role, Employee));
}

/// <summary>
/// Task 4 addendum ruling 4: scr.Signatures has <c>SignedByEmployeeId</c> and <c>Signature</c>, not
/// <see cref="ISignature"/>'s <c>EmployeeId</c> and <c>SignatureImage</c>, and Domain cannot implement an
/// Application interface. This wraps one row; every read and write goes to the row itself, so a
/// signature the lifecycle builds is the tracked entity EF saves.
/// </summary>
internal sealed class ScorecardSignatureEntry : ISignature
{
	/// <summary>For <c>new()</c> in the lifecycle: a fresh row.</summary>
	public ScorecardSignatureEntry() : this(new ScorecardSignature()) { }

	public ScorecardSignatureEntry(ScorecardSignature row) => Row = row;

	public ScorecardSignature Row { get; }

	public string Role { get => Row.Role; set => Row.Role = value; }
	public int EmployeeId { get => Row.SignedByEmployeeId; set => Row.SignedByEmployeeId = value; }
	public string SignatureImage { get => Row.Signature; set => Row.Signature = value; }
	public DateTime SignedAt { get => Row.SignedAt; set => Row.SignedAt = value; }

	/// <summary>ADR 0002: a soft-deleted signature neither blocks a re-sign nor completes the record.</summary>
	public bool IsDeleted => Row.IsDeleted;
}

/// <summary>
/// A tracked <see cref="Scorecard"/> (loaded with its Signatures) as the lifecycle and the record scope
/// see it. Status and Signatures write through to the entity, so the one save commits them together
/// (BR-SIG-005).
/// </summary>
internal sealed class ScorecardSignedRecord(Scorecard scorecard) : ISignedRecord<ScorecardSignatureEntry>
{
	public int SubjectEmployeeId => scorecard.EmployeeId;
	public int? CreatedBy => scorecard.CreatedBy;
	public int? DepartmentId => scorecard.DepartmentId;
	public bool IsSignedByEmployee => ScorecardSigning.IsSignedByEmployee(scorecard);

	public string Status { get => scorecard.Status; set => scorecard.Status = value; }

	public ICollection<ScorecardSignatureEntry> Signatures { get; } = new SignatureRows(scorecard.Signatures);

	/// <summary>Null in, null out, so a missing record still reaches the scope as null (404).</summary>
	public static ScorecardSignedRecord? Of(Scorecard? scorecard) => scorecard is null ? null : new(scorecard);

	/// <summary>The entity's signature rows seen as <see cref="ScorecardSignatureEntry"/>.</summary>
	private sealed class SignatureRows(ICollection<ScorecardSignature> rows) : ICollection<ScorecardSignatureEntry>
	{
		public int Count => rows.Count;
		public bool IsReadOnly => false;
		public void Add(ScorecardSignatureEntry item) => rows.Add(item.Row);
		public void Clear() => rows.Clear();
		public bool Contains(ScorecardSignatureEntry item) => rows.Contains(item.Row);
		public bool Remove(ScorecardSignatureEntry item) => rows.Remove(item.Row);

		public void CopyTo(ScorecardSignatureEntry[] array, int arrayIndex)
		{
			foreach (var row in rows) array[arrayIndex++] = new ScorecardSignatureEntry(row);
		}

		public IEnumerator<ScorecardSignatureEntry> GetEnumerator() =>
			rows.Select(row => new ScorecardSignatureEntry(row)).GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}
}
