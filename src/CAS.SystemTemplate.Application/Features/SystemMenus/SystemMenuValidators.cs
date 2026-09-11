using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.SystemMenus;

public sealed class CreateSystemMenuRequestValidator : AbstractValidator<CreateSystemMenuRequest>
{
	public CreateSystemMenuRequestValidator()
	{
		RuleFor(x => x.UserAccessTypeId).GreaterThan(0);
		RuleFor(x => x.MenuName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuPath).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuIcon).MaximumLength(50);
		RuleFor(x => x.OrderBy).GreaterThanOrEqualTo(0).When(x => x.OrderBy.HasValue);
	}
}

public sealed class UpdateSystemMenuRequestValidator : AbstractValidator<UpdateSystemMenuRequest>
{
	public UpdateSystemMenuRequestValidator()
	{
		RuleFor(x => x.UserAccessTypeId).GreaterThan(0);
		RuleFor(x => x.MenuName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuPath).NotEmpty().MaximumLength(50);
		RuleFor(x => x.MenuIcon).MaximumLength(50);
		RuleFor(x => x.OrderBy).GreaterThanOrEqualTo(0).When(x => x.OrderBy.HasValue);
	}
}
