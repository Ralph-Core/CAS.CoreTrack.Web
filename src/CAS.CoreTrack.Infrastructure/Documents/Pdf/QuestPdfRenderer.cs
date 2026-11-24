using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Features.Scorecards;
using QuestPDF.Fluent;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace CAS.CoreTrack.Infrastructure.Documents.Pdf;

/// <summary>
/// <see cref="IPdfRenderer"/> on QuestPDF Community (decision D3). The template name picks a per-template
/// <see cref="IDocument"/>; a new module's PDF (Plan 03 PEV) is a new class and one line in
/// <see cref="Templates"/>, not a change to an existing document. An unknown name, or a model of the wrong
/// type for the template, throws.
/// </summary>
public sealed class QuestPdfRenderer : IPdfRenderer
{
	private static readonly IReadOnlyDictionary<string, (Type Model, Func<object, IDocument> Create)> Templates =
		new Dictionary<string, (Type, Func<object, IDocument>)>(StringComparer.Ordinal)
		{
			[ScorecardDocumentService.PdfTemplate] = (typeof(ScorecardDetailDto), model => new ScorecardDocument((ScorecardDetailDto)model)),
		};

	static QuestPdfRenderer()
	{
		// D3: QuestPDF Community licence, confirmed for CoreTrack by Ralph on 2026-11-24. Set once, before any render.
		QuestPDF.Settings.License = LicenseType.Community;
	}

	public Task<byte[]> RenderAsync<TModel>(string templateName, TModel model, CancellationToken ct = default)
	{
		if (!Templates.TryGetValue(templateName, out var template))
			throw new ArgumentException($"There is no PDF template named '{templateName}'.", nameof(templateName));

		if (model is null || !template.Model.IsInstanceOfType(model))
			throw new ArgumentException(
				$"PDF template '{templateName}' renders a {template.Model.Name}, not a {typeof(TModel).Name}.", nameof(model));

		ct.ThrowIfCancellationRequested();
		// QuestPDF layout is synchronous and CPU-bound; one document is small.
		return Task.FromResult(template.Create(model).GeneratePdf());
	}
}
