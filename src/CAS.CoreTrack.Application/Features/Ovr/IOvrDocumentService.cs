namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>The OVR's PDF. The report's scope is checked first (404 out of scope, BR-ACC-005).</summary>
public interface IOvrDocumentService
{
	/// <summary>The report as saved (BR-OVR-005), one document, "OVR-{id}.pdf".</summary>
	Task<OvrPdfFile> GetPdfAsync(int id, CancellationToken ct = default);
}
