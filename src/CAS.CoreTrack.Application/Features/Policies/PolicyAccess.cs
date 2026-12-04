using System.Linq.Expressions;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using static CAS.CoreTrack.Application.Common.Access.AccessTypeCodes;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>Which documents one access type MANAGES (ruling R1, BR-POL-001). A code not listed manages none.</summary>
public enum PolicyManageReach
{
	None,

	/// <summary>Documents with at least one assignment row for the caller's CURRENT department.</summary>
	Department,

	/// <summary>Every live document.</summary>
	All
}

/// <summary>The caller as Policies sees them: HRIS id (null for a non-employee login) and manage reach.</summary>
/// <param name="ManagesAll">Admin, OM or BPM (ruling R1).</param>
/// <param name="ManagedDepartmentId">A Department Lead's CURRENT department; null when the caller holds no DL type or
/// has no department (then the DL type manages nothing).</param>
internal sealed record PolicyCaller(int? EmployeeId, bool ManagesAll, int? ManagedDepartmentId)
{
	public bool ManagesAny => ManagesAll || ManagedDepartmentId is not null;
}

/// <summary>A live document with the caller's answers about it (ruling R1; R10 as changed in fix round 1).</summary>
/// <param name="Managed">In the caller's manage reach.</param>
/// <param name="Assigned">The caller is in the document's required set NOW (BR-POL-004): may acknowledge it.</param>
/// <param name="AcknowledgedByMe">The caller has an acknowledgement of it, required now or not.</param>
internal sealed record PolicyDocumentAccess(int DocumentId, string DocumentName, string? StoredFileName, DateTime CreatedAt,
	bool Managed, bool Assigned, bool AcknowledgedByMe)
{
	/// <summary>
	/// BR-ACC-002 (R10, fix round 1): the document is the caller's own record: assigned, or acknowledged by them even
	/// after leaving the audience (their signed copy is a record about them). It decides /mine, GET /{id} and the
	/// caller's own copy; acknowledging still needs <see cref="Assigned"/>.
	/// </summary>
	public bool IsMine => Assigned || AcknowledgedByMe;
}

/// <summary>
/// BR-POL-001 / ruling R1, the Policies feature's access questions, decided from the caller's EFFECTIVE access-type
/// codes (<see cref="ICurrentUser.GetAccessTypeCodesAsync"/>, Admin previews included), never names:
/// <list type="bullet">
/// <item><b>Manage reach</b> (table, summary, publish, add employees, management and copy signatures, delete):
/// <see cref="ManageReach"/>.</item>
/// <item><b>Assigned</b> (acknowledge): the caller is in the document's required set
/// (<see cref="PolicyReader.RequiredPairs"/>, BR-POL-004).</item>
/// <item><b>Mine</b> (My Records, the employee page, own copy): assigned, or acknowledged by the caller (R10 as changed
/// in fix round 1, BR-ACC-002).</item>
/// </list>
/// A document the caller neither manages nor is assigned to nor has acknowledged answers 404 on every route (ADR 0006,
/// BR-ACC-005), and a manage action on a document that is only the caller's own is 404 too. Permissions gate first (403)
/// in the controller. Per-EMPLOYEE figures (tile, recent activity) use <see cref="ScopePolicies.Policy"/> instead.
/// </summary>
internal sealed class PolicyAccess(ICurrentUser currentUser, IEmployeeDirectory directory, PolicyReader reader,
	IQueryExecutor executor, IRecordScope scope)
{
	/// <summary>Ruling R1. HR_PERSONNEL manages nothing under D2 (set All here if decision #2 widens HR, open question (am)).</summary>
	public static readonly IReadOnlyDictionary<string, PolicyManageReach> ManageReach =
		new Dictionary<string, PolicyManageReach>(StringComparer.OrdinalIgnoreCase)
		{
			[Admin] = PolicyManageReach.All,
			[OperationsManager] = PolicyManageReach.All,
			[BusinessProcessManager] = PolicyManageReach.All,
			[DepartmentLead] = PolicyManageReach.Department
		};

	public static RecordRef Ref(int id) => new(nameof(PolicyDocument), id);

	private Task<PolicyCaller>? _caller;

	public Task<PolicyCaller> CallerAsync(CancellationToken ct) => _caller ??= LoadCallerAsync(ct);

	private async Task<PolicyCaller> LoadCallerAsync(CancellationToken ct)
	{
		var codes = await currentUser.GetAccessTypeCodesAsync(ct);
		var employeeId = await currentUser.GetEmployeeIdAsync(ct);
		var reaches = codes.Select(c => ManageReach.GetValueOrDefault(c, PolicyManageReach.None)).ToHashSet();

		// Ruling R1: the DL's CURRENT department (the directory), never a value from the request.
		int? department = null;
		if (reaches.Contains(PolicyManageReach.Department) && employeeId is { } me
			&& await directory.GetAsync(me, ct) is { DepartmentId: { } current })
			department = current;

		return new PolicyCaller(employeeId, reaches.Contains(PolicyManageReach.All), department);
	}

	/// <summary>The documents the caller manages, translatable (ruling R1).</summary>
	public static IQueryable<PolicyDocument> Managed(IQueryable<PolicyDocument> documents, PolicyCaller caller)
	{
		if (caller.ManagesAll) return documents;
		if (caller.ManagedDepartmentId is { } department)
			return documents.Where(d => d.Permissions.Any(p => p.DepartmentId == department));
		return documents.Where(d => false);
	}

	/// <summary>The documents assigned to the caller: they are in the required set (BR-POL-004).</summary>
	public IQueryable<PolicyDocument> Assigned(IQueryable<PolicyDocument> documents, PolicyCaller caller)
	{
		if (caller.EmployeeId is not { } me) return documents.Where(d => false);
		var pairs = reader.RequiredPairs();
		return documents.Where(d => pairs.Any(p => p.DocumentId == d.DocumentId && p.EmployeeId == me));
	}

	/// <summary>The documents the caller acknowledged, whether or not they are still required (BR-ACC-002).</summary>
	public IQueryable<PolicyDocument> AcknowledgedByMe(IQueryable<PolicyDocument> documents, PolicyCaller caller)
	{
		if (caller.EmployeeId is not { } me) return documents.Where(d => false);
		var acknowledgements = reader.Acknowledgments();
		return documents.Where(d => acknowledgements.Any(a => a.DocumentId == d.DocumentId && a.EmployeeId == me));
	}

	/// <summary>
	/// My Records (R10, fix round 1): assigned to the caller OR acknowledged by them, translatable. An acknowledged
	/// document the caller has left stays theirs; it never counts toward progress or the tile (those read the required
	/// set only, R4).
	/// </summary>
	public IQueryable<PolicyDocument> Mine(IQueryable<PolicyDocument> documents, PolicyCaller caller)
	{
		if (caller.EmployeeId is not { } me) return documents.Where(d => false);
		var pairs = reader.RequiredPairs();
		var acknowledgements = reader.Acknowledgments();
		return documents.Where(d => pairs.Any(p => p.DocumentId == d.DocumentId && p.EmployeeId == me)
			|| acknowledgements.Any(a => a.DocumentId == d.DocumentId && a.EmployeeId == me));
	}

	/// <summary>
	/// The live document with the caller's answers, or 404 when it is missing, deleted, or neither managed nor the
	/// caller's own (BR-POL-001: the same 404 as a missing id).
	/// </summary>
	public async Task<PolicyDocumentAccess> VisibleAsync(int id, CancellationToken ct)
	{
		var caller = await CallerAsync(ct);
		var live = reader.LiveDocuments().Where(d => d.DocumentId == id);
		var row = await executor.FirstOrDefaultAsync(live.Select(d => new { d.DocumentId, d.DocumentName, d.StoredFileName, d.CreatedAt }), ct);
		if (row is null) throw Ref(id).NotFound();

		var managed = await executor.CountAsync(Managed(live, caller), ct) > 0;
		var assigned = await executor.CountAsync(Assigned(live, caller), ct) > 0;
		var acknowledged = await executor.CountAsync(AcknowledgedByMe(live, caller), ct) > 0;
		var document = new PolicyDocumentAccess(row.DocumentId, row.DocumentName, row.StoredFileName, row.CreatedAt,
			managed, assigned, acknowledged);
		if (!managed && !document.IsMine) throw Ref(id).NotFound();

		return document;
	}

	/// <summary>A manage action: 404 unless the caller manages the live document (also when it is only their own).</summary>
	public async Task<PolicyDocumentAccess> ManagedAsync(int id, CancellationToken ct)
	{
		var document = await VisibleAsync(id, ct);
		return document.Managed ? document : throw Ref(id).NotFound();
	}

	// ---- Department Lead narrowing (final fix wave, security audit M2) ----------------------------
	// A caller WITHOUT All manage reach (a Department Lead) manages a document through its own department's rows only:
	// per-employee figures, rows, copies and copy signatures reach only the employees in the caller's
	// ScopePolicies.Policy reach (IRecordScope, as the tile and recent activity), and the document-level actions (delete,
	// management signature) need EVERY assignment row in the caller's department.

	/// <summary>
	/// <paramref name="query"/> narrowed to rows whose employee is in the caller's <see cref="ScopePolicies.Policy"/>
	/// reach; unchanged for a caller who manages all documents. Translatable (IRecordScope's id filter).
	/// </summary>
	public async Task<IQueryable<T>> InReachAsync<T>(IQueryable<T> query, Expression<Func<T, int>> employeeId, CancellationToken ct) =>
		(await CallerAsync(ct)).ManagesAll ? query : await scope.ApplyAsync(query, ScopePolicies.Policy, employeeId, ct);

	/// <summary>The employee is in the caller's reach (always, for a caller who manages all documents).</summary>
	public async Task<bool> EmployeeInReachAsync(int employeeId, CancellationToken ct) =>
		(await EmployeesInReachAsync([employeeId], ct)).Contains(employeeId);

	/// <summary>Those of <paramref name="employeeIds"/> in the caller's reach (all of them for a caller who manages all).</summary>
	public async Task<IReadOnlySet<int>> EmployeesInReachAsync(IReadOnlyCollection<int> employeeIds, CancellationToken ct)
	{
		var ids = employeeIds.Distinct().ToList();
		if ((await CallerAsync(ct)).ManagesAll) return ids.ToHashSet();
		if (ids.Count == 0) return new HashSet<int>();
		var employees = await InReachAsync(reader.Employees().Where(e => ids.Contains(e.EmployeeId)), e => e.EmployeeId, ct);
		return (await executor.ToListAsync(employees.Select(e => e.EmployeeId).Distinct(), ct)).ToHashSet();
	}

	/// <summary>
	/// The documents among <paramref name="documentIds"/> with an assignment row outside the caller's department
	/// (stored DepartmentId); always empty for a caller who manages all documents.
	/// </summary>
	public async Task<IReadOnlySet<int>> BeyondMyDepartmentAsync(IReadOnlyCollection<int> documentIds, CancellationToken ct)
	{
		var caller = await CallerAsync(ct);
		if (caller.ManagesAll || documentIds.Count == 0) return new HashSet<int>();
		var ids = documentIds.Distinct().ToList();
		var own = caller.ManagedDepartmentId;
		return (await executor.ToListAsync(reader.Permissions()
			.Where(p => ids.Contains(p.DocumentId) && (own == null || p.DepartmentId != own))
			.Select(p => p.DocumentId).Distinct(), ct)).ToHashSet();
	}

	/// <summary>Delete and management signatures: 409 <see cref="PolicyMessages.CoversOtherDepartments"/> unless every row is the caller's department.</summary>
	public async Task EnsureWholeDocumentInMyDepartmentAsync(int documentId, CancellationToken ct)
	{
		if ((await BeyondMyDepartmentAsync([documentId], ct)).Count > 0)
			throw new ConflictException(PolicyMessages.CoversOtherDepartments);
	}
}
