namespace CAS.CoreTrack.Application.Common.Text;

/// <summary>
/// Cleans user-supplied HTML down to the allowed tags and attributes and measures what is left.
/// Implemented in Infrastructure (third-party sanitiser); the rules that use the result live in <see cref="RichText"/>.
/// </summary>
public interface IRichTextSanitizer
{
	/// <summary>Sanitises <paramref name="input"/> and returns the safe HTML with its measurements.</summary>
	RichTextContent Sanitize(string? input);
}

/// <summary>
/// Sanitised rich text and its measurements. <paramref name="TextLength"/> is the visible text with whitespace
/// runs collapsed and trimmed; <paramref name="ImageSources"/> are the <c>src</c> values that survived sanitising.
/// </summary>
public sealed record RichTextContent(
	string Html,
	int TextLength,
	int TableCount,
	int CellCount,
	IReadOnlyList<string> ImageSources);
