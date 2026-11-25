using System.Reflection;
using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.Access;

/// <summary>
/// The preview write block opens only for actions marked <see cref="ReadDuringPreviewAttribute"/>.
/// These keep the marker where reads travel as POST (DataTable <c>POST .../table</c>) and away from
/// every write, over every controller in Web.Server, so a new controller cannot drift. The rule is a
/// whitelist on the route template (<c>table</c> or <c>.../table</c>), not a list of write-like names.
/// </summary>
public sealed class PreviewEndpointMetadataTests
{
	private static IEnumerable<MethodInfo> Actions() =>
		typeof(ApiControllerBase).Assembly.GetTypes()
			.Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
			.SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	private static bool Marked(MethodInfo action) => action.GetCustomAttribute<ReadDuringPreviewAttribute>() is not null;

	private static string Name(MethodInfo action) => $"{action.DeclaringType!.Name}.{action.Name}";

	[Fact]
	public void Preview_TheScanFindsTheSystemConfigurationTableActions()
	{
		// Guards the scan itself (SystemMenus, UserAccess, UserAccessTypes each have one): if it found nothing, the rules below would pass vacuously.
		var tables = Actions().Where(a => a.GetCustomAttributes<HttpPostAttribute>().Any(p => p.Template == "table")).ToList();
		Assert.True(tables.Count >= 3, string.Join(", ", tables.Select(Name)));
	}

	[Fact]
	public void Preview_EveryPostTableAction_IsReadDuringPreview()
	{
		var missing = Actions()
			.Where(a => a.GetCustomAttributes<HttpPostAttribute>().Any(p => p.Template == "table") && !Marked(a))
			.Select(Name).ToList();

		Assert.Empty(missing);
	}

	/// <summary>A DataTable read: the route template is <c>table</c> or ends in <c>/table</c>.</summary>
	private static bool IsTableRoute(string? template) =>
		template is not null
		&& (template.Equals("table", StringComparison.OrdinalIgnoreCase)
			|| template.EndsWith("/table", StringComparison.OrdinalIgnoreCase));

	/// <summary>
	/// The marked actions the rule refuses. A WHITELIST: [ReadDuringPreview] is allowed only on an
	/// action whose every route template is a table route, whatever the action is called.
	/// </summary>
	private static List<string> Violations(IEnumerable<MethodInfo> actions) =>
		actions.Where(a => Marked(a)
				&& !a.GetCustomAttributes<HttpMethodAttribute>().All(h => IsTableRoute(h.Template)))
			.Select(Name).ToList();

	[Fact]
	public void Preview_ReadDuringPreview_OnlyOnTableRoutes()
	{
		Assert.Empty(Violations(Actions()));
	}

	/// <summary>Decoys, not controllers (private, no ControllerBase): only the rule above reads them.</summary>
	private sealed class Decoys
	{
		[HttpPost("table"), ReadDuringPreview] public void Table() { }
		[HttpPost("archive/table"), ReadDuringPreview] public void ArchiveTable() { }
		[HttpPost("recalculate"), ReadDuringPreview] public void Recalculate() { }
		[HttpPost("{id:int}/acknowledge"), ReadDuringPreview] public void Acknowledge() { }
		[HttpPost("tables"), ReadDuringPreview] public void Tables() { }
		[HttpPost, ReadDuringPreview] public void Search() { }
	}

	[Fact]
	public void Preview_RuleIsAWhitelist_AnyNonTableRouteIsRefused_WhateverItsName()
	{
		var decoys = typeof(Decoys).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);

		Assert.Equal(
			[$"{nameof(Decoys)}.{nameof(Decoys.Acknowledge)}", $"{nameof(Decoys)}.{nameof(Decoys.Recalculate)}",
			 $"{nameof(Decoys)}.{nameof(Decoys.Search)}", $"{nameof(Decoys)}.{nameof(Decoys.Tables)}"],
			Violations(decoys).Order());
	}

	[Fact]
	public void Preview_NoPutPatchOrDeleteAction_IsReadDuringPreview()
	{
		var wrong = Actions()
			.Where(a => Marked(a) && a.GetCustomAttributes<HttpMethodAttribute>()
				.SelectMany(h => h.HttpMethods)
				.Any(m => m is not ("POST" or "GET" or "HEAD" or "OPTIONS")))
			.Select(Name).ToList();

		Assert.Empty(wrong);
	}

	[Fact]
	public void Preview_ReadDuringPreview_IsMethodLevelOnly()
	{
		var usage = typeof(ReadDuringPreviewAttribute).GetCustomAttribute<AttributeUsageAttribute>()!;
		Assert.Equal(AttributeTargets.Method, usage.ValidOn);

		var onControllers = typeof(ApiControllerBase).Assembly.GetTypes()
			.Where(t => t.GetCustomAttribute<ReadDuringPreviewAttribute>(inherit: true) is not null);
		Assert.Empty(onControllers);
	}
}

/// <summary>
/// A preview must never widen reads: in every record-scope policy, ADMIN's reach covers the reach of
/// each previewable type. Runs over every <see cref="ScopePolicy"/> <see cref="ScopePolicies"/> exposes,
/// so a later policy that gives AGENT or HR_PERSONNEL a reach ADMIN lacks fails here.
/// </summary>
public sealed class PreviewScopePolicyTests
{
	public static TheoryData<string> Policies()
	{
		var data = new TheoryData<string>();
		foreach (var name in PolicyMembers().Select(m => m.Name)) data.Add(name);
		return data;
	}

	private static IEnumerable<(string Name, ScopePolicy Policy)> PolicyMembers()
	{
		const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
		var fields = typeof(ScopePolicies).GetFields(flags)
			.Where(f => f.FieldType == typeof(ScopePolicy))
			.Select(f => (f.Name, (ScopePolicy)f.GetValue(null)!));
		var properties = typeof(ScopePolicies).GetProperties(flags)
			.Where(p => p.PropertyType == typeof(ScopePolicy))
			.Select(p => (p.Name, (ScopePolicy)p.GetValue(null)!));
		return fields.Concat(properties);
	}

	/// <summary>
	/// Every subject <paramref name="other"/> reaches, <paramref name="admin"/> reaches too. Self is
	/// visible to every caller whatever the reach (BR-ACC-002), so Own and None are covered by any
	/// reach; TeamAndSubTeam covers Team; otherwise only All or an equal reach covers.
	/// </summary>
	private static bool Covers(RecordReach admin, RecordReach other) =>
		admin == RecordReach.All
		|| other is RecordReach.None or RecordReach.Own
		|| admin == other
		|| (admin == RecordReach.TeamAndSubTeam && other == RecordReach.Team);

	[Fact]
	public void Preview_TheScanFindsThePolicies()
	{
		Assert.Contains(PolicyMembers(), p => p.Name == nameof(ScopePolicies.EmployeeRecord));
	}

	[Theory]
	[MemberData(nameof(Policies))]
	public void ADR0006_Preview_AdminReachCoversEveryPreviewableTypesReach(string policyName)
	{
		var policy = PolicyMembers().Single(p => p.Name == policyName).Policy;
		var admin = policy.ReachOf(AccessTypeCodes.Admin);

		foreach (var code in AccessPreview.PreviewableCodes)
			Assert.True(Covers(admin, policy.ReachOf(code)),
				$"{policyName}: ADMIN reach {admin} does not cover {code} reach {policy.ReachOf(code)}.");
	}

	/// <summary>
	/// A department limit only narrows, so a previewable type may carry one ADMIN lacks (HR in
	/// Performance Evaluation, BR-PEV-011); ADMIN carrying one the previewable type lacks would widen.
	/// </summary>
	[Theory]
	[MemberData(nameof(Policies))]
	public void ADR0006_Preview_AdminDepartmentLimit_IsNoNarrowerThanAnyPreviewableTypes(string policyName)
	{
		var policy = PolicyMembers().Single(p => p.Name == policyName).Policy;
		if (policy.DepartmentLimitOf(AccessTypeCodes.Admin) is not { } adminLimit) return;

		foreach (var code in AccessPreview.PreviewableCodes)
			Assert.True(policy.ReachOf(code) is RecordReach.None or RecordReach.Own || policy.DepartmentLimitOf(code) == adminLimit,
				$"{policyName}: ADMIN is limited to {adminLimit} but {code} is not.");
	}

	[Fact]
	public void Preview_TheScanFindsThePerformanceEvaluationPolicy() =>
		Assert.Contains(PolicyMembers(), p => p.Name == nameof(ScopePolicies.PerformanceEvaluation));
}
