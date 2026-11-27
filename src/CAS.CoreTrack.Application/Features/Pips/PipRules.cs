using CAS.CoreTrack.Application.Common.Text;
using CAS.CoreTrack.Application.Features.Scorecards;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// The PIP's pure rules (Plan 05): the review length (BR-PIP-001), completion (BR-PIP-004) and the form's sizes
/// (BR-PIP-002, BR-PIP-003). No I/O; the client mirrors <see cref="ReviewLengthWeeks"/> in a pure .ts and must give
/// the same answer.
/// </summary>
public static class PipRules
{
	/// <summary>BR-PIP-002 / ruling R8: a new PIP form starts with this many empty performance-issue cards.</summary>
	public const int DefaultIssueCount = 4;

	/// <summary>BR-PIP-002 / ruling R8: a PIP holds at most this many issues (a size bound; the old form had none).</summary>
	public const int MaxIssues = 20;

	/// <summary>BR-PIP-001: <c>pip.Sessions.ReviewLength</c> is DECIMAL(5,2).</summary>
	public const decimal MaxReviewLength = 999.99m;

	/// <summary>BR-PIP-001: the stored length keeps two decimals.</summary>
	public const int ReviewLengthDecimals = 2;

	/// <summary>
	/// BR-PIP-003: bounds the posted notes (one per active objective; six is the working assumption, so this is far
	/// above any form).
	/// </summary>
	public const int MaxNotes = 50;

	/// <summary>
	/// SEC Info I1: every PIP and check-in date lies in this range (400 on the field), well inside SQL Server's DATETIME
	/// (1753..9999), so an absurd date is a validation error and never a SqlDateTime overflow (500).
	/// </summary>
	public static readonly DateOnly MinDate = new(2000, 1, 1);

	/// <inheritdoc cref="MinDate"/>
	public static readonly DateOnly MaxDate = new(2100, 12, 31);

	/// <summary>
	/// SEC M1 (Plan 05 final review): a PIP holds at most this many live weekly check-ins, so one PIP (and its PDF)
	/// cannot grow without bound. 26 = half a year of weekly check-ins; the old portal had no limit (open question).
	/// </summary>
	public const int MaxCheckIns = 26;

	/// <summary>
	/// Every rich field (Issue, IssueDetails, a check-in note) is an editor with tables and pasted screenshots in the
	/// old portal (DataEntry.jsx:224-239, WeeklyCheckinLogModal.jsx), so each gets the Scorecard's Supervisor
	/// Comments limits (BR-SCR-007) and the same order: PreCheck, sanitise, Check (Coaching's PerfConcerns pattern).
	/// </summary>
	public static readonly RichTextLimits RichTextLimits = ScorecardRules.SupervisorCommentLimits;

	/// <summary>Raw ceiling the validators check before anything parses a rich field (as ScorecardRules').</summary>
	public const int MaxRawRichTextLength = ScorecardRules.MaxRawSupervisorCommentsLength;

	/// <summary>
	/// BR-PIP-001 / ruling R6: (PeriodEnd - PeriodStart + 1 day) / 7, i.e. inclusive days in weeks, rounded to 2
	/// decimals half away from zero. CHANGED from the old client, which counted exclusive days and rounded to a whole
	/// week (<c>Math.round(diffDays / 7)</c>, cas.opsportal.web.client/src/features/pip/pages/DataEntry.jsx:75-86);
	/// open question (ae). The caller checks <paramref name="end"/> is not before <paramref name="start"/>.
	/// </summary>
	public static decimal ReviewLengthWeeks(DateOnly start, DateOnly end) =>
		// "+ 0.00m" keeps the scale at 2, so 14 days is 2.00 (as DECIMAL(5,2) stores and JSON sends it), not 2.
		decimal.Round((end.DayNumber - start.DayNumber + 1) / 7m, ReviewLengthDecimals, MidpointRounding.AwayFromZero) + 0.00m;

	/// <summary>
	/// BR-PIP-004 / ruling R13: Completed when the employee has signed the PIP itself AND every live (not deleted)
	/// check-in carries an Employee signature; a PIP with no check-in needs only its own signature.
	/// </summary>
	/// <param name="pipEmployeeSigned">The PIP has an Employee signature.</param>
	/// <param name="liveCheckInsEmployeeSigned">One entry per live check-in: whether it has an Employee signature.</param>
	public static bool IsCompleted(bool pipEmployeeSigned, IEnumerable<bool> liveCheckInsEmployeeSigned) =>
		pipEmployeeSigned && liveCheckInsEmployeeSigned.All(signed => signed);
}
