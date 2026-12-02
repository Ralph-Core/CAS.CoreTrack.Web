using System.Reflection;
using CAS.CoreTrack.Web.Server.Authorization;
using CAS.CoreTrack.Web.Server.Controllers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>BR-OVR-006: every setup action carries its ovrsettings.* permission (the strings the client uses); none is a read-during-preview action.</summary>
public sealed class OvrSettingsEndpointTests
{
	private static IEnumerable<MethodInfo> Actions() =>
		typeof(OvrSettingsController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
			.Where(m => m.GetCustomAttributes<HttpMethodAttribute>().Any());

	private static string? PermissionOf(MethodInfo action) =>
		action.GetCustomAttributesData().SingleOrDefault(a => a.AttributeType == typeof(HasPermissionAttribute))?
			.ConstructorArguments.Single().Value as string;

	[Fact]
	public void BR_OVR_006_every_action_carries_the_ovrsettings_permission_of_its_verb()
	{
		Assert.Equal(26, Actions().Count()); // 4 lists x 5 + 2 maps x 3

		foreach (var action in Actions())
		{
			var verb = action.GetCustomAttributes<HttpMethodAttribute>().Single().HttpMethods.Single();
			var expected = verb switch
			{
				"GET" => "ovrsettings.view",
				"POST" => "ovrsettings.create",
				"PUT" => "ovrsettings.edit",
				"DELETE" => "ovrsettings.delete",
				_ => throw new InvalidOperationException(verb)
			};
			Assert.True(PermissionOf(action) == expected, $"{action.Name}: expected {expected}, found {PermissionOf(action)}");
		}
	}

	[Fact]
	public void BR_OVR_006_no_setup_action_is_allowed_during_a_role_preview()
	{
		// ADR 0007: a preview is read-only; the middleware refuses every non-read request that is not opted out.
		Assert.All(Actions(), a => Assert.Empty(a.GetCustomAttributes<ReadDuringPreviewAttribute>()));
	}

	[Fact]
	public void The_controller_is_routed_under_api_ovr_settings()
	{
		Assert.Equal("api/ovr-settings", typeof(OvrSettingsController).GetCustomAttribute<RouteAttribute>()!.Template);
	}
}
