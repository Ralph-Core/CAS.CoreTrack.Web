using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Infrastructure.Identity;

/// <summary>Scoped: every successful answer is memoised per argument for the life of the request.</summary>
public sealed class EmployeeDirectory(IEmployeeDirectorySource source, ICurrentUser currentUser)
	: IEmployeeDirectory
{
	private readonly Dictionary<int, Task<EmployeeInfo?>> _employees = [];
	private readonly Dictionary<(int Lead, bool Sub), Task<IReadOnlySet<int>>> _teams = [];
	private readonly Dictionary<int, Task<IReadOnlySet<int>>> _departments = [];
	private Task<IReadOnlyList<RosterRow>>? _roster;
	private Task<int?>? _currentEmployee;
	private Task<IReadOnlyDictionary<int, IReadOnlyList<string>>>? _seniorCodes;

	public Task<EmployeeInfo?> GetAsync(int employeeId, CancellationToken ct = default) =>
		Memo(_employees, employeeId, () => LoadAsync(employeeId, ct));

	private async Task<EmployeeInfo?> LoadAsync(int id, CancellationToken ct)
	{
		var row = await source.GetEmployeeAsync(id, ct);
		if (row is null) return null;
		var codes = await source.AccessTypeCodesAsync(id, ct);
		return new EmployeeInfo(row.EmployeeId, row.FirstName, row.LastName, row.Position,
			row.DepartmentId, row.DepartmentName, row.TeamName, row.IsActive, codes);
	}

	public Task<int?> CurrentEmployeeIdAsync(CancellationToken ct = default) =>
		_currentEmployee = Usable(_currentEmployee) ?? (currentUser.UserId is { } userId
			? source.EmployeeIdForUserAsync(userId, ct)
			: Task.FromResult<int?>(null));

	public Task<IReadOnlySet<int>> TeamMemberIdsAsync(
		int leadEmployeeId, bool includeSubTeams, CancellationToken ct = default) =>
		Memo(_teams, (leadEmployeeId, includeSubTeams), () => LoadTeamAsync(leadEmployeeId, includeSubTeams, ct));

	private async Task<IReadOnlySet<int>> LoadTeamAsync(int lead, bool includeSubTeams, CancellationToken ct)
	{
		var roster = await (_roster = Usable(_roster) ?? source.ActiveRosterAsync(ct));

		// BR-ACC-001: effective lead = the employee's own TeamLeadId, else the team's default lead.
		var ledBy = roster
			.Select(r => (r.EmployeeId, Lead: r.TeamLeadId ?? r.DefaultTeamLeadId))
			.Where(r => r.Lead is not null)
			.ToLookup(r => r.Lead!.Value, r => r.EmployeeId);

		var own = ledBy[lead].Where(id => id != lead).ToHashSet();
		if (!includeSubTeams) return own;

		// One level down only; the lead never comes back in, so a cycle cannot loop.
		var all = new HashSet<int>(own);
		foreach (var member in own)
			foreach (var id in ledBy[member])
				if (id != lead) all.Add(id);
		return all;
	}

	public async Task<bool> IsRosteredAsync(int employeeId, CancellationToken ct = default)
	{
		// BR-ACC-010: the source returns active rows on active teams only.
		var roster = await (_roster = Usable(_roster) ?? source.ActiveRosterAsync(ct));
		return roster.Any(r => r.EmployeeId == employeeId);
	}

	public Task<IReadOnlySet<int>> DepartmentEmployeeIdsAsync(int departmentId, CancellationToken ct = default) =>
		Memo(_departments, departmentId, async () =>
			(IReadOnlySet<int>)(await source.DepartmentEmployeeIdsAsync(departmentId, ct)).ToHashSet());

	public Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> SeniorStaffCodesAsync(CancellationToken ct = default) =>
		_seniorCodes = Usable(_seniorCodes) ?? LoadSeniorCodesAsync(ct);

	private async Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> LoadSeniorCodesAsync(CancellationToken ct)
	{
		var rows = await source.SeniorStaffCodesAsync([.. AccessTypeCodes.SeniorStaff], ct);
		return rows.GroupBy(r => r.EmployeeId)
			.ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(r => r.AccessTypeCode).Distinct().ToList());
	}

	private static Task<T> Memo<TKey, T>(Dictionary<TKey, Task<T>> cache, TKey key, Func<Task<T>> load)
		where TKey : notnull
	{
		if (!cache.TryGetValue(key, out var task) || Usable(task) is null) cache[key] = task = load();
		return task;
	}

	/// <summary>
	/// A memoised lookup, or null when there is none or it failed or was cancelled. A failed lookup is
	/// never reused: inside <c>UnitOfWork.ExecuteInTransactionAsync</c> the retry strategy re-runs the
	/// whole block after a transient SQL error, and re-awaiting the same faulted task would fail every
	/// retry instead of recovering.
	/// </summary>
	private static Task<T>? Usable<T>(Task<T>? task) => task is { IsFaulted: false, IsCanceled: false } ? task : null;
}
