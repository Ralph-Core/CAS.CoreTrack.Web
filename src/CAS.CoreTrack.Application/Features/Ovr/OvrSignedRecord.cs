using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Pips;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// The OVR's signature roles and completion, declared once (BR-OVR-004). Spelled as CK_Signatures_Role stores them.
/// </summary>
public static class OvrSigning
{
	public const string Employee = "Employee";
	public const string Supervisor = "Supervisor";

	/// <summary>ovr.Signatures: the supervisor signs (at create or later), the subject acknowledges.</summary>
	public static readonly SignatureRoles Roles = new(Employee, Supervisor);

	/// <summary>BR-OVR-004 (overrides BR-SIG-001): Completed only when BOTH an Employee and a Supervisor signature exist.</summary>
	public static readonly CompletionRule Completion = CompletionRule.AllOf(Employee, Supervisor);

	public static bool IsSignedBy(OvrViolationReport report, string role) =>
		report.Signatures.Any(s => SignatureRoles.Same(s.Role, role));

	/// <summary>
	/// Rulings R10 / R12: the record the SUPERVISOR-SIGN check sees. Supervisor-sign is not an edit: the same people
	/// who may edit (Admin/OM/BPM any in scope, DL/STL/TL the creator; never the subject) may sign, but the
	/// employee-signed lock of BR-SIG-002 does not apply, so the record is passed as not employee-signed. The service and
	/// the detail's CanSupervisorSign flag both build it here. Null in, null out.
	/// </summary>
	internal static ScopedRecord? SupervisorSignRecord(IScopedRecord? report) =>
		report is null ? null
			: new ScopedRecord(report.SubjectEmployeeId, report.CreatedBy, report.DepartmentId, IsSignedByEmployee: false);
}

/// <summary>ovr.Signatures as <see cref="ISignature"/> (Domain cannot implement an Application interface), as PIP's.</summary>
internal sealed class OvrSignatureEntry : ISignature
{
	public OvrSignatureEntry() : this(new OvrSignature()) { }

	public OvrSignatureEntry(OvrSignature row) => Row = row;

	public OvrSignature Row { get; }

	public string Role { get => Row.Role; set => Row.Role = value; }
	public int EmployeeId { get => Row.SignedByEmployeeId ?? 0; set => Row.SignedByEmployeeId = value; }
	public string SignatureImage { get => Row.Signature; set => Row.Signature = value; }

	/// <summary>The lifecycle stamps it from IDateTimeProvider; the column's GETDATE() default is never used (ADR 0009).</summary>
	public DateTime SignedAt { get => Row.SignedAt; set => Row.SignedAt = value; }
}

/// <summary>
/// A tracked <see cref="OvrViolationReport"/> (loaded with its Signatures) as the lifecycle and the record scope see it.
/// <see cref="CreatedBy"/> is the writer (ADR 0010: "own" for DL/STL/TL, BR-SIG-002 / BR-OVR-007). Status and
/// Signatures write through to the entity, so the one save commits them together (BR-SIG-005).
/// </summary>
internal sealed class OvrSignedRecord(OvrViolationReport report) : ISignedRecord<OvrSignatureEntry>
{
	public int SubjectEmployeeId => report.EmployeeId;
	public int? CreatedBy => report.CreatedBy;
	public int? DepartmentId => report.DepartmentId;

	/// <summary>"Signed" (glossary) = the employee signed: the form fields are locked (BR-SIG-002).</summary>
	public bool IsSignedByEmployee => OvrSigning.IsSignedBy(report, OvrSigning.Employee);

	public string Status { get => report.Status; set => report.Status = value; }

	public ICollection<OvrSignatureEntry> Signatures { get; } =
		new SignatureRows<OvrSignature, OvrSignatureEntry>(report.Signatures, row => new(row), entry => entry.Row);

	/// <summary>Null in, null out, so a missing report still reaches the scope as null (404).</summary>
	public static OvrSignedRecord? Of(OvrViolationReport? report) => report is null ? null : new(report);
}
