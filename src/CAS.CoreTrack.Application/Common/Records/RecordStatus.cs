namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// The stored record status (BR-SIG-005). Spelled exactly as the Status CHECK constraints of the
/// module schemas, so a value from here can never be rejected by the database.
/// </summary>
public static class RecordStatus
{
	public const string Pending = "Pending";
	public const string Completed = "Completed";
}
