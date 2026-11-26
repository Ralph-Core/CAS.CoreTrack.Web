using System.Reflection;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.PerformanceEvaluation;

/// <summary>
/// The controller's contract: the permission of each action (ruling S1), HR-only callers refused every write by
/// <c>[HasPermission]</c> (BR-PEV-011: 403), no-store on record reads and the PDF (SEC L1), and the request size
/// limit on create and update (rich action-plan fields).
/// </summary>
public sealed class EvaluationEndpointTests
{
	private static MethodInfo Action(string name) => typeof(PerformanceEvaluationsController).GetMethod(name)!;

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData()
			.SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	private static IEnumerable<MethodInfo> Actions() =>
		typeof(PerformanceEvaluationsController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	[Theory]
	[InlineData(nameof(PerformanceEvaluationsController.GetTable), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetDashboardSummary), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetMine), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetById), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetTemplate), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.DownloadPdf), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetDepartments), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetBusinessUnits), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetEmployees), "performanceevaluation.view")]
	[InlineData(nameof(PerformanceEvaluationsController.GetSummaryReport), "performanceevaluation.create")]
	[InlineData(nameof(PerformanceEvaluationsController.Create), "performanceevaluation.create")]
	[InlineData(nameof(PerformanceEvaluationsController.Update), "performanceevaluation.edit")]
	[InlineData(nameof(PerformanceEvaluationsController.Delete), "performanceevaluation.delete")]
	[InlineData(nameof(PerformanceEvaluationsController.Acknowledge), "performanceevaluation.acknowledge")]
	[InlineData(nameof(PerformanceEvaluationsController.Email), "performanceevaluation.email")]
	public void S1_each_action_carries_its_permission(string action, string permission) =>
		Assert.Equal(permission, PermissionOf(Action(action)));

	[Fact]
	public void S1_every_action_has_a_performance_evaluation_permission()
	{
		var actions = Actions().ToList();
		Assert.Equal(15, actions.Count);
		Assert.All(actions, a => Assert.StartsWith("performanceevaluation.", PermissionOf(a)));
	}

	[Fact]
	public void BR_PEV_011_hr_write_refused_every_write_needs_more_than_view()
	{
		// HR_PERSONNEL is granted performanceevaluation.view only (decision #2), so an HR-only caller gets 403 on
		// every action that is not a GET or the POST table read.
		var writes = Actions().Where(a => !a.GetCustomAttributes<HttpGetAttribute>().Any()
			&& a.Name != nameof(PerformanceEvaluationsController.GetTable)).ToList();

		Assert.Equal(
			[nameof(PerformanceEvaluationsController.Acknowledge), nameof(PerformanceEvaluationsController.Create),
				nameof(PerformanceEvaluationsController.Delete), nameof(PerformanceEvaluationsController.Email),
				nameof(PerformanceEvaluationsController.Update)],
			writes.Select(a => a.Name).Order());
		Assert.All(writes, a => Assert.NotEqual("performanceevaluation.view", PermissionOf(a)));
	}

	[Theory]
	[InlineData(nameof(PerformanceEvaluationsController.GetById))]
	[InlineData(nameof(PerformanceEvaluationsController.GetMine))]
	[InlineData(nameof(PerformanceEvaluationsController.GetTable))]
	[InlineData(nameof(PerformanceEvaluationsController.GetDashboardSummary))]
	[InlineData(nameof(PerformanceEvaluationsController.DownloadPdf))]
	[InlineData(nameof(PerformanceEvaluationsController.GetSummaryReport))]
	[InlineData(nameof(PerformanceEvaluationsController.GetTemplate))] // with employeeId: the placement department
	public void SEC_L1_record_reads_and_the_pdf_are_no_store(string action) =>
		Assert.NotNull(Action(action).GetCustomAttribute<NoStoreAttribute>());

	[Theory]
	[InlineData(nameof(PerformanceEvaluationsController.Create))]
	[InlineData(nameof(PerformanceEvaluationsController.Update))]
	public void BR_PEV_006_create_and_update_carry_the_request_size_limit(string action) =>
		Assert.Equal(16_000_000, ((IRequestSizeLimitMetadata)Action(action).GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);

	[Fact]
	public void The_routes_are_under_api_performance_evaluations()
	{
		Assert.Equal("api/performance-evaluations", typeof(PerformanceEvaluationsController).GetCustomAttribute<RouteAttribute>()!.Template);
		Assert.Equal("template", Action(nameof(PerformanceEvaluationsController.GetTemplate)).GetCustomAttribute<HttpGetAttribute>()!.Template);
		Assert.Equal("{id:int}/acknowledge", Action(nameof(PerformanceEvaluationsController.Acknowledge)).GetCustomAttribute<HttpPostAttribute>()!.Template);
	}
}
