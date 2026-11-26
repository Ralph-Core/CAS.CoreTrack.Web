using CAS.CoreTrack.Application.Common.Files;

namespace CAS.CoreTrack.Web.Server.Extensions;

public static class FormFileExtensions
{
	/// <summary>
	/// The posted files as Application's <see cref="FileUpload"/> (Application never sees <see cref="IFormFile"/>).
	/// Nothing is read here: the service validates and stores each one through <c>IFileStore</c>.
	/// </summary>
	public static IReadOnlyList<FileUpload> AsUploads(this IEnumerable<IFormFile>? files) =>
		files?.Select(f => new FileUpload(f.FileName, f.OpenReadStream)).ToList() ?? [];
}
