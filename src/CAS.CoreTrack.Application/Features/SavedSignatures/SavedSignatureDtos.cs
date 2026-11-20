namespace CAS.CoreTrack.Application.Features.SavedSignatures;

/// <summary>One of the caller's reusable signatures. Signature is the D5 PNG data URL.</summary>
public sealed record SavedSignatureDto
{
	public int Id { get; init; }
	public string Signature { get; init; } = string.Empty;
	public DateTime CreatedAt { get; init; }
}

/// <summary>The employee is the caller; no employee id is accepted from the client.</summary>
public sealed record CreateSavedSignatureRequest(string Signature);
