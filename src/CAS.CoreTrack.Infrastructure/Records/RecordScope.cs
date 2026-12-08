using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;

namespace CAS.CoreTrack.Infrastructure.Records;

/// <summary>
/// ADR 0006: the one place record-level access is decided. Scoped (per request); the caller is
/// resolved once and the directory memoises the team, department and senior-staff lookups.
/// </summary>
/// <remarks>
/// Every decision goes through <see cref="Context.Visible"/> and <see cref="Context.TypeCovers"/>,
/// so the list filter (<see cref="ApplyAsync{T}(IQueryable{T}, ScopePolicy, Expression{Func{T, int}}, Expression{Func{T, int?}}, CancellationToken)"/>)
/// and the single-record checks cannot disagree.
/// </remarks>
public sealed class RecordScope(ICurrentUser currentUser, IEmployeeDirectory directory, IRecordDepartmentSets departmentSets)
	: IRecordScope
{
	private const string ViewOnly = "Your access is view-only.";

	private Task<Caller>? _caller;
	private readonly Dictionary<RecordDepartmentSet, Task<IReadOnlySet<int>>> _departmentSets = [];

	public Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, ScopePolicy policy,
		Expression<Func<T, int>> subjectEmployeeId, CancellationToken ct = default)
	{
		// Without the department column a narrowed type could only be dropped (silently hiding rows)
		// or widened (leaking them); neither is acceptable, so the module must name the column.
		if (policy.DepartmentLimits.Count > 0)
			throw new InvalidOperationException(
				"This scope policy narrows access types by the record's department: use the ApplyAsync overload that takes the department column.");
		return ApplyCoreAsync(query, policy, subjectEmployeeId, recordDepartmentId: null, ct);
	}

	public Task<IQueryable<T>> ApplyAsync<T>(IQueryable<T> query, ScopePolicy policy,
		Expression<Func<T, int>> subjectEmployeeId, Expression<Func<T, int?>> recordDepartmentId,
		CancellationToken ct = default) =>
		ApplyCoreAsync(query, policy, subjectEmployeeId, recordDepartmentId, ct);

	/// <summary>
	/// The list filter as one OR of per-type terms (BR-ACC-001: a row is listed when any type reaches
	/// it): the caller's un-narrowed types and self-reach give a subject-only term, exactly as for a
	/// policy without department limits; each narrowed type adds "its subjects AND the stored
	/// department is in its set". With no narrowed type held, the result is the subject-only filter.
	/// </summary>
	private async Task<IQueryable<T>> ApplyCoreAsync<T>(IQueryable<T> query, ScopePolicy policy,
		Expression<Func<T, int>> subjectEmployeeId, Expression<Func<T, int?>>? recordDepartmentId, CancellationToken ct)
	{
		var ctx = await ContextAsync(policy, ct);
		var subject = subjectEmployeeId.Body;

		var unlimited = ctx.Codes.Where(code => !ctx.IsNarrowed(code)).ToList();
		var body = SubjectTerm(ctx, unlimited, includeSelf: true, subject);
		// An un-narrowed All-reach type with nobody to exclude: every row, whatever the narrowed types add.
		if (body is null) return query;

		if (recordDepartmentId is not null)
		{
			var department = new ReplaceParameter(recordDepartmentId.Parameters[0], subjectEmployeeId.Parameters[0])
				.Visit(recordDepartmentId.Body);
			foreach (var code in ctx.Codes.Where(ctx.IsNarrowed))
			{
				var inSet = InDepartments(department, ctx.DepartmentsOf(code));
				var term = SubjectTerm(ctx, [code], includeSelf: false, subject) is { } subjects
					? Expression.AndAlso(subjects, inSet)
					: inSet;
				body = Expression.OrElse(body, term);
			}
		}

		return query.Where(Expression.Lambda<Func<T, bool>>(body, subjectEmployeeId.Parameters));
	}

	/// <summary>
	/// Which subjects <paramref name="codes"/> (and self, when <paramref name="includeSelf"/>) reach,
	/// ignoring department limits, as <c>subject IN (ids)</c> / <c>subject NOT IN (ids)</c>; null = every subject.
	/// </summary>
	private static Expression? SubjectTerm(Context ctx, IReadOnlyList<string> codes, bool includeSelf, Expression subject)
	{
		bool Covers(int id) => (includeSelf && ctx.IsSelf(id)) || codes.Any(code => ctx.TypeReaches(code, id));

		if (codes.Any(code => ctx.ReachOf(code) == RecordReach.All))
		{
			// An All-reach type covers every subject except overlay subjects its rank may not see,
			// so only those (minus anyone another type or self-reach still shows) are excluded.
			var excluded = ctx.OverlayCandidates.Where(id => !Covers(id)).ToList();
			return excluded.Count == 0 ? null : InSubjects(subject, excluded, include: false);
		}

		return InSubjects(subject, ctx.StructuralCandidates.Where(Covers).ToList(), include: true);
	}

	public async Task EnsureCanViewAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		CancellationToken ct = default)
	{
		if (record is null) throw reference.NotFound();
		var ctx = await ContextAsync(policy, ct);
		// BR-ACC-005: hidden answers exactly as missing.
		if (!ctx.Visible(record.SubjectEmployeeId, record.DepartmentId)) throw reference.NotFound();
	}

	public async Task EnsureCanCreateAboutAsync(ScopePolicy policy, int employeeId, CancellationToken ct = default)
	{
		var ctx = await ContextAsync(policy, ct);

		// BR-ACC-004: nobody creates a record about themselves (Admin included).
		if (policy.NoSelfRecords && ctx.IsSelf(employeeId))
			throw new ConflictException("You cannot create a record about yourself.");

		// BR-ACC-005: an unknown employee and an out-of-scope one answer the same 404.
		// BR-ACC-006: the overlay never hides anyone from Admin, so Admin creates about OMs and BPMs.
		// A department-narrowed type (BR-PEV-011) is judged on the employee's current department: the
		// one a new record stores.
		var reference = RecordRef.Employee(employeeId);
		var employee = await directory.GetAsync(employeeId, ct);
		var department = employee?.DepartmentId;
		if (employee is null || !ctx.Visible(employeeId, department))
			throw reference.NotFound();

		// BR-ACC-001: create needs a create type that itself reaches the subject.
		if (!ctx.Writers(employeeId, department).Any(policy.CreateTypes.Contains))
			throw new ConflictException(ctx.ReadOnlyFor(employeeId, department) ? ViewOnly
				: "Your access does not allow creating a record about this employee.");

		// BR-ACC-010 (ADR 0011): last gate, so a 404 or an access 409 never reveals roster membership.
		if (policy.RequiresRosteredSubject && !await directory.IsRosteredAsync(employeeId, ct))
			throw new ConflictException("This employee is not on the Team Roster. Add them to a team before creating a record about them.");
	}

	public async Task EnsureCanEditAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		CancellationToken ct = default)
	{
		if (record is null) throw reference.NotFound();
		var ctx = await ContextAsync(policy, ct);
		var subject = record.SubjectEmployeeId;
		var department = record.DepartmentId;
		if (!ctx.Visible(subject, department)) throw reference.NotFound();

		// BR-ACC-004: the subject never edits a record about themselves.
		if (policy.NoSelfRecords && ctx.IsSelf(subject))
			throw new ConflictException("You cannot edit a record about yourself.");

		var writers = ctx.Writers(subject, department);
		var own = ctx.IsOwn(record);

		// BR-SIG-002: Admin/OM/BPM any record, DL/STL/TL their own; ExtraEditors may add editors.
		var mayEdit = writers.Any(type => policy.EditUntilSignedTypes.Contains(type)
				|| (own && policy.EditOwnUntilSignedTypes.Contains(type)))
			|| (!ctx.AllReadOnly && policy.ExtraEditors?.Invoke(record, ctx.RecordCaller) == true);

		if (mayEdit)
		{
			// BR-SIG-002: only until the employee signs, for everyone.
			if (record.IsSignedByEmployee)
				throw new ConflictException("The employee has signed this record, so it can no longer be edited.");
			return;
		}

		throw new ConflictException(
			ctx.ReadOnlyFor(subject, department) ? ViewOnly
			: writers.Any(policy.EditOwnUntilSignedTypes.Contains) ? "You can only edit records you created."
			: "Your access does not allow editing this record.");
	}

	public async Task EnsureCanDeleteAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		CancellationToken ct = default)
	{
		if (record is null) throw reference.NotFound();
		var ctx = await ContextAsync(policy, ct);
		var subject = record.SubjectEmployeeId;
		var department = record.DepartmentId;
		if (!ctx.Visible(subject, department)) throw reference.NotFound();

		// BR-ACC-004: the subject never deletes a record about themselves.
		if (policy.NoSelfRecords && ctx.IsSelf(subject))
			throw new ConflictException("You cannot delete a record about yourself.");

		var writers = ctx.Writers(subject, department);

		// BR-SIG-002: Admin/OM/BPM delete any record, even signed.
		if (writers.Any(policy.DeleteSignedTypes.Contains)) return;

		// BR-SIG-002: DL/STL/TL delete their own records, unsigned only.
		var ownTypes = writers.Where(policy.DeleteOwnUnsignedTypes.Contains).ToList();
		if (ownTypes.Count > 0 && ctx.IsOwn(record))
		{
			if (record.IsSignedByEmployee)
				throw new ConflictException("The employee has signed this record, so your access can no longer delete it.");
			return;
		}

		throw new ConflictException(
			ctx.ReadOnlyFor(subject, department) ? ViewOnly
			: ownTypes.Count > 0 ? "You can only delete records you created."
			: "Your access does not allow deleting this record.");
	}

	public async Task EnsureCanSignAsync(ScopePolicy policy, RecordRef reference, [NotNull] IScopedRecord? record,
		SignerRole role, CancellationToken ct = default)
	{
		if (record is null) throw reference.NotFound();
		var ctx = await ContextAsync(policy, ct);
		var subject = record.SubjectEmployeeId;
		var department = record.DepartmentId;
		if (!ctx.Visible(subject, department)) throw reference.NotFound();

		if (role == SignerRole.Employee)
		{
			// BR-ACC-002: the employee signs records about themselves, whatever their types.
			if (!ctx.IsSelf(subject))
				throw new ConflictException("Only the employee this record is about can sign as the employee.");
			return;
		}

		if (ctx.IsSelf(subject))
			throw new ConflictException("You cannot sign as the supervisor on a record about yourself.");
		if (ctx.Writers(subject, department).Count == 0)
			throw new ConflictException(ctx.ReadOnlyFor(subject, department) ? ViewOnly
				: "Your access does not allow signing this record as the supervisor.");
	}

	// ---- Caller and per-policy context -----------------------------------------------------

	// No login id: scope and "own" work only with the HRIS EmployeeId (ADR 0010).
	private sealed record Caller(int? EmployeeId, IReadOnlyList<string> Codes);

	private Task<Caller> CallerAsync(CancellationToken ct) => _caller ??= LoadCallerAsync(ct);

	private async Task<Caller> LoadCallerAsync(CancellationToken ct)
	{
		// The caller's types come ONLY from ICurrentUser (it narrows them for Admin previews).
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);
		var employeeId = await directory.CurrentEmployeeIdAsync(ct);
		return new Caller(employeeId, codes.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
	}

	/// <summary>One department set, read at most once per request, and only when a held type is narrowed by it.</summary>
	private Task<IReadOnlySet<int>> DepartmentSetAsync(RecordDepartmentSet set, CancellationToken ct)
	{
		if (!_departmentSets.TryGetValue(set, out var task))
			_departmentSets[set] = task = departmentSets.GetAsync(set, ct);
		return task;
	}

	private async Task<Context> ContextAsync(ScopePolicy policy, CancellationToken ct)
	{
		var caller = await CallerAsync(ct);
		var reaches = caller.Codes.Select(policy.ReachOf).ToHashSet();
		var employeeId = caller.EmployeeId;

		// BR-ACC-001: team and department reach need the caller's employee id; a non-employee login
		// reaches nobody through them.
		IReadOnlySet<int> team = new HashSet<int>(), teamAndSub = new HashSet<int>(), department = new HashSet<int>();
		if (employeeId is { } me)
		{
			if (reaches.Contains(RecordReach.Team))
				team = await directory.TeamMemberIdsAsync(me, includeSubTeams: false, ct);
			// BR-ACC-001: STL = own team + sub-team, one level down (Ralph, 2026-11-20).
			if (reaches.Contains(RecordReach.TeamAndSubTeam))
				teamAndSub = await directory.TeamMemberIdsAsync(me, includeSubTeams: true, ct);
			// BR-ACC-001: the subject's CURRENT department equals the caller's, never the record's
			// snapshot (as the Ops Portal's PipVisibility did). A caller with no department (C1) reaches nobody by it.
			if (reaches.Contains(RecordReach.Department) && await directory.GetAsync(me, ct) is { DepartmentId: { } myDepartment })
				department = await directory.DepartmentEmployeeIdsAsync(myDepartment, ct);
		}

		var senior = policy.SeniorStaffOverlay
			? await directory.SeniorStaffCodesAsync(ct)
			: new Dictionary<int, IReadOnlyList<string>>();

		// BR-PEV-011 (ScopePolicy.DepartmentLimits): the department set of each narrowed type the caller holds.
		var limits = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase);
		foreach (var code in caller.Codes)
			if (policy.DepartmentLimitOf(code) is { } set)
				limits[code] = await DepartmentSetAsync(set, ct);

		return new Context(policy, caller, team, teamAndSub, department, senior, limits);
	}

	private sealed class Context(
		ScopePolicy policy,
		Caller caller,
		IReadOnlySet<int> team,
		IReadOnlySet<int> teamAndSub,
		IReadOnlySet<int> department,
		IReadOnlyDictionary<int, IReadOnlyList<string>> seniorCodes,
		IReadOnlyDictionary<string, IReadOnlySet<int>> departmentLimits)
	{
		public RecordCaller RecordCaller { get; } = new(caller.EmployeeId, caller.Codes);

		public IReadOnlyList<string> Codes => caller.Codes;

		public RecordReach ReachOf(string code) => policy.ReachOf(code);

		/// <summary>BR-ACC-001: a caller is read-only only when every type they hold is read-only.</summary>
		public bool AllReadOnly => caller.Codes.Count > 0 && caller.Codes.All(policy.ReadOnlyTypes.Contains);

		/// <summary>The only subjects an All-reach type can fail to see.</summary>
		public IEnumerable<int> OverlayCandidates => seniorCodes.Keys;

		/// <summary>Every subject a non-All caller could see: the reach sets plus self.</summary>
		public IEnumerable<int> StructuralCandidates
		{
			get
			{
				var ids = new HashSet<int>(team);
				ids.UnionWith(teamAndSub);
				ids.UnionWith(department);
				if (caller.EmployeeId is { } me) ids.Add(me);
				return ids;
			}
		}

		public bool IsSelf(int subject) => caller.EmployeeId == subject;

		/// <summary>The type's reach is narrowed to a department set (<see cref="ScopePolicy.DepartmentLimits"/>).</summary>
		public bool IsNarrowed(string code) => departmentLimits.ContainsKey(code);

		/// <summary>The department set of a narrowed type.</summary>
		public IReadOnlySet<int> DepartmentsOf(string code) => departmentLimits[code];

		/// <summary>BR-SIG-002: "own" = created by this employee. CreatedBy holds the creator's HRIS
		/// EmployeeId (ADR 0010), so it is compared with the caller's EmployeeId, never the login id.
		/// A caller with no EmployeeId owns nothing.</summary>
		public bool IsOwn(IScopedRecord record) =>
			record.CreatedBy is { } by && caller.EmployeeId is { } me && by == me;

		/// <summary>BR-ACC-002 self-reach, or any of the caller's types covering the record.</summary>
		public bool Visible(int subject, int? recordDepartment) =>
			IsSelf(subject) || caller.Codes.Any(code => TypeCovers(code, subject, recordDepartment));

		/// <summary>The caller's non-read-only types that themselves cover the record.</summary>
		public IReadOnlyList<string> Writers(int subject, int? recordDepartment) =>
			caller.Codes.Where(code => !policy.ReadOnlyTypes.Contains(code) && TypeCovers(code, subject, recordDepartment)).ToList();

		/// <summary>
		/// BR-ACC-001 / BR-PEV-011: the record is visible to the caller only through read-only types (every
		/// type read-only, or no writing type covers this record while a read-only one does). Refusals of a
		/// write on such a record say "view-only".
		/// </summary>
		public bool ReadOnlyFor(int subject, int? recordDepartment) =>
			AllReadOnly
			|| (Writers(subject, recordDepartment).Count == 0
				&& caller.Codes.Any(code => policy.ReadOnlyTypes.Contains(code) && TypeCovers(code, subject, recordDepartment)));

		/// <summary>
		/// One access type covers the record: it reaches the subject (<see cref="TypeReaches"/>) and, when
		/// the policy narrows it, the record's stored department is in its set (BR-PEV-011). A record with
		/// no department is in no set.
		/// </summary>
		public bool TypeCovers(string code, int subject, int? recordDepartment) =>
			TypeReaches(code, subject)
			&& (!departmentLimits.TryGetValue(code, out var set) || (recordDepartment is { } d && set.Contains(d)));

		/// <summary>
		/// One access type reaches the subject (BR-ACC-001) and, for an overlay subject, outranks
		/// them (BR-ACC-003). Each type is judged on its own rank, so a second type never lends its
		/// reach or rank to another; a multi-type caller gets the union of the per-type answers.
		/// </summary>
		public bool TypeReaches(string code, int subject)
		{
			var reaches = policy.ReachOf(code) switch
			{
				RecordReach.All => true,
				RecordReach.Department => department.Contains(subject),
				RecordReach.TeamAndSubTeam => teamAndSub.Contains(subject),
				RecordReach.Team => team.Contains(subject),
				RecordReach.Own => IsSelf(subject),
				_ => false
			};
			return reaches && PassesOverlay(code, subject);
		}

		private bool PassesOverlay(string code, int subject)
		{
			// BR-ACC-003 (amended 2026-11-21): anyone holding OM, BPM or STL is an overlay subject,
			// whatever else they hold (an Admin who is also an OM included).
			if (!policy.SeniorStaffOverlay || !seniorCodes.TryGetValue(subject, out var subjectCodes)) return true;
			if (AccessTypeCodes.BestSeniorRank(subjectCodes) is not { } subjectRank) return true;

			// BR-ACC-003: Admin and HR see senior staff; any other type must rank strictly better than
			// the subject's best SENIOR code. Self-reach (BR-ACC-002) is handled by Visible.
			if (string.Equals(code, AccessTypeCodes.Admin, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(code, AccessTypeCodes.HrPersonnel, StringComparison.OrdinalIgnoreCase))
				return true;
			return AccessTypeCodes.RankOf(code) is { } rank && rank < subjectRank;
		}
	}

	// ---- Translatable filter (ADR 0006: lists filter in SQL, before paging) ----------------------

	/// <summary>
	/// <c>subject IN (ids)</c> / <c>subject NOT IN (ids)</c>: the ids are an in-memory list captured
	/// as a query parameter, the subject is the module's own column, and nothing else is called.
	/// </summary>
	private static Expression InSubjects(Expression subject, List<int> ids, bool include)
	{
		Expression<Func<int, bool>> test = include ? id => ids.Contains(id) : id => !ids.Contains(id);
		return new ReplaceParameter(test.Parameters[0], subject).Visit(test.Body);
	}

	/// <summary><c>department IN (ids)</c> over the record's stored department; NULL is in no set.</summary>
	private static Expression InDepartments(Expression department, IReadOnlySet<int> set)
	{
		var ids = set.Select(id => (int?)id).ToList();
		Expression<Func<int?, bool>> test = d => ids.Contains(d);
		return new ReplaceParameter(test.Parameters[0], department).Visit(test.Body);
	}

	private sealed class ReplaceParameter(ParameterExpression from, Expression to) : ExpressionVisitor
	{
		protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : node;
	}
}
