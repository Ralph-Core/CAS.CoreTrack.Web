using System.Text;
using CAS.CoreTrack.Application.Common.Access;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace CAS.CoreTrack.Infrastructure.Identity;

/// <summary>
/// Admin role previews (Plan 00 Task 9): decides whether this request's
/// <c>X-CoreTrack-Preview</c> header is honoured. The ONLY code that reads the header.
/// </summary>
/// <remarks>
/// It never resolves access itself: <see cref="CurrentUser"/> computes the caller's REAL access
/// types first and passes them in, then applies the answer. That ordering is what keeps the two
/// from recursing into each other (this class takes no <c>ICurrentUser</c>), and it means the
/// decision "is this caller an Admin?" is always made on the real types, never on a preview.
/// Scoped and stateless; <see cref="CurrentUser"/> memoises the answer for the request.
/// </remarks>
public sealed class PreviewContext(IHttpContextAccessor accessor, ILogger<PreviewContext> logger)
{
	public const string HeaderName = "X-CoreTrack-Preview";

	/// <summary>How much of an unrecognised value is ever written to a log.</summary>
	internal const int LoggedValueCap = 32;

	/// <summary>
	/// The preview code to act as, or null. Honoured only when <paramref name="realCodes"/>
	/// contains ADMIN and the header is sent once with exactly <c>AGENT</c> or <c>HR_PERSONNEL</c>
	/// (case-sensitive, surrounding whitespace trimmed). Anything else is ignored, never an error.
	/// </summary>
	public string? Resolve(IReadOnlyCollection<string> realCodes)
	{
		if (accessor.HttpContext?.Request.Headers is not { } headers
			|| !headers.TryGetValue(HeaderName, out var values))
			return null;

		// A non-Admin's header is ignored outright: no error and nothing above Debug, so a client
		// that always sends it (or a probe) neither fails nor fills the logs.
		if (!realCodes.Contains(AccessTypeCodes.Admin, StringComparer.OrdinalIgnoreCase))
		{
			logger.LogDebug("Ignored {Header}: the caller does not hold ADMIN.", HeaderName);
			return null;
		}

		// An empty or blank header is "no preview", not a mistake worth logging.
		if (values.All(string.IsNullOrWhiteSpace)) return null;

		// Exactly one value; the header sent twice is ambiguous and is ignored.
		var value = values.Count == 1 ? values[0]!.Trim() : null;
		if (value is not null && AccessPreview.PreviewableCodes.Contains(value))
		{
			logger.LogDebug("Admin preview as {PreviewCode} for user {UserId}.", value,
				accessor.HttpContext.User.FindFirst("user_id")?.Value);
			return value;
		}

		var raw = string.Join(",", values.ToArray());
		logger.LogInformation("Ignored {Header}: unrecognised value '{Value}' (length {Length}).",
			HeaderName, Sanitise(raw), raw.Length);
		return null;
	}

	/// <summary>Letters, digits, '_' and '-' only, at most <see cref="LoggedValueCap"/> of them:
	/// enough to diagnose a client typo, never enough to forge a log line or dump a payload.</summary>
	private static string Sanitise(string raw)
	{
		var safe = new StringBuilder(LoggedValueCap + 1);
		foreach (var c in raw)
		{
			if (safe.Length == LoggedValueCap) return safe.Append('…').ToString();
			safe.Append(char.IsAsciiLetterOrDigit(c) || c is '_' or '-' ? c : '?');
		}
		return safe.ToString();
	}
}
