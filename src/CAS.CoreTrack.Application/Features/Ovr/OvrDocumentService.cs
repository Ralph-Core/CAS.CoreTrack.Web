using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>
/// The OVR PDF: scope first (<see cref="IRecordScope"/> under <see cref="ScopePolicies.EmployeeRecord"/>), then the
/// detail as SAVED (the names copied on the report, BR-OVR-005) rendered by <see cref="IPdfRenderer"/>.
/// </summary>
public sealed class OvrDocumentService(
	IUnitOfWork unitOfWork,
	IQueryExecutor executor,
	IRecordScope scope,
	IEmployeeDirectory directory,
	IPdfRenderer pdfRenderer) : IOvrDocumentService
{
	/// <summary>The template name the <see cref="IPdfRenderer"/> knows; its model is <see cref="OvrDocumentModel"/>.</summary>
	public const string PdfTemplate = "ovr";

	private readonly OvrReader _reader = new(unitOfWork, executor, directory);

	public async Task<OvrPdfFile> GetPdfAsync(int id, CancellationToken ct = default)
	{
		// BR-ACC-005: a hidden report is the same 404 as a missing one, before anything is rendered.
		var header = await _reader.HeaderAsync(id, ct);
		await scope.EnsureCanViewAsync(OvrReader.Policy, OvrReader.Ref(id), header, ct);

		var detail = await _reader.DetailAsync(header, ct);
		var content = await pdfRenderer.RenderAsync(PdfTemplate, new OvrDocumentModel(detail), ct);

		// The old portal's name without its time stamp (OvrViolationReportService.cs: "OVR-{id}-{stamp}.pdf").
		return new OvrPdfFile(content, $"OVR-{detail.Id}.pdf");
	}
}
