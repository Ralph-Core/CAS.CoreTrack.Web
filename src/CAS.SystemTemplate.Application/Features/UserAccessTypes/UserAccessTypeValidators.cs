using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.UserAccessTypes;

public sealed class CreateUserAccessTypeRequestValidator : AbstractValidator<CreateUserAccessTypeRequest>
{
	public CreateUserAccessTypeRequestValidator()
	{
		RuleFor(x => x.AccessType).NotEmpty().MaximumLength(50);
	}
}

public sealed class UpdateUserAccessTypeRequestValidator : AbstractValidator<UpdateUserAccessTypeRequest>
{
	public UpdateUserAccessTypeRequestValidator()
	{
		RuleFor(x => x.AccessType).NotEmpty().MaximumLength(50);
	}
}
