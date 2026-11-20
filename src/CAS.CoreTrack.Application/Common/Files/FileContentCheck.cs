namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>
/// Content checks and content types. The content type is derived from the validated extension and
/// never from the client's header. An extension with no entry here is unsupported, so no purpose
/// (File Manager included) can admit it.
/// </summary>
public static class FileContentCheck
{
	/// <summary>How many leading bytes <see cref="Matches"/> needs (also the "first block" for text files).</summary>
	public const int HeadLength = 8192;

	private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
	private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];
	private static readonly byte[] Ole = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
	private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
	private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
	private static readonly byte[] Gif87 = "GIF87a"u8.ToArray();
	private static readonly byte[] Gif89 = "GIF89a"u8.ToArray();

	private static readonly Dictionary<string, string> ContentTypes = new()
	{
		["pdf"] = "application/pdf",
		["docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
		["doc"] = "application/msword",
		["xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
		["xls"] = "application/vnd.ms-excel",
		["pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
		["ppt"] = "application/vnd.ms-powerpoint",
		["csv"] = "text/csv",
		["txt"] = "text/plain",
		["png"] = "image/png",
		["jpg"] = "image/jpeg",
		["jpeg"] = "image/jpeg",
		["gif"] = "image/gif",
		["webp"] = "image/webp"
	};

	public static bool IsSupported(string extension) => ContentTypes.ContainsKey(extension);

	/// <summary>The content type for a supported lowercase extension, otherwise application/octet-stream.</summary>
	public static string ContentTypeFor(string extension) =>
		ContentTypes.GetValueOrDefault(extension, "application/octet-stream");

	/// <summary>
	/// True when <paramref name="head"/> (the first bytes of the file, up to <see cref="HeadLength"/>)
	/// carries the signature of <paramref name="extension"/>. csv and txt must be text: no NUL byte in
	/// the first block (so UTF-16 text is refused too; export as UTF-8).
	/// </summary>
	public static bool Matches(string extension, ReadOnlySpan<byte> head) => extension switch
	{
		"pdf" => head.StartsWith(Pdf),
		"docx" or "xlsx" or "pptx" => head.StartsWith(Zip),
		"doc" or "xls" or "ppt" => head.StartsWith(Ole),
		"png" => head.StartsWith(Png),
		"jpg" or "jpeg" => head.StartsWith(Jpeg),
		"gif" => head.StartsWith(Gif87) || head.StartsWith(Gif89),
		"webp" => head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head.Slice(8, 4).SequenceEqual("WEBP"u8),
		"csv" or "txt" => !head.Contains((byte)0),
		_ => false
	};
}
