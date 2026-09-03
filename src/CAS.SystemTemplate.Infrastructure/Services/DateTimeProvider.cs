using CAS.SystemTemplate.Application.Common.Interfaces;

namespace CAS.SystemTemplate.Infrastructure.Services;

public sealed class DateTimeProvider : IDateTimeProvider
{
	private static readonly TimeZoneInfo PhilippineTime = ResolveTimeZone();

	public DateTime UtcNow => DateTime.UtcNow;
	public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, PhilippineTime);
	public DateOnly Today => DateOnly.FromDateTime(Now);

	private static TimeZoneInfo ResolveTimeZone()
	{
		// .NET on Windows accepts IANA ids via ICU, but a machine with ICU disabled
		// still needs the Windows id.
		try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila"); }
		catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time"); }
	}
}
