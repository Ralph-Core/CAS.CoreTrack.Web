using CAS.CoreTrack.Application.Features.Policies;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// <see cref="IPolicyDocumentStamper"/> (Plan 06 ruling R7).
/// <para><b>STUB (Plan 06 Task 3a):</b> returns the stored .docx unchanged, so preview and download work end to end.
/// Task 3b replaces the body with the DocumentFormat.OpenXml stamping (placeholders split across runs; body, headers,
/// footers and tables; the 150 x 50 px signature image and its caption; blanking). Until then no signature is stamped
/// and placeholders show as typed in the template.</para>
/// </summary>
public sealed class OpenXmlPolicyDocumentStamper : IPolicyDocumentStamper
{
	public async Task<byte[]> StampAsync(Stream template, PolicyStampModel model, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(template);
		ArgumentNullException.ThrowIfNull(model);

		// Task 3b: stamp here. In memory only (R7: no copy is written to disk).
		using var copy = new MemoryStream();
		await template.CopyToAsync(copy, ct);
		return copy.ToArray();
	}
}
