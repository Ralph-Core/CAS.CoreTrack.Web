namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// D5: the Ops Portal's format, kept so migrated signatures render unchanged: a PNG data URL,
/// at most 1,000,000 characters (Ops Portal SignatureInput.MaxLength). Used by the saved-signature
/// validator and by <see cref="IRecordLifecycle"/>.
/// </summary>
public static class SignatureImage
{
	public const string PngDataUrlPrefix = "data:image/png;base64,";
	public const int MaxLength = 1_000_000;

	public const string EmptyMessage = "Draw your signature first.";
	public const string UnreadableMessage = "The signature could not be read. Clear it and sign again.";
	public const string TooLargeMessage = "The signature is too large. Clear it and sign again.";

	/// <summary>Null when the image is acceptable, otherwise the message to show.</summary>
	public static string? Validate(string? value)
	{
		if (string.IsNullOrWhiteSpace(value)) return EmptyMessage;
		if (!value.StartsWith(PngDataUrlPrefix, StringComparison.Ordinal) || value.Length == PngDataUrlPrefix.Length)
			return UnreadableMessage;
		if (value.Length > MaxLength) return TooLargeMessage;
		return null;
	}
}
