using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;
using AppValidationException = CAS.SystemTemplate.Application.Common.Exceptions.ValidationException;

namespace CAS.SystemTemplate.Web.Server.Filters;

/// <summary>Validates every action argument that has a registered validator, so no
/// controller or service needs to ask.</summary>
public sealed class ValidationFilter(IServiceProvider provider) : IAsyncActionFilter
{
	public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
	{
		foreach (var argument in context.ActionArguments.Values)
		{
			if (argument is null) continue;

			var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
			if (provider.GetService(validatorType) is not IValidator validator) continue;

			var contextType = typeof(ValidationContext<>).MakeGenericType(argument.GetType());
			var validationContext = (IValidationContext)Activator.CreateInstance(contextType, argument)!;

			var result = await validator.ValidateAsync(validationContext, context.HttpContext.RequestAborted);

			if (!result.IsValid)
				throw new AppValidationException(result.ToDictionary());
		}

		await next();
	}
}
