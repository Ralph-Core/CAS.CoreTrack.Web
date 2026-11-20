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
}

/// <summary>
/// A record that carries signatures and a stored status. The module's entity implements it over its
/// own signatures navigation; it is also the scope shape (<see cref="IScopedRecord"/>).
/// </summary>
public interface ISignedRecord<TSignature> : IScopedRecord where TSignature : class, ISignature, new()
{
	/// <summary>One of <see cref="RecordStatus"/>.</summary>
	string Status { get; set; }

	ICollection<TSignature> Signatures { get; }
}

/// <summary>
/// Which roles complete a record: it is Completed once every required role has signed.
/// BR-SIG-001 default is the employee alone; OVR requires employee and supervisor; PIP its
/// signatures and every live check-in.
/// </summary>
public sealed record CompletionRule(IReadOnlyCollection<string> RequiredRoles)
{
	/// <summary>BR-SIG-001: the employee's signature completes the record.</summary>
	public static CompletionRule EmployeeOnly(string employeeRole) => new([employeeRole]);

	public static CompletionRule AllOf(params string[] roles) => new(roles);
}
