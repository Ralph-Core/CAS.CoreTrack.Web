using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>The evaluation PDF and <c>POST /{id}/email</c> (BR-PEV-007; rulings P2, P3), as IScorecardDocumentService.</summary>
public interface IEvaluationDocumentService
{
	/// <summary>
	/// Scoped (404 out of scope); renders the stored evaluation, never a recomputed one (BR-PEV-008, BR-PEV-010).
	/// HR may download an SFR3 evaluation it can see (BR-PEV-011, ruling S7).
	/// </summary>
	Task<EvaluationPdfFile> GetPdfAsync(int id, CancellationToken ct = default);

	/// <summary>
	/// Pending: the "please acknowledge" email to the employee (Cc the sender). Signed: the signed email again
	/// (To the evaluator, Cc the employee, PDF attached). Recipients come from HRIS only. Out of scope 404; a caller
	/// who sees the evaluation only through HR's view-only reach 409 (BR-PEV-011); failures surface to the caller.
	/// </summary>
	Task<ApiResponse> SendEmailAsync(int id, CancellationToken ct = default);
}
