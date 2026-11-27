using System.Reflection;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>
/// The controller's contract: the permission of each action (the strings the client uses), HR-only callers refused
/// every action by <c>[HasPermission]</c> (decision #2 = D2: HR holds no pip permission, 403), no-store on record
/// reads and the PDF, the routes, and the request size limits for rich text.
/// </summary>
public sealed class PipEndpointTests
{
	private static MethodInfo Action(string name) => typeof(PipsController).GetMethod(name)!;

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData()
			.SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	private static IEnumerable<MethodInfo> Actions() =>
		typeof(PipsController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	private static string? Template<T>(string action) where T : HttpMethodAttribute =>
		Action(action).GetCustomAttribute<T>()!.Template;

	[Theory]
	[InlineData(nameof(PipsController.GetTable), "pip.view")]
	[InlineData(nameof(PipsController.GetDashboardSummary), "pip.view")]
	[InlineData(nameof(PipsController.GetMine), "pip.view")]
	[InlineData(nameof(PipsController.GetById), "pip.view")]
	[InlineData(nameof(PipsController.GetForm), "pip.view")]
	[InlineData(nameof(PipsController.DownloadPdf), "pip.view")]
	[InlineData(nameof(PipsController.GetDepartments), "pip.view")]
	[InlineData(nameof(PipsController.GetBusinessUnits), "pip.view")]
	[InlineData(nameof(PipsController.GetEmployees), "pip.view")]
	[InlineData(nameof(PipsController.GetManagers), "pip.create")]
	[InlineData(nameof(PipsController.Create), "pip.create")]
	[InlineData(nameof(PipsController.Update), "pip.edit")]
	[InlineData(nameof(PipsController.Delete), "pip.delete")]
	[InlineData(nameof(PipsController.Acknowledge), "pip.acknowledge")]
	[InlineData(nameof(PipsController.AddCheckIn), "pip.edit")]
	[InlineData(nameof(PipsController.UpdateCheckIn), "pip.edit")]
	[InlineData(nameof(PipsController.AcknowledgeCheckIn), "pip.acknowledge")]
	[InlineData(nameof(PipsController.DeleteCheckIn), "pip.delete")]
	public void Each_action_carries_its_permission(string action, string permission) =>
		Assert.Equal(permission, PermissionOf(Action(action)));

	[Fact]
	public void BR_ACC_001_every_action_needs_a_pip_permission_so_an_hr_only_caller_gets_403()
	{
		// HR_PERSONNEL holds no pip.* permission (decision #2 = D2), so every action answers 403 to an HR-only caller.
		var actions = Actions().ToList();
		Assert.Equal(18, actions.Count);
		Assert.All(actions, a => Assert.StartsWith("pip.", PermissionOf(a)));
	}

	[Theory]
	[InlineData(nameof(PipsController.GetById))]
	[InlineData(nameof(PipsController.GetMine))]
	[InlineData(nameof(PipsController.GetTable))]
	[InlineData(nameof(PipsController.GetDashboardSummary))]
	[InlineData(nameof(PipsController.DownloadPdf))]
	public void SEC_L1_record_reads_and_the_pdf_are_no_store(string action) =>
		Assert.NotNull(Action(action).GetCustomAttribute<NoStoreAttribute>());

	[Theory]
	[InlineData(nameof(PipsController.Create), PipsController.PipRequestLimit)]
	[InlineData(nameof(PipsController.Update), PipsController.PipRequestLimit)]
	[InlineData(nameof(PipsController.AddCheckIn), PipsController.CheckInRequestLimit)]
	[InlineData(nameof(PipsController.UpdateCheckIn), PipsController.CheckInRequestLimit)]
	[InlineData(nameof(PipsController.Acknowledge), 1_000_000L)]         // SEC Info I2
	[InlineData(nameof(PipsController.AcknowledgeCheckIn), 1_000_000L)]  // SEC Info I2
	public void BR_PIP_002_and_003_rich_text_requests_carry_their_size_limit(string action, long limit) =>
		Assert.Equal(limit, ((IRequestSizeLimitMetadata)Action(action).GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);

	[Fact]
	public void The_routes_are_under_api_pips()
	{
		Assert.Equal("api/pips", typeof(PipsController).GetCustomAttribute<RouteAttribute>()!.Template);
		Assert.Equal("form", Template<HttpGetAttribute>(nameof(PipsController.GetForm)));
		Assert.Equal("{id:int}/pdf", Template<HttpGetAttribute>(nameof(PipsController.DownloadPdf)));
		Assert.Equal("{id:int}/acknowledge", Template<HttpPostAttribute>(nameof(PipsController.Acknowledge)));
		Assert.Equal("{id:int}/check-ins", Template<HttpPostAttribute>(nameof(PipsController.AddCheckIn)));
		Assert.Equal("{id:int}/check-ins/{checkInId:int}", Template<HttpPutAttribute>(nameof(PipsController.UpdateCheckIn)));
		Assert.Equal("{id:int}/check-ins/{checkInId:int}/acknowledge", Template<HttpPostAttribute>(nameof(PipsController.AcknowledgeCheckIn)));
		Assert.Equal("{id:int}/check-ins/{checkInId:int}", Template<HttpDeleteAttribute>(nameof(PipsController.DeleteCheckIn)));
		Assert.Equal("dropdowns/managers", Template<HttpGetAttribute>(nameof(PipsController.GetManagers)));
	}
}
