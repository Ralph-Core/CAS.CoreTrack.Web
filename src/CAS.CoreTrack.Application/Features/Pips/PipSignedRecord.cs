using System.Collections;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// The PIP's and the check-in's signature roles, declared once (BR-PIP-006, ruling R3). Spelled exactly as the
/// CHECK constraints store them (CK_Signatures_Role, CK_WeeklyCheckInSignatures_Role); the lifecycle compares
/// case-insensitively, and the SQL Server columns are case-insensitive.
/// </summary>
public static class PipSigning
{
	public const string Employee = "Employee";
	public const string Supervisor = "Supervisor";
	public const string Manager = "Manager";

	/// <summary>pip.Signatures: the supervisor signs at create, the employee acknowledges.</summary>
	public static readonly SignatureRoles PipRoles = new(Employee, Supervisor);

	/// <summary>pip.WeeklyCheckInSignatures: the manager signs at create, the employee acknowledges.</summary>
	public static readonly SignatureRoles CheckInRoles = new(Employee, Manager);

	/// <summary>"Signed" (glossary) = the EMPLOYEE signed the PIP itself; check-ins do not count.</summary>
	public static bool IsSignedByEmployee(PipSession session) =>
		session.Signatures.Any(s => SignatureRoles.Same(s.Role, Employee));

	/// <summary>
	/// BR-PIP-008 (FR I2): the PIP as the DELETE rule sees it. A DL/STL/TL creator deletes only an unsigned PIP, and for
	/// delete the PIP counts as signed when the employee signed the PIP itself OR any live check-in (Admin/OM/BPM delete
	/// even signed, so they are unaffected). Edit (BR-SIG-002 / ruling R9) keeps the PIP's own signature. The service and
	/// the detail's CanDelete flag both build their record here, so the flag and the endpoint agree. Null in, null out.
	/// </summary>
	internal static ScopedRecord? DeleteRecord(IScopedRecord? pip, bool anyLiveCheckInSignedByEmployee) =>
		pip is null ? null
			: new ScopedRecord(pip.SubjectEmployeeId, pip.CreatedBy, pip.DepartmentId,
				IsSignedByEmployee: pip.IsSignedByEmployee || anyLiveCheckInSignedByEmployee);

	/// <summary>The employee signed this check-in (BR-PIP-005: it is locked).</summary>
	public static bool IsSignedByEmployee(PipWeeklyCheckIn checkIn) =>
		checkIn.Signatures.Any(s => SignatureRoles.Same(s.Role, Employee));
}

/// <summary>
/// pip.Signatures as <see cref="ISignature"/> (Domain cannot implement an Application interface, as
/// CoachingSignatureEntry). Every read and write goes to the row, so a signature the lifecycle builds is the
/// tracked entity EF saves. No IsDeleted column: the interface's default (false) applies.
/// </summary>
internal sealed class PipSignatureEntry : ISignature
{
	public PipSignatureEntry() : this(new PipSignature()) { }

	public PipSignatureEntry(PipSignature row) => Row = row;

	public PipSignature Row { get; }

	public string Role { get => Row.Role; set => Row.Role = value; }
	public int EmployeeId { get => Row.SignedByEmployeeId ?? 0; set => Row.SignedByEmployeeId = value; }
	public string SignatureImage { get => Row.Signature; set => Row.Signature = value; }

	/// <summary>D6: the lifecycle stamps it from IDateTimeProvider; the column's GETDATE() default is never used.</summary>
	public DateTime SignedAt { get => Row.SignedAt; set => Row.SignedAt = value; }
}

/// <summary>pip.WeeklyCheckInSignatures as <see cref="ISignature"/>; as <see cref="PipSignatureEntry"/>.</summary>
internal sealed class PipCheckInSignatureEntry : ISignature
{
	public PipCheckInSignatureEntry() : this(new PipCheckInSignature()) { }

	public PipCheckInSignatureEntry(PipCheckInSignature row) => Row = row;

	public PipCheckInSignature Row { get; }

	public string Role { get => Row.Role; set => Row.Role = value; }
	public int EmployeeId { get => Row.SignedByEmployeeId ?? 0; set => Row.SignedByEmployeeId = value; }
	public string SignatureImage { get => Row.Signature; set => Row.Signature = value; }
	public DateTime SignedAt { get => Row.SignedAt; set => Row.SignedAt = value; }
}

/// <summary>
/// A tracked <see cref="PipSession"/> (loaded with its Signatures) as the lifecycle and the record scope see it.
/// <see cref="CreatedBy"/> is the writer (ADR 0010: "own" for DL/STL/TL, BR-SIG-002 / BR-PIP-008). Status and
/// Signatures write through to the entity, so the one save commits them together (BR-SIG-005).
/// </summary>
internal sealed class PipSignedRecord(PipSession session) : ISignedRecord<PipSignatureEntry>
{
	public int SubjectEmployeeId => session.EmployeeId;
	public int? CreatedBy => session.CreatedBy;
	public int? DepartmentId => session.DepartmentId;
	public bool IsSignedByEmployee => PipSigning.IsSignedByEmployee(session);

	public string Status { get => session.Status; set => session.Status = value; }

	public ICollection<PipSignatureEntry> Signatures { get; } =
		new SignatureRows<PipSignature, PipSignatureEntry>(session.Signatures, row => new(row), entry => entry.Row);

	/// <summary>Null in, null out, so a missing PIP still reaches the scope as null (404).</summary>
	public static PipSignedRecord? Of(PipSession? session) => session is null ? null : new(session);
}

/// <summary>
/// A tracked check-in (loaded with its Signatures) under its PIP, as the lifecycle and the check-in scope policy see
/// it (ruling R11). The subject and department are the PIP's; <see cref="CreatedBy"/> is the PIP's CREATOR (not the
/// check-in's own CreatedBy, which holds old user ids on migrated rows, open question (ag)): that is who
/// <see cref="PipReader.CheckInPolicy"/>'s ExtraEditors and the "own" delete rule look for (BR-PIP-005, BR-PIP-008).
/// <see cref="IsSignedByEmployee"/> is the check-in's OWN employee signature, so the until-signed lock is per check-in.
/// A check-in has no stored status: <see cref="Status"/> reads Completed once the employee signed it (the lifecycle's
/// signed lock) and cannot be written; the PIP's status is recomputed by <see cref="PipRules.IsCompleted"/>.
/// </summary>
internal sealed class PipCheckInSignedRecord(PipWeeklyCheckIn checkIn, PipSession session) : ISignedRecord<PipCheckInSignatureEntry>
{
	public int SubjectEmployeeId => session.EmployeeId;
	public int? CreatedBy => session.CreatedBy;
	public int? DepartmentId => session.DepartmentId;
	public bool IsSignedByEmployee => PipSigning.IsSignedByEmployee(checkIn);

	public string Status
	{
		get => IsSignedByEmployee ? RecordStatus.Completed : RecordStatus.Pending;
		set => throw new InvalidOperationException("A check-in has no stored status; the PIP's status is recomputed instead.");
	}

	public ICollection<PipCheckInSignatureEntry> Signatures { get; } =
		new SignatureRows<PipCheckInSignature, PipCheckInSignatureEntry>(checkIn.Signatures, row => new(row), entry => entry.Row);

	public static PipCheckInSignedRecord? Of(PipWeeklyCheckIn? checkIn, PipSession? session) =>
		checkIn is null || session is null ? null : new(checkIn, session);
}

/// <summary>The entity's signature rows seen as the lifecycle's <see cref="ISignature"/> entries (write-through).</summary>
internal sealed class SignatureRows<TRow, TEntry>(ICollection<TRow> rows, Func<TRow, TEntry> wrap, Func<TEntry, TRow> unwrap)
	: ICollection<TEntry>
{
	public int Count => rows.Count;
	public bool IsReadOnly => false;
	public void Add(TEntry item) => rows.Add(unwrap(item));
	public void Clear() => rows.Clear();
	public bool Contains(TEntry item) => rows.Contains(unwrap(item));
	public bool Remove(TEntry item) => rows.Remove(unwrap(item));

	public void CopyTo(TEntry[] array, int arrayIndex)
	{
		foreach (var row in rows) array[arrayIndex++] = wrap(row);
	}

	public IEnumerator<TEntry> GetEnumerator() => rows.Select(wrap).GetEnumerator();

	IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
