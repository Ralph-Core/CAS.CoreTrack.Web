using System.Reflection;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>
/// The controller's contract: one <c>filemanager.*</c> permission per action (BR-FMG-001: a caller without it is 403;
/// HR and everyone else hold none), no-store on listings and files, the routes and the request size limits.
/// </summary>
public sealed class FileManagerEndpointTests
{
	private static MethodInfo Action(string name) => typeof(FileManagerController).GetMethod(name)!;

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData()
			.SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	private static IEnumerable<MethodInfo> Actions() =>
		typeof(FileManagerController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	private static (string Verb, string? Template) Route(string action)
	{
		var attribute = Action(action).GetCustomAttribute<HttpMethodAttribute>()!;
		return (attribute.HttpMethods.Single(), attribute.Template);
	}

	[Theory]
	[InlineData(nameof(FileManagerController.GetTree), "filemanager.view", "GET", "folders/tree")]
	[InlineData(nameof(FileManagerController.GetRoot), "filemanager.view", "GET", "folders/root")]
	[InlineData(nameof(FileManagerController.GetFolder), "filemanager.view", "GET", "folders/{id:int}")]
	[InlineData(nameof(FileManagerController.GetAllowedTypes), "filemanager.view", "GET", "allowed-types")]
	[InlineData(nameof(FileManagerController.ViewFile), "filemanager.view", "GET", "files/{id:int}/view")]
	[InlineData(nameof(FileManagerController.Download), "filemanager.view", "GET", "files/{id:int}/download")]
	[InlineData(nameof(FileManagerController.GetTrash), "filemanager.view", "GET", "trash")]
	[InlineData(nameof(FileManagerController.CreateFolder), "filemanager.create", "POST", "folders")]
	[InlineData(nameof(FileManagerController.Upload), "filemanager.create", "POST", "files")]
	[InlineData(nameof(FileManagerController.RenameFolder), "filemanager.edit", "PUT", "folders/{id:int}/rename")]
	[InlineData(nameof(FileManagerController.MoveFolder), "filemanager.edit", "PUT", "folders/{id:int}/move")]
	[InlineData(nameof(FileManagerController.RenameFile), "filemanager.edit", "PUT", "files/{id:int}/rename")]
	[InlineData(nameof(FileManagerController.MoveFile), "filemanager.edit", "PUT", "files/{id:int}/move")]
	[InlineData(nameof(FileManagerController.RestoreFolder), "filemanager.edit", "POST", "trash/folders/{id:int}/restore")]
	[InlineData(nameof(FileManagerController.RestoreFile), "filemanager.edit", "POST", "trash/files/{id:int}/restore")]
	[InlineData(nameof(FileManagerController.DeleteFolder), "filemanager.delete", "DELETE", "folders/{id:int}")]
	[InlineData(nameof(FileManagerController.DeleteFile), "filemanager.delete", "DELETE", "files/{id:int}")]
	[InlineData(nameof(FileManagerController.PurgeFile), "filemanager.delete", "DELETE", "trash/files/{id:int}")]
	[InlineData(nameof(FileManagerController.PurgeFolder), "filemanager.delete", "DELETE", "trash/folders/{id:int}")]
	public void Each_action_carries_its_permission_and_route(string action, string permission, string verb, string template)
	{
		Assert.Equal(permission, PermissionOf(Action(action)));
		Assert.Equal((verb, template), Route(action));
	}

	[Fact]
	public void BR_FMG_001_every_action_needs_a_filemanager_permission()
	{
		Assert.Equal("api/file-manager", typeof(FileManagerController).GetCustomAttribute<RouteAttribute>()!.Template);
		var actions = Actions().ToList();
		Assert.Equal(19, actions.Count);
		Assert.All(actions, a => Assert.StartsWith("filemanager.", PermissionOf(a)));
	}

	[Theory]
	[InlineData(nameof(FileManagerController.GetTree))]
	[InlineData(nameof(FileManagerController.GetRoot))]
	[InlineData(nameof(FileManagerController.GetFolder))]
	[InlineData(nameof(FileManagerController.GetTrash))]
	[InlineData(nameof(FileManagerController.GetAllowedTypes))] // final fix wave (Task 4 M5)
	[InlineData(nameof(FileManagerController.ViewFile))]
	[InlineData(nameof(FileManagerController.Download))]
	public void Listings_and_files_are_no_store(string action) =>
		Assert.NotNull(Action(action).GetCustomAttribute<NoStoreAttribute>());

	[Fact]
	public void Upload_carries_its_size_limit_five_files_of_10_MB_above_IIS_default()
	{
		var limit = ((IRequestSizeLimitMetadata)Action(nameof(FileManagerController.Upload)).GetCustomAttribute<RequestSizeLimitAttribute>()!)
			.MaxRequestBodySize;
		Assert.Equal(53_000_000L, limit);
		Assert.True(limit >= 5 * 10L * 1024 * 1024);
		Assert.Equal(53_000_000L, Action(nameof(FileManagerController.Upload)).GetCustomAttribute<RequestFormLimitsAttribute>()!.MultipartBodyLengthLimit);
	}
}
