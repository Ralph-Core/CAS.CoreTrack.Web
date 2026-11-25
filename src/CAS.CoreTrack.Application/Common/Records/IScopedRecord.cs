namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// What the record scope (ADR 0006) needs to know about one employee record. Modules project
/// their entity into this shape (or into <see cref="ScopedRecord"/>) before calling
/// <c>IRecordScope.EnsureCan…Async</c>.
/// </summary>
public interface IScopedRecord
{
	/// <summary>The HRIS employee the record is about. Reach and the senior-staff overlay test this id.</summary>
	int SubjectEmployeeId { get; }

	/// <summary>
	/// The HRIS EmployeeId of whoever created the record, as <c>AuditableEntityInterceptor</c> stamps
	/// it (ADR 0010). "Own" for DL/STL/TL edit and delete means
	/// <c>CreatedBy == ICurrentUser.GetEmployeeIdAsync()</c> (BR-SIG-002).
	/// </summary>
	int? CreatedBy { get; }

	/// <summary>
	/// The subject's department as stored on the record. It is NOT used for Department reach: that
	/// compares the subject's CURRENT department from the employee directory with the caller's
	/// (BR-ACC-001, as the Ops Portal's PipVisibility did). It IS what a policy's
	/// <c>ScopePolicy.DepartmentLimits</c> test (BR-PEV-011: HR sees Performance Evaluations stored
	/// under an SFR3 department), so a module with such a policy must fill it with the stored value.
	/// </summary>
	int? DepartmentId { get; }

	/// <summary>The employee has signed. A signed record is locked for edit (BR-SIG-002).</summary>
	bool IsSignedByEmployee { get; }
}

/// <summary>Plain carrier for <see cref="IScopedRecord"/> when the entity does not implement it.</summary>
public sealed record ScopedRecord(int SubjectEmployeeId, int? CreatedBy, int? DepartmentId, bool IsSignedByEmployee)
	: IScopedRecord;
