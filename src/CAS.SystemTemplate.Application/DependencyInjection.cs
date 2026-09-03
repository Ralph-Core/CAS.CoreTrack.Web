using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CAS.SystemTemplate.Application;

public static class DependencyInjection
{
	public static IServiceCollection AddApplication(this IServiceCollection services)
	{
		var assembly = Assembly.GetExecutingAssembly();

		services.AddValidatorsFromAssembly(assembly);

		// Every I*Service in Features/ is registered by convention, so adding a module
		// never means editing this file.
		var serviceTypes = assembly.GetTypes()
			.Where(t => t is { IsClass: true, IsAbstract: false }
			            && t.Namespace?.StartsWith("CAS.SystemTemplate.Application.Features") == true
			            && t.Name.EndsWith("Service"));

		foreach (var implementation in serviceTypes)
		{
			var contract = implementation.GetInterfaces()
				.FirstOrDefault(i => i.Name == $"I{implementation.Name}");
			if (contract is not null)
				services.AddScoped(contract, implementation);
		}

		return services;
	}
}
