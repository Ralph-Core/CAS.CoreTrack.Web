namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>
/// BR-FMG-004 / ruling R15: the ONE place that decides whether a stored file may open inline in the browser. Inline
/// only when the type's <c>fmg.AllowedFileTypes</c> row has <c>AllowInlineView</c> set AND the extension is in
/// <see cref="InlineAllowList"/>; everything else is <c>Content-Disposition: attachment</c>, and
/// <see cref="AlwaysAttachment"/> (web content that would run in CoreTrack's origin) is an attachment whatever a row
/// says. The controller sets the headers from the answer; the content type is the stored row's, never sniffed.
/// </summary>
public static class FileManagerServing
{
	/// <summary>The code allow-list: types a browser renders without running anything.</summary>
	public static readonly IReadOnlySet<string> InlineAllowList =
		new HashSet<string>(StringComparer.Ordinal) { "pdf", "png", "jpg", "jpeg", "gif", "txt" };

	/// <summary>Never inline, even if a row says so (BR-FMG-004).</summary>
	public static readonly IReadOnlySet<string> AlwaysAttachment =
		new HashSet<string>(StringComparer.Ordinal) { "html", "htm", "js", "mjs", "css", "svg", "xml", "xhtml" };

	/// <summary>
	/// True when the file may be served inline. <paramref name="extension"/> is taken with or without its leading dot,
	/// in any case (fmg.Files stores ".pdf").
	/// </summary>
	public static bool IsInline(string? extension, bool allowInlineView)
	{
		var normalized = Normalize(extension);
		if (AlwaysAttachment.Contains(normalized)) return false;
		return allowInlineView && InlineAllowList.Contains(normalized);
	}

	/// <summary>"pdf" for ".PDF", "pdf" or " .pdf "; empty for null.</summary>
	public static string Normalize(string? extension) =>
		(extension ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant();
}
