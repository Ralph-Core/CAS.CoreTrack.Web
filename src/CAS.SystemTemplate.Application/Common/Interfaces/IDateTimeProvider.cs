namespace CAS.SystemTemplate.Application.Common.Interfaces;

public interface IDateTimeProvider
{
	/// <summary>Wall-clock time in Asia/Manila. Use this for anything a user reads.</summary>
	DateTime Now { get; }
	DateTime UtcNow { get; }
	DateOnly Today { get; }
}
