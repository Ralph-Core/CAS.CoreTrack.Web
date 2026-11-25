using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Records;

namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// The id a module would report for a missing record. <see cref="NotFound"/> is the ONE way an
/// out-of-scope or missing record is reported (BR-ACC-005): the message is exactly
/// <see cref="NotFoundException.For"/>'s, so a hidden record and a missing one are indistinguishable.
/// </summary>
/// <param name="Entity">Entity name as the module reports it ("Evaluation", "Session").</param>
/// <param name="Id">The route id.</param>
public readonly record struct RecordRef(string Entity, object Id)
{
	public NotFoundException NotFound() => NotFoundException.For(Entity, Id);

	/// <summary>The reference used for <see cref="IRecordScope.EnsureCanCreateAboutAsync"/>.</summary>
	public static RecordRef Employee(int employeeId) => new("Employee", employeeId);
}

/// <summary>Which side of a record a signature is for.</summary>
public enum SignerRole
{
	/// <summary>The employee the record is about (Role = 'Employee', EVR 'Trainee').</summary>
	Employee,

	/// <summary>Any signer other than the employee (Role = 'Supervisor', PIP check-in 'Manager', EVR 'Head'/'Approver').</summary>
	Supervisor
}

/// <summary>
/// Record-level access (ADR 0006): which records the caller may list, view, create, edit, delete
/// and sign, under a module's <see cref="ScopePolicy"/>. Every record service goes through it.
/// The caller's types come only from <c>ICurrentUser.GetAccessTypeCodesAsync</c>.
/// </summary>
/// <remarks>
/// Outcomes (BR-ACC-005, design §3.5): a record the caller cannot see throws
/// <see cref="NotFoundException"/> with exactly the message of a missing id; a visible record
/// whose action is refused throws <see cref="ConflictException"/>.
/// <para>Contract for module services:</para>
/// <list type="number">
/// <item>Pass the lookup result straight in, null included: the <c>record</c> parameters accept
/// null, so a missing id and a hidden one take the same path. A module never throws its own
/// <see cref="NotFoundException"/> for a scoped entity (if it must, use <see cref="RecordRef.NotFound"/>).</item>
/// <item>Call <see cref="EnsureCanCreateAboutAsync"/> BEFORE any FK or existence check on the
/// subject employee. It answers an unknown employee and an out-of-scope one with the same 404;
/// an earlier "employee missing" 409 would tell the caller which ids exist.</item>
/// <item>The subject comments on and signs their own record through
/// <see cref="EnsureCanSignAsync"/> with <see cref="SignerRole.Employee"/>, never through
/// <see cref="EnsureCanEditAsync"/>. Edit and delete of a record about yourself are refused for
/// every type, Admin included (BR-ACC-004 as applied by the record scope; pending Ralph's confirmation).</item>
/// </list>
/// <code>
/// // ADR 0002: available rows only, so a deleted record is the same 404 as a missing one.
/// var row = await executor.FirstOrDefaultAsync(repo.Query().Where(e => e.EvaluationId == id &amp;&amp; !e.IsDeleted).ProjectToType&lt;EvaluationScope&gt;());
/// await scope.EnsureCanEditAsync(ScopePolicies.EmployeeRecord, new RecordRef("Evaluation", id), row);
/// var page = await scope.ApplyAsync(repo.Query().Where(e => !e.IsDeleted), ScopePolicies.EmployeeRecord, e => e.EmployeeId); // before paging
/// </code>
/// </remarks>
public interface IRecordScope
{
	/// <summary>
	/// The list/table filter (apply before paging so counts never include hidden rows). Async
	/// because the caller's team, department and the senior-staff ids are looked up first; the
	/// returned query filters with <c>Contains</c> over those in-memory ids only, so it
	/// translates to SQL.
	/// </summary>
	/// <param name="subjectEmployeeId">The mapped column holding the subject's employee id, e.g. <c>e =&gt; e.EmployeeId</c>.</param>
	/// <exception cref="InvalidOperationException">The policy has <see cref="ScopePolicy.DepartmentLimits"/>:
	/// use the overload that names the record's department column.</exception>
	Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, ScopePolicy policy,
		Expression<Func<T, int>> subjectEmployeeId, CancellationToken ct = default);

	/// <summary>
	/// The list/table filter for a policy with <see cref="ScopePolicy.DepartmentLimits"/> (e.g.
	/// <see cref="ScopePolicies.PerformanceEvaluation"/>): as the other overload, and a narrowed type
	/// reaches a row only when <paramref name="recordDepartmentId"/> is in its set. Pass the
	/// department STORED on the record (the one <see cref="IScopedRecord.DepartmentId"/> carries for the
	/// single-record checks), so the list and the checks agree. Works for any policy.
	/// </summary>
	/// <param name="recordDepartmentId">The mapped column holding the record's stored department, e.g. <c>e =&gt; e.DepartmentId</c>.</param>
	Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, ScopePolicy policy,
		Expression<Func<T, int>> subjectEmployeeId, Expression<Func<T, int?>> recordDepartmentId,
		CancellationToken ct = default);

	/// <summary>Throws <see cref="NotFoundException"/> when the record is missing or out of scope.</summary>
	Task EnsureCanViewAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		CancellationToken ct = default);

	/// <summary>
	/// BR-ACC-004: about yourself throws <see cref="ConflictException"/>. An unknown or
	/// out-of-scope employee throws <see cref="NotFoundException"/> with the message of
	/// <see cref="RecordRef.Employee"/>. In scope without a create right (HR, Agent) throws
	/// <see cref="ConflictException"/>. Call it before any FK or existence check on the employee.
	/// </summary>
	Task EnsureCanCreateAboutAsync(ScopePolicy policy, int employeeId, CancellationToken ct = default);

	/// <summary>
	/// BR-SIG-002. Missing or out of scope: <see cref="NotFoundException"/>. Visible but signed,
	/// not own, read-only, or about the caller: <see cref="ConflictException"/>. Not for the
	/// subject's own comment: that goes through <see cref="EnsureCanSignAsync"/> with <see cref="SignerRole.Employee"/>.
	/// </summary>
	Task EnsureCanEditAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		CancellationToken ct = default);

	/// <summary>
	/// BR-SIG-002. Missing or out of scope: <see cref="NotFoundException"/>. Visible but signed
	/// (and no delete-signed type), not own, read-only, or about the caller: <see cref="ConflictException"/>.
	/// </summary>
	Task EnsureCanDeleteAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		CancellationToken ct = default);

	/// <summary>
	/// Who may put a signature of <paramref name="role"/> on the record. Missing or out of scope:
	/// <see cref="NotFoundException"/>. <see cref="SignerRole.Employee"/>: the caller must be the
	/// subject (BR-ACC-002), else <see cref="ConflictException"/>. <see cref="SignerRole.Supervisor"/>:
	/// the caller must reach the record through a non-read-only type and must not be the subject,
	/// else <see cref="ConflictException"/>. It checks WHO only: whether the record is already
	/// signed, ordering and status belong to the signature lifecycle (Task 7).
	/// </summary>
	Task EnsureCanSignAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		SignerRole role, CancellationToken ct = default);
}
