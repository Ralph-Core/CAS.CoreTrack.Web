using System.Text.RegularExpressions;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CAS.CoreTrack.Infrastructure.Files;

/// <summary>
/// The path rules <see cref="LocalFileStore"/> (writes) and <see cref="LocalFileReader"/> (reads) share:
/// the validated <c>Files:Root</c>, the purpose folders and the stored-name check. Internal, and not
/// registered in DI: each of the two classes builds its own, so neither can be reached from the other.
/// </summary>
internal sealed partial class LocalFileRoot
{
	// \z, not $: $ also matches before a trailing newline.
	[GeneratedRegex(@"^[0-9a-f]{32}\.[a-z0-9]{1,5}\z", RegexOptions.CultureInvariant)]
	private static partial Regex StoredNamePattern();

	private readonly string _root;

	/// <summary>
	/// Validates the root (set, absolute, not under the web root or the content root's wwwroot) and
	/// throws <see cref="InvalidOperationException"/> otherwise, so a misconfigured host fails on first
	/// use with a clear message rather than serving uploads publicly.
	/// </summary>
	public LocalFileRoot(IConfiguration configuration, IHostEnvironment environment) =>
		_root = ResolveRoot(configuration["Files:Root"], environment);

	private static string ResolveRoot(string? configured, IHostEnvironment environment)
	{
		if (string.IsNullOrWhiteSpace(configured))
			throw new InvalidOperationException("Files:Root is not configured. Set an absolute folder outside the web root.");
		// Fully qualified refuses "C:files" and "\files"; the device prefixes skip normalisation, so refuse them too.
		if (!Path.IsPathFullyQualified(configured) || configured.Trim().Length != configured.Length
		    || configured.StartsWith(@"\\?\", StringComparison.Ordinal) || configured.StartsWith(@"\\.\", StringComparison.Ordinal)
		    || configured.StartsWith("//?/", StringComparison.Ordinal) || configured.StartsWith("//./", StringComparison.Ordinal))
			throw new InvalidOperationException("Files:Root must be a fully qualified absolute path (no drive-relative, root-relative or \\\\?\\ device path).");

		var root = Path.GetFullPath(configured);

		var publicRoots = new List<string>();
		if (!string.IsNullOrWhiteSpace(environment.ContentRootPath))
			publicRoots.Add(Path.Combine(Path.GetFullPath(environment.ContentRootPath), "wwwroot"));
		if (environment is IWebHostEnvironment { WebRootPath: { Length: > 0 } webRoot })
			publicRoots.Add(Path.GetFullPath(webRoot));

		foreach (var publicRoot in publicRoots)
			if (IsSameOrUnder(root, publicRoot))
				throw new InvalidOperationException("Files:Root must be outside the web root (wwwroot); uploads there would be served publicly.");

		return root;
	}

	private static bool IsSameOrUnder(string path, string parent)
	{
		var p = Path.TrimEndingDirectorySeparator(path);
		var d = Path.TrimEndingDirectorySeparator(parent);
		return p.Equals(d, StringComparison.OrdinalIgnoreCase)
		       || p.StartsWith(d + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
		       || p.StartsWith(d + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
	}

	public string PurposeFolder(FilePurpose purpose) =>
		Path.GetFullPath(Path.Combine(_root, FilePurposes.Folder(purpose)));

	/// <summary>Pattern check BEFORE any join, then a containment check on the resolved path.</summary>
	public string SafePath(string storedFileName, FilePurpose purpose)
	{
		if (storedFileName is null || !StoredNamePattern().IsMatch(storedFileName))
			throw NotFoundException.For("File", "requested");

		var folder = PurposeFolder(purpose);
		var full = Path.GetFullPath(Path.Combine(folder, storedFileName));
		if (!string.Equals(Path.GetDirectoryName(full), folder, StringComparison.OrdinalIgnoreCase))
			throw NotFoundException.For("File", "requested");
		return full;
	}

	public static void TryDelete(string path)
	{
		try { File.Delete(path); }
		catch (IOException) { /* best effort; the file is unreferenced either way */ }
		catch (UnauthorizedAccessException) { }
	}
}
