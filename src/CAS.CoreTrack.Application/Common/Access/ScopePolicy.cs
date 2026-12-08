using System.Collections.Frozen;
using CAS.CoreTrack.Application.Common.Records;

namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>Which subjects one access type reaches (BR-ACC-001).</summary>
public enum RecordReach
{
	/// <summary>Nothing (also the answer for a code the policy does not list).</summary>
	None,

	/// <summary>Records about the caller only.</summary>
	Own,

	/// <summary>The caller's own team (Team Roster, effective lead).</summary>
	Team,

	/// <summary>The caller's own team and, one level down, each member's team.</summary>
	TeamAndSubTeam,

	/// <summary>Everyone whose CURRENT department (employee directory) is the caller's department.</summary>
	Department,

	/// <summary>Every subject.</summary>
	All
}

/// <summary>
/// The caller as a policy's <see cref="ScopePolicy.ExtraEditors"/> sees them. Deliberately no login
/// id: every record column that names a person (<see cref="IScopedRecord.CreatedBy"/>, a PIP's
/// creator, a signer) holds an HRIS EmployeeId (ADR 0010), so the EmployeeId is the only id a
/// policy can compare.
/// </summary>
/// <param name="EmployeeId">HRIS employee id, or null for a non-employee login.</param>
/// <param name="AccessTypeCodes">The caller's effective codes (<c>ICurrentUser.GetAccessTypeCodesAsync</c>).</param>
public sealed record RecordCaller(int? EmployeeId, IReadOnlyCollection<string> AccessTypeCodes);

/// <summary>
/// One module's record-level rules (ADR 0006), as data: access type codes, never names.
/// <see cref="IRecordScope"/> applies it; adding a module means adding a policy to
/// <see cref="ScopePolicies"/>, never changing the scope.
/// </summary>
/// <remarks>
/// Every action is decided per access type and the answers are unioned (BR-ACC-001): an action is
/// allowed when ANY of the caller's types allows it. A type allows an action only when it reaches
/// the subject itself (its <see cref="Reach"/> plus the overlay for its own rank) and is not in
/// <see cref="ReadOnlyTypes"/>; so a caller is read-only only when every type they hold is.
/// </remarks>
public sealed record ScopePolicy
{
	private static readonly FrozenSet<string> NoTypes = FrozenSet<string>.Empty;

	private readonly FrozenDictionary<string, RecordReach> _reach =
		FrozenDictionary<string, RecordReach>.Empty;
	private readonly FrozenSet<string> _readOnly = NoTypes;
	private readonly FrozenSet<string> _create = NoTypes;
	private readonly FrozenSet<string> _editAny = NoTypes;
	private readonly FrozenSet<string> _editOwn = NoTypes;
	private readonly FrozenSet<string> _deleteSigned = NoTypes;
	private readonly FrozenSet<string> _deleteOwn = NoTypes;
	private readonly FrozenDictionary<string, RecordDepartmentSet> _departmentLimits =
		FrozenDictionary<string, RecordDepartmentSet>.Empty;

	/// <summary>Reach per access type code. A code not listed reaches nothing.</summary>
	public required IReadOnlyDictionary<string, RecordReach> Reach
	{
		get => _reach;
		init => _reach = value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
	}

	/// <summary>Types that may view what they reach but never create, edit, delete or sign as supervisor.</summary>
	public IReadOnlySet<string> ReadOnlyTypes { get => _readOnly; init => _readOnly = Freeze(value); }

	/// <summary>BR-ACC-003: records about OM, BPM and STL are visible only to a strictly better rank, Admin and HR.</summary>
	public bool SeniorStaffOverlay { get; init; }

	/// <summary>BR-ACC-004: nobody creates, edits or deletes a record about themselves.</summary>
	public bool NoSelfRecords { get; init; }

	/// <summary>
	/// BR-ACC-010 (ADR 0011): a record may only be created about an employee with an active Team Roster
	/// row on an active team, so a direct API call cannot bypass the roster pickers. Checked last in
	/// <c>EnsureCanCreateAboutAsync</c>, after the 404 visibility and create-type checks.
	/// </summary>
	public bool RequiresRosteredSubject { get; init; }

	/// <summary>Types that may create a record about a subject they reach.</summary>
	public IReadOnlySet<string> CreateTypes { get => _create; init => _create = Freeze(value); }

	/// <summary>BR-SIG-002: types that may edit ANY record they reach, until the employee signs.</summary>
	public IReadOnlySet<string> EditUntilSignedTypes { get => _editAny; init => _editAny = Freeze(value); }

	/// <summary>BR-SIG-002: types that may edit records THEY CREATED and still reach, until the employee signs.</summary>
	public IReadOnlySet<string> EditOwnUntilSignedTypes { get => _editOwn; init => _editOwn = Freeze(value); }

	/// <summary>BR-SIG-002: types that may delete ANY record they reach, signed or not.</summary>
	public IReadOnlySet<string> DeleteSignedTypes { get => _deleteSigned; init => _deleteSigned = Freeze(value); }

	/// <summary>BR-SIG-002: types that may delete records THEY CREATED and still reach, unsigned only.</summary>
	public IReadOnlySet<string> DeleteOwnUnsignedTypes { get => _deleteOwn; init => _deleteOwn = Freeze(value); }

	/// <summary>
	/// Extra editors beyond the type rules (e.g. a PIP's creator for its check-ins). It only adds
	/// editors: the record must still be visible (else 404), the caller must not be the subject
	/// when <see cref="NoSelfRecords"/> is set, and the until-signed lock still applies (the lock is
	/// on the record passed in, so a check-in policy locks on the check-in's own signature).
	/// </summary>
	public Func<IScopedRecord, RecordCaller, bool>? ExtraEditors { get; init; }

	/// <summary>
	/// Types whose reach is further narrowed to records whose STORED department
	/// (<see cref="IScopedRecord.DepartmentId"/>; for lists, the department column passed to the
	/// <c>IRecordScope.ApplyAsync</c> overload that takes one) is in the named set, e.g. HR in Performance Evaluation (BR-PEV-011). The narrowing applies to
	/// that type only (BR-ACC-001: each type judged on its own); a record with no department is outside
	/// every set; self-reach (BR-ACC-002) is never narrowed. A policy with any entry must be applied to
	/// lists through the overload that names the department column.
	/// </summary>
	public IReadOnlyDictionary<string, RecordDepartmentSet> DepartmentLimits
	{
		get => _departmentLimits;
		init => _departmentLimits = value.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
	}

	public RecordReach ReachOf(string code) => _reach.TryGetValue(code, out var reach) ? reach : RecordReach.None;

	/// <summary>The department set narrowing <paramref name="code"/>'s reach, or null when it is not narrowed.</summary>
	public RecordDepartmentSet? DepartmentLimitOf(string code) =>
		_departmentLimits.TryGetValue(code, out var set) ? set : null;

	public static IReadOnlySet<string> Types(params string[] codes) => Freeze(codes);

	private static FrozenSet<string> Freeze(IEnumerable<string> codes) =>
		codes.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
}
