using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>The scorecard PDF and the two emails (BR-SCR-004; Task 4 addendum rulings 1 to 3).</summary>
public interface IScorecardDocumentService
{
	/// <summary>Scoped (404 out of scope); renders the stored record, never a recomputed one (BR-SCR-005).</summary>
	Task<ScorecardPdfFile> GetPdfAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// Pending: the "please acknowledge" email to the employee (Cc the sender). Completed: the signed
	/// email again (To the evaluator, Cc the employee, PDF attached). Recipients come from HRIS only.
	/// Scoped (404 out of scope); failures surface to the caller.
	/// </summary>
	Task<ApiResponse> SendEmailAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// The signed-scorecard email sent after the employee signs. No scope check: the caller has just
	/// signed the record. Throws on failure; <see cref="IScorecardService.AcknowledgeAsync"/> makes it
	/// best-effort.
	/// </summary>
	Task SendSignedAsync(int id, CancellationToken ct = default);
}
