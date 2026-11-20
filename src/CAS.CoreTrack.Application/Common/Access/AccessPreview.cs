using System.Collections.Frozen;

namespace CAS.CoreTrack.Application.Common.Access;

/// <summary>
/// An Admin role preview as resolved for this request (Plan 00 Task 9; ADR 0005 seam).
/// A struct on purpose: its default, <c>(null, false)</c>, is "no preview, may not preview",
/// which is the safe answer for anything that has not resolved one.
/// </summary>
/// <param name="Code">The honoured preview access type code (<see cref="AccessTypeCodes.Agent"/> or
/// <see cref="AccessTypeCodes.HrPersonnel"/>), or null when no preview is in force.</param>
/// <param name="CanPreview">True when the caller's REAL access types (before any preview) include
/// <see cref="AccessTypeCodes.Admin"/>.</param>
public readonly record struct AccessPreview(string? Code, bool CanPreview)
{
	/// <summary>The one message every write refused during a preview carries (HTTP 409).</summary>
	public const string ReadOnlyMessage = "Preview is read-only";

	/// <summary>The access types an Admin may preview as, exactly as the client sends them.</summary>
	public static readonly FrozenSet<string> PreviewableCodes =
		FrozenSet.Create(StringComparer.Ordinal, AccessTypeCodes.Agent, AccessTypeCodes.HrPersonnel);

	public bool IsActive => Code is not null;
}
