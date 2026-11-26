using System.Collections;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// Performance Evaluation's signature roles and completion rule, declared once (BR-SIG-001). Lowercase, as the
/// migrated pev.Signatures rows store them; the lifecycle compares case-insensitively.
/// </summary>
public static class EvaluationSigning
{
	public const string Employee = "employee";
	public const string Supervisor = "supervisor";

	public static readonly SignatureRoles Roles = new(Employee, Supervisor);

	/// <summary>BR-PEV-005 / BR-SIG-001: the employee's signature completes an evaluation.</summary>
	public static readonly CompletionRule Completion = CompletionRule.EmployeeOnly(Employee);

	/// <summary>
	/// The employee has signed: an 'employee' signature (pev.Signatures has no IsDeleted, every row is live), or a
	/// stored Completed status (a migrated Completed row is locked whatever its signatures say).
	/// </summary>
	public static bool IsSignedByEmployee(Evaluation evaluation) =>
		evaluation.Status == RecordStatus.Completed
		|| evaluation.Signatures.Any(s => SignatureRoles.Same(s.Role, Employee));
}

/// <summary>
/// pev.Signatures has <c>SignedByEmployeeId</c> and <c>Signature</c>, not <see cref="ISignature"/>'s names, and Domain
/// cannot implement an Application interface (as ScorecardSignatureEntry). Every read and write goes to the row, so
/// a signature the lifecycle builds is the tracked entity EF saves. No IsDeleted column: the interface's default
/// (false) applies.
/// </summary>
internal sealed class EvaluationSignatureEntry : ISignature
{
	/// <summary>For <c>new()</c> in the lifecycle: a fresh row.</summary>
	public EvaluationSignatureEntry() : this(new EvaluationSignature()) { }

	public EvaluationSignatureEntry(EvaluationSignature row) => Row = row;

	public EvaluationSignature Row { get; }

	public string Role { get => Row.Role; set => Row.Role = value; }
	public int EmployeeId { get => Row.SignedByEmployeeId; set => Row.SignedByEmployeeId = value; }
	public string SignatureImage { get => Row.Signature; set => Row.Signature = value; }

	/// <summary>D6: the lifecycle stamps it from IDateTimeProvider, so the column's GETDATE() default is never used.</summary>
	public DateTime SignedAt { get => Row.SignedAt; set => Row.SignedAt = value; }
}

/// <summary>
/// A tracked <see cref="Evaluation"/> (loaded with its Signatures) as the lifecycle and the record scope see it.
/// <see cref="DepartmentId"/> is the department STORED on the evaluation (BR-PEV-011: HR's SFR3 narrowing judges it).
/// Status and Signatures write through to the entity, so the one save commits them together (BR-SIG-005).
/// </summary>
internal sealed class EvaluationSignedRecord(Evaluation evaluation) : ISignedRecord<EvaluationSignatureEntry>
{
	public int SubjectEmployeeId => evaluation.EmployeeId;
	public int? CreatedBy => evaluation.CreatedBy;
	public int? DepartmentId => evaluation.DepartmentId;
	public bool IsSignedByEmployee => EvaluationSigning.IsSignedByEmployee(evaluation);

	public string Status { get => evaluation.Status; set => evaluation.Status = value; }

	public ICollection<EvaluationSignatureEntry> Signatures { get; } = new SignatureRows(evaluation.Signatures);

	/// <summary>Null in, null out, so a missing evaluation still reaches the scope as null (404).</summary>
	public static EvaluationSignedRecord? Of(Evaluation? evaluation) => evaluation is null ? null : new(evaluation);

	private sealed class SignatureRows(ICollection<EvaluationSignature> rows) : ICollection<EvaluationSignatureEntry>
	{
		public int Count => rows.Count;
		public bool IsReadOnly => false;
		public void Add(EvaluationSignatureEntry item) => rows.Add(item.Row);
		public void Clear() => rows.Clear();
		public bool Contains(EvaluationSignatureEntry item) => rows.Contains(item.Row);
		public bool Remove(EvaluationSignatureEntry item) => rows.Remove(item.Row);

		public void CopyTo(EvaluationSignatureEntry[] array, int arrayIndex)
		{
			foreach (var row in rows) array[arrayIndex++] = new EvaluationSignatureEntry(row);
		}

		public IEnumerator<EvaluationSignatureEntry> GetEnumerator() =>
			rows.Select(row => new EvaluationSignatureEntry(row)).GetEnumerator();

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}
}
