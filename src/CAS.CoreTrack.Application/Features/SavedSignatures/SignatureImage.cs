namespace CAS.CoreTrack.Application.Features.SavedSignatures;

/// <summary>
/// D5: the Ops Portal's format, kept so migrated signatures render unchanged: a PNG data URL,
/// at most 1,000,000 characters (Ops Portal SignatureInput.MaxLength).
/// </summary>
public static class SignatureImage
{
	public const string PngDataUrlPrefix = "data:image/png;base64,";
	public const int MaxLength = 1_000_000;

	public static bool IsValidFormat(string? value) =>
		!string.IsNullOrWhiteSpace(value)
		&& value.StartsWith(PngDataUrlPrefix, StringComparison.Ordinal)
		&& value.Length > PngDataUrlPrefix.Length;
}
