using System.Globalization;

namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>
/// One uploaded file as a module service receives it, so Application never sees ASP.NET's <c>IFormFile</c>
/// (Web.Server maps it). <see cref="FileName"/> is the client's name: display only, never a path; the stored
/// name comes from <see cref="IFileStore.SaveAsync"/>. <see cref="Open"/> is called once, when the file is saved.
/// </summary>
/// <param name="FileName">The original name as sent (untrusted).</param>
/// <param name="Open">Opens the content for reading; the caller disposes the stream.</param>
public sealed record FileUpload(string FileName, Func<Stream> Open)
{
	/// <summary>The longest display name kept (cch.Attachments.FileName is NVARCHAR(255)).</summary>
	public const int MaxDisplayNameLength = 255;

	/// <summary>
	/// The name as shown and offered back on download: the last path segment only, control, format and path characters
	/// removed, at most <see cref="MaxDisplayNameLength"/> characters with the extension kept;
	/// <paramref name="fallback"/> when nothing is left.
	/// </summary>
	public static string DisplayName(string? original, string fallback)
	{
		var name = original ?? string.Empty;
		var slash = name.LastIndexOfAny(['/', '\\']);
		if (slash >= 0) name = name[(slash + 1)..];

		// Plan 04 SEC L2: format characters too (U+200E/F marks, U+202A-U+202E embeddings and overrides, U+2066-U+2069
		// isolates, zero-width characters), so a name cannot display its extension reversed (U+202E before "fdp.exe").
		name = new string(name.Where(c => !char.IsControl(c)
				&& char.GetUnicodeCategory(c) != UnicodeCategory.Format
				&& c is not ('"' or '<' or '>' or '|' or ':' or '*' or '?'))
			.ToArray()).Trim();
		if (name.Length == 0 || name.Trim('.').Length == 0) return fallback;

		if (name.Length <= MaxDisplayNameLength) return name;
		var dot = name.LastIndexOf('.');
		var extension = dot > 0 && name.Length - dot <= 16 ? name[dot..] : string.Empty;
		return name[..(MaxDisplayNameLength - extension.Length)] + extension;
	}
}
