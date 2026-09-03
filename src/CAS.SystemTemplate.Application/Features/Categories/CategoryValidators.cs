using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.Categories;

public sealed class CreateCategoryRequestValidator : AbstractValidator<CreateCategoryRequest>
{
	public CreateCategoryRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.Description).MaximumLength(500);
	}
}

public sealed class UpdateCategoryRequestValidator : AbstractValidator<UpdateCategoryRequest>
{
	public UpdateCategoryRequestValidator()
	{
		RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
		RuleFor(x => x.Description).MaximumLength(500);
	}
}
