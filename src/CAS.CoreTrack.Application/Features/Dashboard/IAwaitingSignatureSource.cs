using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>
/// A module's Home "awaiting your signature" count (BR-ACC-007). One per module; found by the
/// assembly scan (<see cref="DashboardSourceRegistration"/>), so a module plan adds a class and
/// edits nothing else. Subclass <see cref="AwaitingSignatureSource{T}"/> rather than implementing
/// this directly: the base is where BR-ACC-007 is enforced.
/// </summary>
public interface IAwaitingSignatureSource
{
	/// <summary>One of <see cref="DashboardModuleKeys"/>.</summary>
	string ModuleKey { get; }

	/// <summary>Records about the caller that wait for the caller's Employee signature.</summary>
	Task<int> CountAsync(CancellationToken ct = default);
}

/// <summary>
/// BR-ACC-007 for one module, split in two:
/// <list type="bullet">
/// <item>The base enforces "about me": <c>subject == me</c> (HRIS EmployeeId from
/// <see cref="ICurrentUser"/>), and a login with no EmployeeId counts 0.</item>
/// <item>The module's <see cref="AwaitingEmployeeSignature"/> predicate owns "Pending and no
/// Employee signature"; the base cannot know the module's status or signature tables.</item>
/// </list>
/// Each module's source test is named <c>BR_ACC_007_…</c>. Deliberately NOT passed through
/// <c>IRecordScope</c>: the subject may always open and sign their own record (BR-ACC-002), so a
/// policy must not hide them.
/// </summary>
/// <typeparam name="T">The module's entity (or projection) the query is over.</typeparam>
public abstract class AwaitingSignatureSource<T>(ICurrentUser currentUser, IQueryExecutor executor)
	: IAwaitingSignatureSource
{
	public abstract string ModuleKey { get; }

	/// <summary>The module's AVAILABLE records (ADR 0002: <c>!IsDeleted</c>), unfiltered otherwise.</summary>
	protected abstract IQueryable<T> Query();

	/// <summary>The mapped column holding the subject's HRIS EmployeeId, e.g. <c>e =&gt; e.EmployeeId</c>.</summary>
	protected abstract Expression<Func<T, int>> SubjectEmployeeId { get; }

	/// <summary>
	/// "Pending and no Employee signature", translatable, e.g.
	/// <c>e =&gt; e.Status == RecordStatus.Pending &amp;&amp; !e.Signatures.Any(s =&gt; s.Role == "Employee" &amp;&amp; !s.IsDeleted)</c>.
	/// </summary>
	protected abstract Expression<Func<T, bool>> AwaitingEmployeeSignature { get; }

	public async Task<int> CountAsync(CancellationToken ct = default)
	{
		var me = await currentUser.GetEmployeeIdAsync(ct);
		if (me is not { } employeeId)
			return 0; // BR-ACC-007: a login with no employee id has nothing to sign.

		// BR-ACC-007: about me AND Pending with no Employee signature; no record scope (BR-ACC-002).
		var query = Query().Where(SubjectIs(employeeId)).Where(AwaitingEmployeeSignature);
		return await executor.CountAsync(query, ct);
	}

	/// <summary>
	/// <c>subject == employeeId</c> over the module's own column. The id is a captured variable, so
	/// EF sends it as a parameter, as <c>RecordScope</c> does for its id lists.
	/// </summary>
	private Expression<Func<T, bool>> SubjectIs(int employeeId)
	{
		var subject = SubjectEmployeeId;
		Expression<Func<int, bool>> test = id => id == employeeId;
		var body = new ReplaceParameter(test.Parameters[0], subject.Body).Visit(test.Body);
		return Expression.Lambda<Func<T, bool>>(body, subject.Parameters);
	}

	private sealed class ReplaceParameter(ParameterExpression from, Expression to) : ExpressionVisitor
	{
		protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
	}
}
