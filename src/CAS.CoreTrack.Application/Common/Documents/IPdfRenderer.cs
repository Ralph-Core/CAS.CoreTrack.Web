namespace CAS.CoreTrack.Application.Common.Documents;

/// <summary>
/// Renders a module PDF from a named template and a model (the module's DTO). Interface only; the
/// implementation lands in Plan 02 (design §6.7).
/// </summary>
/// <remarks>
/// Decision D3 (library): the old portal uses <c>Syncfusion.Pdf.Net.Core</c> and
/// <c>Syncfusion.DocIO.Net.Core</c> 31.2.15 (commercial licence) plus <c>DocumentFormat.OpenXml</c>, per
/// <c>core-ops-portal/Core.Agile.OpsPortal.Web.Server/Core.Agile.OpsPortal.Web.Server.csproj</c>.
/// Plan 02 must check that the licence covers CoreTrack, or fall back to QuestPDF Community after a
/// licence check (design D3). No package is referenced here.
/// </remarks>
public interface IPdfRenderer
{
	/// <param name="templateName">A template the implementation knows, e.g. "scorecard".</param>
	/// <param name="model">The data to render.</param>
	/// <param name="ct">Cancellation.</param>
	Task<byte[]> RenderAsync<TModel>(string templateName, TModel model, CancellationToken ct = default);
}
