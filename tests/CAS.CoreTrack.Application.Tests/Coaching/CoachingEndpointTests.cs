using System.Reflection;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.Coaching;

/// <summary>
/// The controller's contract: the permission of each action (the strings the client uses), HR-only callers refused
/// every action by <c>[HasPermission]</c> (decision #2 = D2: HR holds no coaching permission, 403), no-store on record
/// reads and file downloads (SEC L1), and the request size limits for PDFs and rich text.
/// </summary>
public sealed class CoachingEndpointTests
{
	private static MethodInfo Action(string name) => typeof(CoachingController).GetMethod(name)!;

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData()
			.SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	private static IEnumerable<MethodInfo> Actions() =>
		typeof(CoachingController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	[Theory]
	[InlineData(nameof(CoachingController.GetTable), "coaching.view")]
	[InlineData(nameof(CoachingController.GetDashboardSummary), "coaching.view")]
	[InlineData(nameof(CoachingController.GetMine), "coaching.view")]
	[InlineData(nameof(CoachingController.GetById), "coaching.view")]
	[InlineData(nameof(CoachingController.GetForm), "coaching.view")]
	[InlineData(nameof(CoachingController.DownloadAttachment), "coaching.view")]
	[InlineData(nameof(CoachingController.DownloadPdf), "coaching.view")]
	[InlineData(nameof(CoachingController.GetTemplates), "coaching.view")]
	[InlineData(nameof(CoachingController.GetDepartments), "coaching.view")]
	[InlineData(nameof(CoachingController.GetBusinessUnits), "coaching.view")]
	[InlineData(nameof(CoachingController.GetEmployees), "coaching.view")]
	[InlineData(nameof(CoachingController.Create), "coaching.create")]
	[InlineData(nameof(CoachingController.Update), "coaching.edit")]
	[InlineData(nameof(CoachingController.Delete), "coaching.delete")]
	[InlineData(nameof(CoachingController.Acknowledge), "coaching.acknowledge")]
	public void Each_action_carries_its_permission(string action, string permission) =>
		Assert.Equal(permission, PermissionOf(Action(action)));

	[Fact]
	public void BR_ACC_001_every_action_needs_a_coaching_permission_so_an_hr_only_caller_gets_403()
	{
		// HR_PERSONNEL holds no coaching.* permission (decision #2 = D2; the grant sits in the commented block of
		// App_Menus_And_Grants.sql), so every action answers 403 to an HR-only caller.
		var actions = Actions().ToList();
		Assert.Equal(15, actions.Count);
		Assert.All(actions, a => Assert.StartsWith("coaching.", PermissionOf(a)));
	}

	[Theory]
	[InlineData(nameof(CoachingController.GetById))]
	[InlineData(nameof(CoachingController.GetMine))]
	[InlineData(nameof(CoachingController.GetTable))]
	[InlineData(nameof(CoachingController.GetDashboardSummary))]
	[InlineData(nameof(CoachingController.GetForm))] // with employeeId: the placement department
	[InlineData(nameof(CoachingController.DownloadAttachment))]
	[InlineData(nameof(CoachingController.DownloadPdf))]
	public void SEC_L1_record_reads_and_file_downloads_are_no_store(string action) =>
		Assert.NotNull(Action(action).GetCustomAttribute<NoStoreAttribute>());

	[Theory]
	[InlineData(nameof(CoachingController.Create))]
	[InlineData(nameof(CoachingController.Update))]
	public void BR_CCH_003_create_and_update_take_five_pdfs_and_two_rich_fields(string action)
	{
		var method = Action(action);
		Assert.Equal(CoachingController.UploadRequestLimit,
			((IRequestSizeLimitMetadata)method.GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);
		var form = method.GetCustomAttribute<RequestFormLimitsAttribute>()!;
		Assert.Equal(CoachingController.UploadRequestLimit, form.MultipartBodyLengthLimit);
		Assert.Equal(CoachingController.FormValueLimit, form.ValueLengthLimit);
		// 5 x 10 MB of PDFs plus the 16 MB rich-text budget the other modules use.
		Assert.True(CoachingController.UploadRequestLimit >= 5 * 10L * 1024 * 1024 + 16_000_000);
	}

	[Fact]
	public void BR_CCH_004_acknowledge_carries_the_rich_text_size_limit() =>
		Assert.Equal(16_000_000, ((IRequestSizeLimitMetadata)Action(nameof(CoachingController.Acknowledge))
			.GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);

	[Fact]
	public void The_routes_are_under_api_coaching()
	{
		Assert.Equal("api/coaching", typeof(CoachingController).GetCustomAttribute<RouteAttribute>()!.Template);
		Assert.Equal("form", Action(nameof(CoachingController.GetForm)).GetCustomAttribute<HttpGetAttribute>()!.Template);
		Assert.Equal("templates", Action(nameof(CoachingController.GetTemplates)).GetCustomAttribute<HttpGetAttribute>()!.Template);
		Assert.Equal("{id:int}/pdf", Action(nameof(CoachingController.DownloadPdf)).GetCustomAttribute<HttpGetAttribute>()!.Template);
		Assert.Equal("{id:int}/attachments/{attachmentId:int}",
			Action(nameof(CoachingController.DownloadAttachment)).GetCustomAttribute<HttpGetAttribute>()!.Template);
		Assert.Equal("{id:int}/acknowledge", Action(nameof(CoachingController.Acknowledge)).GetCustomAttribute<HttpPostAttribute>()!.Template);
	}
}
