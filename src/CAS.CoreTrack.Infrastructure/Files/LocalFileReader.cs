using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace CAS.CoreTrack.Infrastructure.Files;

/// <summary>
/// <see cref="IFileReader"/> on the local disk under <c>Files:Root</c>. A class of its own (security
/// audit L4): the <see cref="IFileStore"/> every uploading service holds is a different object, so it
/// cannot be cast to a reader and used to skip the record scope check. Only <c>RecordFileReader</c>
/// takes <see cref="IFileReader"/> (a reflection test over Application, Infrastructure and Web.Server
/// enforces it).
/// </summary>
public sealed class LocalFileReader : IFileReader
{
	private readonly LocalFileRoot _root;

	public LocalFileReader(IConfiguration configuration, IHostEnvironment environment) =>
		_root = new LocalFileRoot(configuration, environment);

	public Task<Stream> OpenReadAsync(string storedFileName, FilePurpose purpose, CancellationToken ct = default)
	{
		var path = _root.SafePath(storedFileName, purpose);
		if (!File.Exists(path)) throw NotFoundException.For("File", "requested");
		Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920,
			FileOptions.Asynchronous | FileOptions.SequentialScan);
		return Task.FromResult(stream);
	}
}
