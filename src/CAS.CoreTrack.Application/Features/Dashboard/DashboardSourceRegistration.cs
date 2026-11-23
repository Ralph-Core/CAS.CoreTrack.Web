using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CAS.CoreTrack.Application.Features.Dashboard;

/// <summary>
/// Finds every module's Home sources, so a module plan adds one class per source and edits
/// neither <see cref="HomeService"/> nor any DependencyInjection file. Application scans itself
/// (sources in <c>Features/&lt;Module&gt;</c>) and Infrastructure scans itself (a source that needs
/// something only Infrastructure has).
/// </summary>
public static class DashboardSourceRegistration
{
	private static readonly Type[] Contracts =
		[typeof(IAwaitingSignatureSource), typeof(IRecentActivitySource), typeof(IHomeTileSource)];

	/// <summary>
	/// Registers each concrete (non-abstract, non-generic-definition) implementation of
	/// <see cref="IAwaitingSignatureSource"/>, <see cref="IRecentActivitySource"/> and
	/// <see cref="IHomeTileSource"/> in
	/// <paramref name="assembly"/> as scoped (the sources read the scoped unit of work), resolved
	/// as <c>IEnumerable&lt;T&gt;</c>. Idempotent: scanning an assembly twice adds nothing.
	/// </summary>
	public static IServiceCollection AddDashboardSources(this IServiceCollection services, Assembly assembly)
	{
		var implementations = assembly.GetTypes()
			.Where(t => t is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false });

		foreach (var implementation in implementations)
			foreach (var contract in Contracts.Where(c => c.IsAssignableFrom(implementation)))
				services.TryAddEnumerable(ServiceDescriptor.Scoped(contract, implementation));

		return services;
	}
}
