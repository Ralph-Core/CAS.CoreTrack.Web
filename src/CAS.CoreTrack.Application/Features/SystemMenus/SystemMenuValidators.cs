using FluentValidation;

namespace CAS.CoreTrack.Application.Features.SystemMenus;

public sealed class CreateSystemMenuRequestValidator : AbstractValidator<CreateSystemMenuRequest>
{
	public CreateSystemMenuRequestValidator()
	{
		// Lengths from app.SystemMenus (App_Schema.sql 3.1).
		RuleFor(x => x.MenuName).NotEmpty().MaximumLength(100);
		RuleFor(x => x.MenuPath).NotEmpty().MaximumLength(200);
		RuleFor(x => x.MenuIcon).MaximumLength(100);
		RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0).When(x => x.DisplayOrder.HasValue);
		RuleFor(x => x.UserAccessTypeIds).NotEmpty().WithMessage("Select at least one access type.");
		RuleForEach(x => x.UserAccessTypeIds).GreaterThan(0);
	}
}

public sealed class UpdateSystemMenuRequestValidator : AbstractValidator<UpdateSystemMenuRequest>
{
	public UpdateSystemMenuRequestValidator()
	{
		RuleFor(x => x.MenuName).NotEmpty().MaximumLength(100);
		RuleFor(x => x.MenuPath).NotEmpty().MaximumLength(200);
		RuleFor(x => x.MenuIcon).MaximumLength(100);
		RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0).When(x => x.DisplayOrder.HasValue);
		RuleFor(x => x.UserAccessTypeIds).NotEmpty().WithMessage("Select at least one access type.");
		RuleForEach(x => x.UserAccessTypeIds).GreaterThan(0);
	}
}
