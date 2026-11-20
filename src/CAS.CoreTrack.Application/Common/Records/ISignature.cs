namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// One row of a module's signatures table. Roles are module-defined strings ('Supervisor' /
/// 'Employee' for OVR and PIP, 'Manager' for PIP check-ins, 'Approver' / 'Head' / 'Trainee' for EVR).
/// Setters exist so <see cref="IRecordLifecycle"/> can build the row; the module's entity maps them.
/// </summary>
public interface ISignature
{
	string Role { get; set; }

	/// <summary>The signer's HRIS employee id (from the server, never the request body).</summary>
	int EmployeeId { get; set; }

	/// <summary>D5: a <c>data:image/png;base64,...</c> data URL, as the Ops Portal stored it.</summary>
	string SignatureImage { get; set; }

	/// <summary>Taken from <c>IDateTimeProvider.Now</c> by the lifecycle, never supplied by a caller.</summary>
	DateTime SignedAt { get; set; }

	/// <summary>
	/// ADR 0002: a soft-deleted signature is history; it neither blocks a re-sign nor counts toward
	/// completion. Modules without the column inherit false; Scorecard maps its IsDeleted.
	/// </summary>
	bool IsDeleted => false;
}

/// <summary>
/// A record that carries signatures and a stored status. The module's entity implements it over its
/// own signatures navigation; it is also the scope shape (<see cref="IScopedRecord"/>).
/// Load it TRACKED WITH its signatures before the lifecycle sees it:
/// <c>repository.GetTrackedAsync(r =&gt; r.Id == id, ct, r =&gt; r.Signatures)</c>. <c>GetByIdAsync</c>
/// does not include the navigation and <c>Query()</c>/<c>FindAsync</c> are untracked, so either one
/// hands the lifecycle an empty <see cref="Signatures"/> (the duplicate check would pass and
/// completion would never see the earlier signatures).
/// </summary>
public interface ISignedRecord<TSignature> : IScopedRecord where TSignature : class, ISignature, new()
{
	/// <summary>One of <see cref="RecordStatus"/>.</summary>
	string Status { get; set; }

	ICollection<TSignature> Signatures { get; }
}

/// <summary>
/// The signature roles a module accepts, declared ONCE by the module in code (never taken from a
/// request body). <see cref="EmployeeRole"/> is the subject's role ('Employee'; EVR 'Trainee'; the
/// lowercase 'employee' where the module's CHECK constraint stores it, as Scorecard, Coaching and
/// PEV do); every other declared role signs as the supervisor side.
/// Roles are compared <see cref="StringComparison.OrdinalIgnoreCase"/> everywhere in the lifecycle,
/// because the SQL Server columns are case-insensitive and migrated rows use either spelling
/// (security audit L3). A role outside the declared set is a programmer error
/// (<see cref="ArgumentException"/>), not a user error.
/// </summary>
public sealed class SignatureRoles
{
	private readonly string[] _all;

	public SignatureRoles(string employeeRole, params string[] otherRoles)
	{
		string[] all = [employeeRole, .. otherRoles ?? []];
		if (all.Any(string.IsNullOrWhiteSpace))
			throw new ArgumentException("A signature role cannot be empty.", nameof(employeeRole));
		if (all.Distinct(StringComparer.OrdinalIgnoreCase).Count() != all.Length)
			throw new ArgumentException("Signature roles must differ by more than letter case.", nameof(otherRoles));
		EmployeeRole = employeeRole;
		_all = all;
	}

	/// <summary>The subject's role, spelled as the module stores it.</summary>
	public string EmployeeRole { get; }

	/// <summary>Every declared role, the employee role first, spelled as the module stores them.</summary>
	public IReadOnlyList<string> All => _all;

	/// <summary>
	/// The declared spelling of <paramref name="role"/> (case-insensitive match), which is what the
	/// lifecycle stores. Throws <see cref="ArgumentException"/> for a role the module did not declare.
	/// </summary>
	public string Resolve(string role) =>
		_all.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase))
		?? throw new ArgumentException(
			$"'{role}' is not a declared signature role ({string.Join(", ", _all)}).", nameof(role));

	public bool IsEmployee(string role) => string.Equals(role, EmployeeRole, StringComparison.OrdinalIgnoreCase);

	/// <summary>The one comparison every role check uses.</summary>
	public static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Which roles complete a record: it is Completed once every required role has signed.
/// BR-SIG-001 default is the employee alone; OVR requires employee and supervisor; PIP its
/// signatures and every live check-in. Roles match case-insensitively (<see cref="SignatureRoles.Same"/>).
/// </summary>
public sealed record CompletionRule
{
	public CompletionRule(IReadOnlyCollection<string> requiredRoles)
	{
		if (requiredRoles is null || requiredRoles.Count == 0)
			throw new ArgumentException("A completion rule needs at least one required role.", nameof(requiredRoles));
		RequiredRoles = requiredRoles;
	}

	public IReadOnlyCollection<string> RequiredRoles { get; }

	/// <summary>BR-SIG-001: the employee's signature completes the record.</summary>
	public static CompletionRule EmployeeOnly(string employeeRole) => new([employeeRole]);

	public static CompletionRule AllOf(params string[] roles) => new(roles);
}
