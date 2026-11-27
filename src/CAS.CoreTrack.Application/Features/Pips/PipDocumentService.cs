using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>
/// The PIP PDF (ruling R14): scope first (<see cref="IRecordScope"/> under <see cref="ScopePolicies.EmployeeRecord"/>),
/// then the detail rendered by <see cref="IPdfRenderer"/>.
/// </summary>
public sealed class PipDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IPdfRenderer pdfRenderer) : IPipDocumentService
{
	/// <summary>
	/// The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="PipDocumentModel"/>. The QuestPDF
	/// document behind it is Task 3b; until it is registered the renderer refuses the name (as Plan 04 staged
	/// "coaching" before its document).
	/// </summary>
	public const string PdfTemplate = "pip";

	private readonly PipReader _reader = new(unitOfWork, executor);

	public async Task<PipPdfFile> GetPdfAsync(int id, CancellationToken ct = default)
	{
		// BR-ACC-005: a hidden PIP is the same 404 as a missing one, before anything is rendered.
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(PipReader.Policy, PipReader.Ref(id), header, ct);

		var detail = await _reader.DetailAsync(header, ct);
		var content = await pdfRenderer.RenderAsync(PdfTemplate, new PipDocumentModel(detail), ct);

		// Ruling R14 / the old portal's name (PipSessionService.cs:585-657).
		return new PipPdfFile(content, $"PIP-{detail.Id}.pdf");
	}
}
