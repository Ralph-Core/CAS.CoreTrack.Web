namespace CAS.CoreTrack.Application.Features.Pips;

/// <summary>The PIP's PDF (ruling R14). The PIP's scope is checked first (404 out of scope, BR-ACC-005).</summary>
public interface IPipDocumentService
{
	/// <summary>Ruling R14: ONE document, the PIP followed by each live check-in in CreatedAt order; "PIP-{id}.pdf".</summary>
	Task<PipPdfFile> GetPdfAsync(int id, CancellationToken ct = default);
}
