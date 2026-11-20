using System.Security.Cryptography;
using System.Text.RegularExpressions;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Hosting;

namespace CAS.CoreTrack.Infrastructure.Files;

/// <summary>
/// <see cref="IFileStore"/> on the local disk under <c>Files:Root</c>. Resolving it validates the root
/// (set, absolute, not under the web root or the content root's wwwroot) and throws
/// <see cref="InvalidOperationException"/> otherwise, so a misconfigured host fails on first use with a
/// clear message rather than serving uploads publicly.
/// </summary>
public sealed partial class LocalFileStore : IFileStore, IFileReader
{
	private const string ErrorKey = "file";

	// \z, not $: $ also matches before a trailing newline.
	[GeneratedRegex(@"^[0-9a-f]{32}\.[a-z0-9]{1,5}\z", RegexOptions.CultureInvariant)]
	private static partial Regex StoredNamePattern();

	[GeneratedRegex(@"^[a-z0-9]{1,5}\z", RegexOptions.CultureInvariant)]
	private static partial Regex ExtensionPattern();

	private readonly IConfiguration _configuration;
	private readonly IFileTypePolicySource _policySource;
	private readonly string _root;

	public LocalFileStore(IConfiguration configuration, IHostEnvironment environment, IFileTypePolicySource policySource)
	{
		_configuration = configuration;
		_policySource = policySource;
		_root = ResolveRoot(configuration["Files:Root"], environment);
	}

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

	public async Task<StoredFile> SaveAsync(Stream content, FilePurpose purpose, string originalName, CancellationToken ct = default)
	{
		ArgumentNullException.ThrowIfNull(content);
		var extension = LastExtension(originalName);
		var (allowed, typeMax) = await ResolveAllowedAsync(purpose, extension, ct);
		if (!allowed)
			throw Refuse(await DescribeAllowedAsync(purpose, ct));

		// The purpose limit (configured or default) is the ceiling; a per-type value can only lower it.
		var max = ConfiguredMax(purpose) ?? FilePurposes.DefaultMaxBytes(purpose);
		if (typeMax is { } perType) max = Math.Min(max, perType);

		var folder = PurposeFolder(purpose);
		Directory.CreateDirectory(folder);
		var storedName = Guid.NewGuid().ToString("N") + "." + extension;
		var path = Path.Combine(folder, storedName);
		// Written under a name Open can never match; renamed only after every check passes.
		var partPath = path + ".part";

		var completed = false;
		try
		{
			long size = 0;
			using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			var buffer = new byte[FileContentCheck.HeadLength];
			var headChecked = false;

			await using (var target = new FileStream(partPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
				81920, FileOptions.Asynchronous))
			{
			while (true)
			{
				// Fill the buffer (the first block must hold the whole head), then count and write.
				var read = 0;
				while (read < buffer.Length)
				{
					var n = await content.ReadAsync(buffer.AsMemory(read), ct);
					if (n == 0) break;
					read += n;
				}
				if (read == 0) break;

				if (!headChecked)
				{
					if (!FileContentCheck.Matches(extension, buffer.AsSpan(0, read)))
						throw Refuse("The file content does not match its file type.");
					headChecked = true;
				}

				size += read;
				if (size > max)
					throw Refuse($"The file is too large. The limit is {FormatSize(max)}.");

				sha.AppendData(buffer, 0, read);
				await target.WriteAsync(buffer.AsMemory(0, read), ct);
				if (read < buffer.Length) break; // short fill means end of stream
			}

			if (size == 0) throw Refuse("The file is empty.");

			await target.FlushAsync(ct);
			}

			// No overwrite: a final file that somehow exists is never replaced (and never deleted by us).
			File.Move(partPath, path, overwrite: false);
			completed = true;
			return new StoredFile(storedName, size, Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant(),
				FileContentCheck.ContentTypeFor(extension));
		}
		finally
		{
			// Only the .part file is ever cleaned up here, on every failure including cancellation.
			if (!completed)
				TryDelete(partPath);
		}
	}

	public Task<Stream> OpenReadAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default)
	{
		var path = SafePath(storedFileName, purpose);
		if (!File.Exists(path)) throw NotFoundException.For("File", "requested");
		Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
			FileOptions.Asynchronous | FileOptions.SequentialScan);
		return Task.FromResult(stream);
	}

	public Task PurgeAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default)
	{
		var path = SafePath(storedFileName, purpose);
		TryDelete(path);
		return Task.CompletedTask;
	}

	/// <summary>Pattern check BEFORE any join, then a containment check on the resolved path.</summary>
	private string SafePath(string storedFileName, FilePurpose purpose)
	{
		if (storedFileName is null || !StoredNamePattern().IsMatch(storedFileName))
			throw NotFoundException.For("File", "requested");

		var folder = PurposeFolder(purpose);
		var full = Path.GetFullPath(Path.Combine(folder, storedFileName));
		if (!string.Equals(Path.GetDirectoryName(full), folder, StringComparison.OrdinalIgnoreCase))
			throw NotFoundException.For("File", "requested");
		return full;
	}

	private string PurposeFolder(FilePurpose purpose) =>
		Path.GetFullPath(Path.Combine(_root, FilePurposes.Folder(purpose)));

	private static void TryDelete(string path)
	{
		try { File.Delete(path); }
		catch (IOException) { /* best effort; the file is unreferenced either way */ }
		catch (UnauthorizedAccessException) { }
	}

	/// <summary>The text after the last dot of the last path segment, lowercased; empty when there is none.</summary>
	private static string LastExtension(string? originalName)
	{
		if (string.IsNullOrWhiteSpace(originalName)) return "";
		var segment = originalName[(originalName.LastIndexOfAny(['/', '\\']) + 1)..];
		var dot = segment.LastIndexOf('.');
		if (dot < 0) return "";
		var ext = segment[(dot + 1)..].ToLowerInvariant();
		return ExtensionPattern().IsMatch(ext) ? ext : "";
	}

	private async Task<(bool Allowed, long? MaxBytes)> ResolveAllowedAsync(FilePurpose purpose, string extension, CancellationToken ct)
	{
		if (extension.Length == 0) return (false, null);
		// An extension we cannot verify by content is never accepted, whatever the allow-list says.
		if (!FileContentCheck.IsSupported(extension)) return (false, null);

		if (purpose != FilePurpose.FileManager)
			return (FilePurposes.Extensions(purpose).Contains(extension), null);

		var type = (await _policySource.GetFileManagerTypesAsync(ct))
			.FirstOrDefault(t => string.Equals(t.Extension, extension, StringComparison.OrdinalIgnoreCase));
		return type is null ? (false, null) : (true, type.MaxBytes);
	}

	private async Task<string> DescribeAllowedAsync(FilePurpose purpose, CancellationToken ct)
	{
		var list = purpose == FilePurpose.FileManager
			? (await _policySource.GetFileManagerTypesAsync(ct)).Select(t => t.Extension.ToLowerInvariant())
				.Where(FileContentCheck.IsSupported).ToArray()
			: FilePurposes.Extensions(purpose).Order().ToArray();
		return list.Length == 0
			? "This type of file is not accepted here."
			: "This file type is not allowed. Allowed: " + string.Join(", ", list) + ".";
	}

	private long? ConfiguredMax(FilePurpose purpose) =>
		long.TryParse(_configuration[$"Files:Purposes:{purpose}:MaxBytes"], out var v) && v > 0 ? v : null;

	private static string FormatSize(long bytes) =>
		bytes % (1024 * 1024) == 0 ? $"{bytes / (1024 * 1024)} MB" : $"{bytes} bytes";

	private static ValidationException Refuse(string message) =>
		new(new Dictionary<string, string[]> { [ErrorKey] = [message] });
}
