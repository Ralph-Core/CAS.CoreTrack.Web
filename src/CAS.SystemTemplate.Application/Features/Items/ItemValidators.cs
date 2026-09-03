using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.Items;

public sealed class CreateItemRequestValidator : AbstractValidator<CreateItemRequest>
{
	public CreateItemRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Description).MaximumLength(1000);
		RuleFor(x => x.CategoryId).GreaterThan(0);
		RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Status).IsInEnum();
	}
}

public sealed class UpdateItemRequestValidator : AbstractValidator<UpdateItemRequest>
{
	public UpdateItemRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
		RuleFor(x => x.Description).MaximumLength(1000);
		RuleFor(x => x.CategoryId).GreaterThan(0);
		RuleFor(x => x.UnitPrice).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0);
		RuleFor(x => x.Status).IsInEnum();
	}
}
