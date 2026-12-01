using System.IO.Compression;
using System.Text;

namespace CAS.CoreTrack.Application.Tests.Documents;

/// <summary>
/// Hand-built .docx packages (raw ZIP entries, no SDK) for the package inspector and the Policies harness: a minimal valid
/// Word document and the hostile shapes of the security audit (H1 nesting, H2 zip bomb, M1 external / embedded parts,
/// L1 broken or non-Word ZIPs). Bytes only: nothing here is ever stamped.
/// </summary>
public static class PolicyPackages
{
	public const string MainType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";
	public const string MacroMainType = "application/vnd.ms-word.document.macroEnabled.main+xml";
	public const string RelationshipNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/";

	private const string Head = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
		+ "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" "
		+ "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><w:body>";
	private const string Tail = "</w:body></w:document>";

	/// <summary>One paragraph holding <c>{EmployeeSignature}</c>.</summary>
	public static readonly string Body = "<w:p><w:r><w:t>{EmployeeSignature}</w:t></w:r></w:p>";

	/// <summary>A minimal Word document (content types, package relationship, main part, its relationships).</summary>
	public static byte[] Minimal(string? mainType = null, string? documentRelationships = null, string? body = null,
		IReadOnlyDictionary<string, byte[]>? extra = null, string? extraContentTypes = null) =>
		Zip(new Dictionary<string, byte[]>
		{
			["[Content_Types].xml"] = Utf8(
				"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
				+ "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
				+ "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
				+ $"<Override PartName=\"/word/document.xml\" ContentType=\"{mainType ?? MainType}\"/>"
				+ (extraContentTypes ?? string.Empty) + "</Types>"),
			["_rels/.rels"] = Utf8(
				"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
				+ $"<Relationship Id=\"rId1\" Type=\"{RelationshipNs}officeDocument\" Target=\"word/document.xml\"/></Relationships>"),
			["word/document.xml"] = Utf8(Head + (body ?? Body) + Tail),
			["word/_rels/document.xml.rels"] = Utf8(
				"<?xml version=\"1.0\" encoding=\"UTF-8\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
				+ (documentRelationships ?? string.Empty) + "</Relationships>"),
		}.Concat(extra ?? new Dictionary<string, byte[]>()).ToDictionary());

	/// <summary>Security audit H1: <paramref name="depth"/> nested content controls (about 1 KB at 1,000 levels).</summary>
	public static byte[] Nested(int depth)
	{
		var body = new StringBuilder(Body);
		for (var i = 0; i < depth; i++) body.Append("<w:sdt><w:sdtContent>");
		body.Append("<w:p><w:r><w:t>x</w:t></w:r></w:p>");
		for (var i = 0; i < depth; i++) body.Append("</w:sdtContent></w:sdt>");
		return Minimal(body: body.ToString());
	}

	/// <summary>Security audit H2: a main part of <paramref name="megabytes"/> MB of text that compresses to almost nothing.</summary>
	public static byte[] Bomb(int megabytes)
	{
		var stream = new MemoryStream();
		using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
		{
			foreach (var (name, bytes) in ReadEntries(Minimal()).Where(e => e.Key != "word/document.xml"))
				Write(zip, name, bytes);
			using var part = zip.CreateEntry("word/document.xml", CompressionLevel.SmallestSize).Open();
			part.Write(Utf8(Head + "<w:p><w:r><w:t>"));
			var chunk = Encoding.ASCII.GetBytes(new string('A', 1024 * 1024));
			for (var i = 0; i < megabytes; i++) part.Write(chunk);
			part.Write(Utf8("</w:t></w:r></w:p>" + Tail));
		}

		return stream.ToArray();
	}

	public static byte[] Zip(IReadOnlyDictionary<string, byte[]> entries)
	{
		var stream = new MemoryStream();
		using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
			foreach (var (name, bytes) in entries)
				Write(zip, name, bytes);
		return stream.ToArray();
	}

	public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

	public static string Relationship(string type, string target, bool external = false) =>
		$"<Relationship Id=\"rX{type}\" Type=\"{RelationshipNs}{type}\" Target=\"{target}\""
		+ (external ? " TargetMode=\"External\"" : string.Empty) + "/>";

	private static void Write(ZipArchive zip, string name, byte[] bytes)
	{
		using var entry = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
		entry.Write(bytes);
	}

	private static Dictionary<string, byte[]> ReadEntries(byte[] package)
	{
		using var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
		return zip.Entries.ToDictionary(e => e.FullName, e =>
		{
			using var content = e.Open();
			using var copy = new MemoryStream();
			content.CopyTo(copy);
			return copy.ToArray();
		});
	}
}
