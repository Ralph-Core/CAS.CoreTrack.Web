using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>
/// The coaching log's files: the PDF rendered from a template (ruling R12) and the supporting PDFs (BR-CCH-003). Every
/// call that names a log checks its scope first (404 out of scope, BR-ACC-005).
/// </summary>
public interface ICoachingDocumentService
{
	/// <summary>Ruling R12: the active templates (cch.Templates) the PDF dialog offers, in id order.</summary>
	Task<ApiResponse<List<CoachingTemplateDto>>> GetTemplatesAsync(CancellationToken ct = default);

	/// <summary>
	/// Ruling R12: the log rendered with <paramref name="templateId"/> (an active template; omitted = the first active
	/// one, or the default layout when none is active; a retired or unknown one = 409). Scope on the log first.
	/// </summary>
	Task<CoachingPdfFile> GetPdfAsync(int id, int? templateId, CancellationToken ct = default);

	/// <summary>
	/// BR-CCH-003 / ruling R3: one live supporting PDF of the log. The attachment is loaded joined to its log and the
	/// log's scope is checked before the disk is touched; a file of another log, a removed file, a deleted log and a
	/// hidden log all answer the same 404.
	/// </summary>
	Task<CoachingAttachmentFile> GetAttachmentAsync(int id, int attachmentId, CancellationToken ct = default);
}
