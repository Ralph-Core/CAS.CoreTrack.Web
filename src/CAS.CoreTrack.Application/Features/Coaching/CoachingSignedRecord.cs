using System.Collections;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>
/// Coaching's signature roles and completion rule, declared once (BR-SIG-001). Lowercase, as the migrated
/// cch.Signatures rows store them; the lifecycle compares case-insensitively.
/// </summary>
public static class CoachingSigning
{
	public const string Employee = "employee";
	public const string Supervisor = "supervisor";

	public static readonly SignatureRoles Roles = new(Employee, Supervisor);

	/// <summary>BR-CCH-004 / BR-SIG-001: the coached employee's signature completes a log.</summary>
	public static readonly CompletionRule Completion = CompletionRule.EmployeeOnly(Employee);

	/// <summary>
	/// The employee has signed: an 'employee' signature (cch.Signatures has no IsDeleted, every row is live), or a
	/// stored Completed status (a migrated Completed row is locked whatever its signatures say).
	/// </summary>
	public static bool IsSignedByEmployee(CoachingSession session) =>
		session.Status == RecordStatus.Completed
		|| session.Signatures.Any(s => SignatureRoles.Same(s.Role, Employee));
}

/// <summary>
/// cch.Signatures has <c>SignedByEmployeeId</c> and <c>Signature</c>, not <see cref="ISignature"/>'s names, and Domain
/// cannot implement an Application interface (as EvaluationSignatureEntry). Every read and write goes to the row, so a
/// signature the lifecycle builds is the tracked entity EF saves. No IsDeleted column: the interface's default
/// (false) applies.
/// </summary>
internal sealed class CoachingSignatureEntry : ISignature
{
	/// <summary>For <c>new()</c> in the lifecycle: a fresh row.</summary>
	public CoachingSignatureEntry() : this(new CoachingSignature()) { }

	public CoachingSignatureEntry(CoachingSignature row) => Row = row;

	public CoachingSignature Row { get; }

	public string Role { get => Row.Role; set => Row.Role = value; }
	public int EmployeeId { get => Row.SignedByEmployeeId; set => Row.SignedByEmployeeId = value; }
	public string SignatureImage { get => Row.Signature; set => Row.Signature = value; }

	/// <summary>D6: the lifecycle stamps it from IDateTimeProvider, so the column's GETDATE() default is never used.</summary>
	public DateTime SignedAt { get => Row.SignedAt; set => Row.SignedAt = value; }
}

/// <summary>
/// A tracked <see cref="CoachingSession"/> (loaded with its Signatures) as the lifecycle and the record scope see it.
/// <see cref="CreatedBy"/> is the writer (ADR 0010: "own" for DL/STL/TL, BR-SIG-002). Status and Signatures write
/// through to the entity, so the one save commits them together (BR-SIG-005).
/// </summary>
internal sealed class CoachingSignedRecord(CoachingSession session) : ISignedRecord<CoachingSignatureEntry>
{
	public int SubjectEmployeeId => session.EmployeeId;
	public int? CreatedBy => session.CreatedBy;
	public int? DepartmentId => session.DepartmentId;
	public bool IsSignedByEmployee => CoachingSigning.IsSignedByEmployee(session);

	public string Status { get => session.Status; set => session.Status = value; }

	public ICollection<CoachingSignatureEntry> Signatures { get; } = new SignatureRows(session.Signatures);

	/// <summary>Null in, null out, so a missing log still reaches the scope as null (404).</summary>
	public static CoachingSignedRecord? Of(CoachingSession? session) => session is null ? null : new(session);

	private sealed class SignatureRows(ICollection<CoachingSignature> rows) : ICollection<CoachingSignatureEntry>
	{
		public int Count => rows.Count;
		public bool IsReadOnly => false;
		public void Add(CoachingSignatureEntry item) => rows.Add(item.Row);
		public void Clear() => rows.Clear();
		public bool Contains(CoachingSignatureEntry item) => rows.Contains(item.Row);
		public bool Remove(CoachingSignatureEntry item) => rows.Remove(item.Row);

		public void CopyTo(CoachingSignatureEntry[] array, int arrayIndex)
		{
			foreach (var row in rows) array[arrayIndex++] = new CoachingSignatureEntry(row);
		}

		public IEnumerator<CoachingSignatureEntry> GetEnumerator() =>
			rows.Select(row => new CoachingSignatureEntry(row)).GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}
}
