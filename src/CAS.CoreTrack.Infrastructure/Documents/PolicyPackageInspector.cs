using System.IO.Compression;
using System.Xml;
using CAS.CoreTrack.Application.Features.Policies;

namespace CAS.CoreTrack.Infrastructure.Documents;

/// <summary>
/// <see cref="IPolicyDocumentInspector"/> (Plan 06 final fix wave; security audit H1, H2, M1, L1; final review I2). The
/// package is read with <see cref="ZipArchive"/> and every XML part with a streaming <see cref="XmlReader"/>, never with
/// the OpenXML SDK (whose element tree is built recursively: a ~1 KB file of deeply nested content controls overflows
/// the stack and kills the process, which no catch can stop). It refuses:
/// <list type="bullet">
/// <item>a package over <see cref="MaxTotalBytes"/> as stored, or one that is not a readable ZIP;</item>
/// <item>more than <see cref="MaxEntries"/> entries;</item>
/// <item>more than <see cref="MaxEntryBytes"/> REAL decompressed bytes in one entry or <see cref="MaxTotalBytes"/> in
/// all (counted while reading; the sizes the ZIP declares are never trusted);</item>
/// <item>XML that is not well formed, has a DTD, or nests deeper than <see cref="MaxDepth"/>;</item>
/// <item>no <c>[Content_Types].xml</c>, or no main document part whose content type is exactly
/// <see cref="MainDocumentContentType"/> (a macro-enabled document or a template under a .docx name is refused);</item>
/// <item>an external relationship other than a hyperlink (remote template, linked picture or frame: an NTLM leak when
/// Word opens the copy), and any relationship of the refused types (altChunk, VBA project, OLE object, ActiveX control,
/// attached template), or a part whose content type is one of those.</item>
/// </list>
/// Field codes (INCLUDEPICTURE, INCLUDETEXT, DDE) are text inside the document and are NOT inspected (SECURITY-NOTES).
/// </summary>
public sealed class PolicyPackageInspector : IPolicyDocumentInspector
{
	public const int MaxEntries = 1_000;
	public const long MaxTotalBytes = 50L * 1024 * 1024;
	public const long MaxEntryBytes = 25L * 1024 * 1024;
	public const int MaxDepth = 128;

	public const string MainDocumentContentType =
		"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";

	private const string ContentTypesEntry = "[Content_Types].xml";
	private const string PackageRelationshipsEntry = "_rels/.rels";

	/// <summary>The last segment of a relationship type URI (transitional and strict namespaces alike).</summary>
	private const string OfficeDocumentType = "officeDocument";
	private const string HyperlinkType = "hyperlink";

	private static readonly HashSet<string> RefusedRelationshipTypes = new(StringComparer.OrdinalIgnoreCase)
	{
		"aFChunk", "vbaProject", "oleObject", "control", "attachedTemplate",
		// The parts behind them: the ActiveX binary and the VBA project's data / signature.
		"activeXControlBinary", "wordVbaData", "vbaProjectSignature"
	};

	/// <summary>Content types of the parts behind the refused relationships (a part may be present without one).</summary>
	private static readonly string[] RefusedContentTypeMarks = ["macroEnabled", "vbaProject", "vbaData", "activeX", "oleObject"];

	public async Task<PolicyPackageVerdict> InspectAsync(Stream package, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(package);

		// Bounded copy: ZipArchive needs a seekable stream, and the stored size is the first limit.
		using var buffer = new MemoryStream();
		var chunk = new byte[81920];
		int read;
		while ((read = await package.ReadAsync(chunk, ct)) > 0)
		{
			if (buffer.Length + read > MaxTotalBytes) return PolicyPackageVerdict.Refused("package larger than the size limit");
			buffer.Write(chunk, 0, read);
		}

		buffer.Position = 0;
		try
		{
			return Inspect(buffer, ct);
		}
		catch (RefusedException refused)
		{
			return PolicyPackageVerdict.Refused(refused.Message);
		}
		catch (InvalidDataException)
		{
			return PolicyPackageVerdict.Refused("not a readable ZIP package");
		}
		catch (NotSupportedException)
		{
			return PolicyPackageVerdict.Refused("an unsupported ZIP feature");
		}
		catch (XmlException)
		{
			return PolicyPackageVerdict.Refused("a part is not well-formed XML or has a DTD");
		}
	}

	private static PolicyPackageVerdict Inspect(Stream stream, CancellationToken ct)
	{
		using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
		var entries = zip.Entries;
		if (entries.Count > MaxEntries) return PolicyPackageVerdict.Refused("too many entries");

		var budget = new Budget();
		var package = new PackageFacts();

		// First the content types, so every other entry is known to be XML (or not) before it is read.
		var contentTypes = entries.FirstOrDefault(e => string.Equals(e.FullName, ContentTypesEntry, StringComparison.OrdinalIgnoreCase));
		if (contentTypes is null) return PolicyPackageVerdict.Refused("no [Content_Types].xml");
		ReadEntry(contentTypes, budget, package, isXml: true, ct);

		foreach (var entry in entries)
		{
			if (ReferenceEquals(entry, contentTypes)) continue;
			ct.ThrowIfCancellationRequested();
			package.Names.Add(entry.FullName);
			ReadEntry(entry, budget, package, IsXml(entry.FullName, package), ct);
		}

		return Verdict(package);
	}

	private static PolicyPackageVerdict Verdict(PackageFacts package)
	{
		if (package.Overrides.Values.Concat(package.Defaults.Values)
			.Any(type => RefusedContentTypeMarks.Any(mark => type.Contains(mark, StringComparison.OrdinalIgnoreCase))))
			return PolicyPackageVerdict.Refused("a macro, ActiveX or OLE part");

		foreach (var relationship in package.Relationships)
		{
			var type = LastSegment(relationship.Type);
			if (RefusedRelationshipTypes.Contains(type))
				return PolicyPackageVerdict.Refused("a refused relationship type");
			if (string.Equals(relationship.TargetMode, "External", StringComparison.OrdinalIgnoreCase)
				&& !string.Equals(type, HyperlinkType, StringComparison.OrdinalIgnoreCase))
				return PolicyPackageVerdict.Refused("an external relationship that is not a hyperlink");
		}

		// The main document part: the package's officeDocument relationship, present, with the exact Word content type.
		var main = package.Relationships.FirstOrDefault(r =>
			string.Equals(r.Source, PackageRelationshipsEntry, StringComparison.OrdinalIgnoreCase)
			&& string.Equals(LastSegment(r.Type), OfficeDocumentType, StringComparison.OrdinalIgnoreCase)
			&& !string.Equals(r.TargetMode, "External", StringComparison.OrdinalIgnoreCase));
		if (main?.Target is not { Length: > 0 } target) return PolicyPackageVerdict.Refused("no main document part");

		var entryName = target.TrimStart('/');
		if (!package.Names.Contains(entryName)) return PolicyPackageVerdict.Refused("no main document part");
		if (!string.Equals(ContentTypeOf(entryName, package), MainDocumentContentType, StringComparison.Ordinal))
			return PolicyPackageVerdict.Refused("the main part is not a Word document");

		return PolicyPackageVerdict.Accepted;
	}

	/// <summary>Reads the whole entry, counting its real bytes; XML entries go through the limited reader.</summary>
	private static void ReadEntry(ZipArchiveEntry entry, Budget budget, PackageFacts package, bool isXml, CancellationToken ct)
	{
		using var raw = entry.Open();
		using var counted = new CountingStream(raw, budget);
		if (isXml) ReadXml(counted, entry.FullName, package, ct);

		// Whatever the XML reader left (and every byte of a binary part) is still counted.
		var sink = new byte[81920];
		while (counted.Read(sink, 0, sink.Length) > 0) ct.ThrowIfCancellationRequested();
	}

	private static void ReadXml(Stream content, string name, PackageFacts package, CancellationToken ct)
	{
		var settings = new XmlReaderSettings
		{
			DtdProcessing = DtdProcessing.Prohibit,
			XmlResolver = null,
			IgnoreComments = true,
			IgnoreProcessingInstructions = true,
			IgnoreWhitespace = true,
			CloseInput = false
		};

		var isContentTypes = string.Equals(name, ContentTypesEntry, StringComparison.OrdinalIgnoreCase);
		var isRelationships = name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase);
		using var reader = XmlReader.Create(content, settings);
		while (reader.Read())
		{
			if (reader.NodeType != XmlNodeType.Element) continue;
			if (reader.Depth > MaxDepth) throw new RefusedException("XML nested too deeply");
			ct.ThrowIfCancellationRequested();

			if (isContentTypes)
			{
				var type = reader.GetAttribute("ContentType") ?? string.Empty;
				if (reader.LocalName == "Override" && reader.GetAttribute("PartName") is { } part)
					package.Overrides[part.TrimStart('/')] = type;
				else if (reader.LocalName == "Default" && reader.GetAttribute("Extension") is { } extension)
					package.Defaults[extension.TrimStart('.')] = type;
			}
			else if (isRelationships && reader.LocalName == "Relationship")
			{
				package.Relationships.Add(new Relationship(name, reader.GetAttribute("Type") ?? string.Empty,
					reader.GetAttribute("Target"), reader.GetAttribute("TargetMode")));
			}
		}
	}

	/// <summary>An entry is read as XML when its name says so or its declared content type is XML (any name).</summary>
	private static bool IsXml(string name, PackageFacts package)
	{
		if (name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".rels", StringComparison.OrdinalIgnoreCase))
			return true;
		var type = ContentTypeOf(name, package);
		return type is not null && (type.EndsWith("+xml", StringComparison.OrdinalIgnoreCase)
			|| type.EndsWith("/xml", StringComparison.OrdinalIgnoreCase));
	}

	private static string? ContentTypeOf(string entryName, PackageFacts package)
	{
		if (package.Overrides.TryGetValue(entryName, out var type)) return type;
		var dot = entryName.LastIndexOf('.');
		var slash = entryName.LastIndexOf('/');
		return dot > slash && package.Defaults.TryGetValue(entryName[(dot + 1)..], out type) ? type : null;
	}

	private static string LastSegment(string type) => type[(type.LastIndexOf('/') + 1)..];

	private sealed record Relationship(string Source, string Type, string? Target, string? TargetMode);

	private sealed class PackageFacts
	{
		public HashSet<string> Names { get; } = new(StringComparer.OrdinalIgnoreCase);
		public Dictionary<string, string> Overrides { get; } = new(StringComparer.OrdinalIgnoreCase);
		public Dictionary<string, string> Defaults { get; } = new(StringComparer.OrdinalIgnoreCase);
		public List<Relationship> Relationships { get; } = [];
	}

	/// <summary>The real decompressed bytes read so far, over every entry.</summary>
	private sealed class Budget
	{
		public long Total { get; set; }
	}

	private sealed class RefusedException(string reason) : Exception(reason);

	/// <summary>Counts what is actually decompressed and stops the read the moment a limit is passed.</summary>
	private sealed class CountingStream(Stream inner, Budget budget) : Stream
	{
		private long _entry;

		public override int Read(byte[] buffer, int offset, int count)
		{
			var n = inner.Read(buffer, offset, count);
			_entry += n;
			budget.Total += n;
			if (_entry > MaxEntryBytes) throw new RefusedException("an entry larger than the size limit");
			if (budget.Total > MaxTotalBytes) throw new RefusedException("content larger than the size limit");
			return n;
		}

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => _entry; set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
	}
}
