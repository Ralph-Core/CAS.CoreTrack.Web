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
/// every write, over every controller in Web.Server, so a new controller cannot drift.
/// </summary>
public sealed class PreviewEndpointMetadataTests
{
	private static readonly string[] WriteNamePrefixes =
		["Create", "Update", "Delete", "Toggle", "Activate", "Deactivate", "Sign", "Upload"];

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

	[Fact]
	public void Preview_NoWriteNamedAction_IsReadDuringPreview()
	{
		var wrong = Actions()
			.Where(a => Marked(a) && WriteNamePrefixes.Any(p => a.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
			.Select(Name).ToList();

		Assert.Empty(wrong);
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
}
