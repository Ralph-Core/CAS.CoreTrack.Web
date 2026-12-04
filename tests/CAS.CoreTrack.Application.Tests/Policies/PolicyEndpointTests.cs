using System.Reflection;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.Policies;

/// <summary>
/// The controller's contract: the permission of each action (the strings the client uses), HR-only callers refused by
/// <c>[HasPermission]</c> everywhere (D2: HR holds no policy permission, 403), no-store on record reads and the files,
/// the routes, and the request size limits.
/// </summary>
public sealed class PolicyEndpointTests
{
	private static MethodInfo Action(string name) => typeof(PoliciesController).GetMethod(name)!;

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData()
			.SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	private static IEnumerable<MethodInfo> Actions() =>
		typeof(PoliciesController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	private static string? Template<T>(string action) where T : HttpMethodAttribute =>
		Action(action).GetCustomAttribute<T>()!.Template;

	[Theory]
	[InlineData(nameof(PoliciesController.GetTable), "policy.view")]
	[InlineData(nameof(PoliciesController.GetSummary), "policy.view")]
	[InlineData(nameof(PoliciesController.GetMine), "policy.acknowledge")]
	[InlineData(nameof(PoliciesController.GetById), "policy.acknowledge")]
	[InlineData(nameof(PoliciesController.Acknowledge), "policy.acknowledge")]
	[InlineData(nameof(PoliciesController.GetManagementRoles), "policy.create")]
	[InlineData(nameof(PoliciesController.Create), "policy.create")]
	[InlineData(nameof(PoliciesController.GetDepartments), "policy.create")]
	[InlineData(nameof(PoliciesController.GetBusinessUnits), "policy.create")]
	[InlineData(nameof(PoliciesController.GetEmployees), "policy.create")]
	[InlineData(nameof(PoliciesController.AddEmployees), "policy.edit")]
	[InlineData(nameof(PoliciesController.SignManagement), "policy.sign")]
	[InlineData(nameof(PoliciesController.SignCopy), "policy.sign")]
	[InlineData(nameof(PoliciesController.Delete), "policy.delete")]
	public void Each_action_carries_its_permission(string action, string permission) =>
		Assert.Equal(permission, PermissionOf(Action(action)));

	[Theory]
	[InlineData(nameof(PoliciesController.Preview))]
	[InlineData(nameof(PoliciesController.Download))]
	public void R7_files_accept_a_manager_or_an_assignee(string action)
	{
		var any = Action(action).GetCustomAttribute<HasAnyPermissionAttribute>()!;
		Assert.Equal(["policy.view", "policy.acknowledge"], any.Permissions);
		Assert.Null(PermissionOf(Action(action)));
	}

	[Fact]
	public void BR_ACC_001_every_action_needs_a_policy_permission_so_an_hr_only_caller_gets_403()
	{
		var actions = Actions().ToList();
		Assert.Equal(16, actions.Count);
		Assert.All(actions, a =>
		{
			var codes = PermissionOf(a) is { } one ? [one] : a.GetCustomAttribute<HasAnyPermissionAttribute>()!.Permissions;
			Assert.All(codes, code => Assert.StartsWith("policy.", code));
		});
	}

	[Theory]
	[InlineData(nameof(PoliciesController.GetTable))]
	[InlineData(nameof(PoliciesController.GetSummary))]
	[InlineData(nameof(PoliciesController.GetMine))]
	[InlineData(nameof(PoliciesController.GetById))]
	[InlineData(nameof(PoliciesController.Preview))]
	[InlineData(nameof(PoliciesController.Download))]
	public void SEC_L1_record_reads_and_files_are_no_store(string action) =>
		Assert.NotNull(Action(action).GetCustomAttribute<NoStoreAttribute>());

	[Theory]
	[InlineData(nameof(PoliciesController.Create), 11_000_000L)]                // one 10 MB .docx + fields, below IIS 30 MB
	[InlineData(nameof(PoliciesController.SignManagement), 1_000_000L)]
	[InlineData(nameof(PoliciesController.SignCopy), 1_000_000L)]
	[InlineData(nameof(PoliciesController.Acknowledge), 1_000_000L)]
	[InlineData(nameof(PoliciesController.AddEmployees), 100_000L)]
	public void Requests_carry_their_size_limit(string action, long limit) =>
		Assert.Equal(limit, ((IRequestSizeLimitMetadata)Action(action).GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);

	[Fact]
	public void The_routes_are_under_api_policies()
	{
		Assert.Equal("api/policies", typeof(PoliciesController).GetCustomAttribute<RouteAttribute>()!.Template);
		Assert.Equal("table", Template<HttpPostAttribute>(nameof(PoliciesController.GetTable)));
		Assert.Equal("{id:int}/summary", Template<HttpGetAttribute>(nameof(PoliciesController.GetSummary)));
		Assert.Null(Template<HttpPostAttribute>(nameof(PoliciesController.Create)));
		Assert.Equal("{id:int}/employees", Template<HttpPostAttribute>(nameof(PoliciesController.AddEmployees)));
		Assert.Equal("{id:int}/management-signatures", Template<HttpPostAttribute>(nameof(PoliciesController.SignManagement)));
		Assert.Equal("{id:int}/employees/{employeeId:int}/copy-signature", Template<HttpPostAttribute>(nameof(PoliciesController.SignCopy)));
		Assert.Equal("mine", Template<HttpGetAttribute>(nameof(PoliciesController.GetMine)));
		Assert.Equal("{id:int}", Template<HttpGetAttribute>(nameof(PoliciesController.GetById)));
		Assert.Equal("{id:int}/acknowledge", Template<HttpPostAttribute>(nameof(PoliciesController.Acknowledge)));
		Assert.Equal("{id:int}/preview", Template<HttpGetAttribute>(nameof(PoliciesController.Preview)));
		Assert.Equal("{id:int}/download", Template<HttpGetAttribute>(nameof(PoliciesController.Download)));
		Assert.Equal("{id:int}", Template<HttpDeleteAttribute>(nameof(PoliciesController.Delete)));
		Assert.Equal("management-roles", Template<HttpGetAttribute>(nameof(PoliciesController.GetManagementRoles)));
	}
}
