using System.Reflection;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using CAS.CoreTrack.Web.Server.Filters;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>
/// The controller's contract: the permission of each action (the strings the client uses), HR-only callers refused
/// every action by <c>[HasPermission]</c> (decision #2 = D2: HR holds no ovr permission, 403), no-store on record reads
/// and the PDF, the routes, and the request size limits.
/// </summary>
public sealed class OvrEndpointTests
{
	private static MethodInfo Action(string name) => typeof(ViolationReportsController).GetMethod(name)!;

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData()
			.SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	private static IEnumerable<MethodInfo> Actions() =>
		typeof(ViolationReportsController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	private static string? Template<T>(string action) where T : HttpMethodAttribute =>
		Action(action).GetCustomAttribute<T>()!.Template;

	[Theory]
	[InlineData(nameof(ViolationReportsController.GetTable), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetDashboardSummary), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetMine), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetById), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetCascade), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.DownloadPdf), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetDepartments), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetBusinessUnits), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetEmployees), "ovr.view")]
	[InlineData(nameof(ViolationReportsController.GetEmployeePlacement), "ovr.create")]
	[InlineData(nameof(ViolationReportsController.GetTeamLeads), "ovr.create")]
	[InlineData(nameof(ViolationReportsController.Create), "ovr.create")]
	[InlineData(nameof(ViolationReportsController.Update), "ovr.edit")]
	[InlineData(nameof(ViolationReportsController.Delete), "ovr.delete")]
	[InlineData(nameof(ViolationReportsController.Acknowledge), "ovr.acknowledge")]
	[InlineData(nameof(ViolationReportsController.SupervisorSign), "ovr.edit")] // ruling R12
	public void Each_action_carries_its_permission(string action, string permission) =>
		Assert.Equal(permission, PermissionOf(Action(action)));

	[Fact]
	public void BR_ACC_001_every_action_needs_an_ovr_permission_so_an_hr_only_caller_gets_403()
	{
		var actions = Actions().ToList();
		Assert.Equal(16, actions.Count);
		Assert.All(actions, a => Assert.StartsWith("ovr.", PermissionOf(a)));
	}

	[Theory]
	[InlineData(nameof(ViolationReportsController.GetById))]
	[InlineData(nameof(ViolationReportsController.GetMine))]
	[InlineData(nameof(ViolationReportsController.GetTable))]
	[InlineData(nameof(ViolationReportsController.GetDashboardSummary))]
	[InlineData(nameof(ViolationReportsController.GetEmployeePlacement))]
	[InlineData(nameof(ViolationReportsController.DownloadPdf))]
	public void Record_reads_and_the_pdf_are_no_store(string action) =>
		Assert.NotNull(Action(action).GetCustomAttribute<NoStoreAttribute>());

	[Theory]
	[InlineData(nameof(ViolationReportsController.Create), 50_000_000L)]
	[InlineData(nameof(ViolationReportsController.Update), 50_000_000L)]
	[InlineData(nameof(ViolationReportsController.Acknowledge), 16_000_000L)]
	[InlineData(nameof(ViolationReportsController.SupervisorSign), 1_000_000L)]
	public void BR_OVR_003_and_004_requests_carry_their_size_limit(string action, long limit) =>
		Assert.Equal(limit, ((IRequestSizeLimitMetadata)Action(action).GetCustomAttribute<RequestSizeLimitAttribute>()!).MaxRequestBodySize);

	[Fact]
	public void The_routes_are_under_api_violation_reports()
	{
		Assert.Equal("api/violation-reports", typeof(ViolationReportsController).GetCustomAttribute<RouteAttribute>()!.Template);
		Assert.Equal("table", Template<HttpPostAttribute>(nameof(ViolationReportsController.GetTable)));
		Assert.Equal("mine", Template<HttpGetAttribute>(nameof(ViolationReportsController.GetMine)));
		Assert.Equal("cascade", Template<HttpGetAttribute>(nameof(ViolationReportsController.GetCascade)));
		Assert.Equal("{id:int}/pdf", Template<HttpGetAttribute>(nameof(ViolationReportsController.DownloadPdf)));
		Assert.Equal("{id:int}/acknowledge", Template<HttpPostAttribute>(nameof(ViolationReportsController.Acknowledge)));
		Assert.Equal("{id:int}/supervisor-sign", Template<HttpPostAttribute>(nameof(ViolationReportsController.SupervisorSign)));
		Assert.Equal("employees/{employeeId:int}/placement", Template<HttpGetAttribute>(nameof(ViolationReportsController.GetEmployeePlacement)));
		Assert.Equal("dropdowns/team-leads", Template<HttpGetAttribute>(nameof(ViolationReportsController.GetTeamLeads)));
	}

	[Fact]
	public void The_permission_constants_are_the_grant_strings() =>
		Assert.Equal(["ovr.view", "ovr.create", "ovr.edit", "ovr.delete", "ovr.acknowledge"],
			new[] { OvrPermissions.View, OvrPermissions.Create, OvrPermissions.Edit, OvrPermissions.Delete, OvrPermissions.Acknowledge });

	[Fact]
	public void BR_OVR_004_acknowledge_and_supervisor_sign_validators_need_a_signature_and_the_acknowledge_its_comment_and_version()
	{
		var ack = new AcknowledgeOvrRequestValidator().Validate(new AcknowledgeOvrRequest());
		Assert.Contains(ack.Errors, e => e.PropertyName == nameof(AcknowledgeOvrRequest.EmployeeCommentsCommitments)
			&& e.ErrorMessage == OvrMessages.EmployeeCommentsRequired);
		Assert.Contains(ack.Errors, e => e.PropertyName == nameof(AcknowledgeOvrRequest.Signature));
		Assert.Contains(ack.Errors, e => e.PropertyName == nameof(AcknowledgeOvrRequest.Version));
		Assert.True(new AcknowledgeOvrRequestValidator().Validate(new AcknowledgeOvrRequest
		{
			EmployeeCommentsCommitments = "<p>OK</p>", Signature = Records.TestPngs.DataUrl, Version = new DateTime(2026, 12, 3)
		}).IsValid);

		Assert.False(new SupervisorSignOvrRequestValidator().Validate(new SupervisorSignOvrRequest()).IsValid);
		Assert.True(new SupervisorSignOvrRequestValidator().Validate(new SupervisorSignOvrRequest { Signature = Records.TestPngs.DataUrl }).IsValid);
		// BR-OVR-003: the create's supervisor signature is optional.
		Assert.DoesNotContain(new CreateOvrRequestValidator().Validate(new CreateOvrRequest { EmployeeId = 10, TeamLeadIds = [2] }).Errors,
			e => e.PropertyName == nameof(CreateOvrRequest.SupervisorSignature));
	}
}
