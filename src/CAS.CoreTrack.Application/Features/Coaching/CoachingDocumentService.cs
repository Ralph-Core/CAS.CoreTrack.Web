using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>
/// The coaching log PDF, the templates it is rendered from, and the supporting-PDF downloads. Every log call goes
/// through <see cref="IRecordScope"/> (directly, or through <see cref="IRecordFileReader"/> for attachments) under
/// <see cref="ScopePolicies.EmployeeRecord"/> first.
/// </summary>
public sealed class CoachingDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IRecordFileReader files,
	IPdfRenderer pdfRenderer) : ICoachingDocumentService
{
	/// <summary>
	/// The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="CoachingDocumentModel"/>. The
	/// QuestPDF document behind it is Task 3b; until it is registered the renderer refuses the name (as Plan 03 staged
	/// "performance-evaluation" before its document).
	/// </summary>
	public const string PdfTemplate = "coaching";

	public const string NoTemplateMessage = "No coaching template is available. Ask an administrator to add one.";
	public const string TemplateUnavailableMessage = "The selected template is no longer available. Choose another one.";

	private readonly CoachingReader _reader = new(unitOfWork, executor);

	public async Task<ApiResponse<List<CoachingTemplateDto>>> GetTemplatesAsync(CancellationToken ct = default) =>
		ApiResponses.Ok(await ActiveTemplatesAsync(ct));

	public async Task<CoachingPdfFile> GetPdfAsync(int id, int? templateId, CancellationToken ct = default)
	{
		// Ruling R12: the log's scope first, so a hidden log never reveals which templates exist.
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(CoachingReader.Policy, CoachingReader.Ref(id), header, ct);

		// Ruling R12: an active template; omitted = the first active one. A retired or unknown one is a refused
		// reference on a visible log (409, as a missing or inactive FK).
		var templates = await ActiveTemplatesAsync(ct);
		var template = templateId is { } chosen
			? templates.FirstOrDefault(t => t.TemplateId == chosen) ?? throw new ConflictException(TemplateUnavailableMessage)
			: templates.FirstOrDefault() ?? throw new ConflictException(NoTemplateMessage);

		var detail = await _reader.DetailAsync(header, ct);
		var content = await pdfRenderer.RenderAsync(PdfTemplate, new CoachingDocumentModel(detail, template), ct);

		// The old portal's name: "C-{id}-{LastName} {FirstName}.pdf" (CoachingHelper.cs:55).
		return new CoachingPdfFile(content, $"C-{detail.Id}-{detail.EmployeeLastName} {detail.EmployeeFirstName}.pdf");
	}

	public async Task<CoachingAttachmentFile> GetAttachmentAsync(int id, int attachmentId, CancellationToken ct = default)
	{
		// BR-CCH-003 / BR-ACC-005: the attachment joined to its log (null for another log's file, a removed file or a
		// deleted log); the reader checks the log's scope, then opens the STORED name taken from the row.
		var attachment = await _reader.AttachmentAsync(id, attachmentId, ct);
		var content = await files.OpenForRecordAsync(CoachingReader.Policy, CoachingReader.Ref(id), attachment,
			a => a.StoredFileName, FilePurpose.CoachingAttachment, ct);

		// The original name, display only and already cleaned at upload; cleaned again in case of a migrated row.
		return new CoachingAttachmentFile(content, FileUpload.DisplayName(attachment!.FileName, "attachment.pdf"),
			CoachingPdfFile.ContentType);
	}

	private async Task<List<CoachingTemplateDto>> ActiveTemplatesAsync(CancellationToken ct)
	{
		var rows = await executor.ToListAsync(
			unitOfWork.Repository<CoachingTemplate>().Query()
				.Where(t => t.IsActive) // ADR 0002
				.OrderBy(t => t.TemplateId)
				.Select(t => new { t.TemplateId, t.FileName }), ct);

		return rows.Select(t => new CoachingTemplateDto
		{
			TemplateId = t.TemplateId,
			Name = Path.GetFileNameWithoutExtension(t.FileName)
		}).ToList();
	}
}
