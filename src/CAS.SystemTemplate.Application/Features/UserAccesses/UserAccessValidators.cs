using FluentValidation;

namespace CAS.SystemTemplate.Application.Features.UserAccesses;

public sealed class CreateUserAccessRequestValidator : AbstractValidator<CreateUserAccessRequest>
{
	public CreateUserAccessRequestValidator()
	{
		RuleFor(x => x.UserId).GreaterThan(0);
		RuleFor(x => x.UserAccessId).GreaterThan(0);
	}
}

public sealed class UpdateUserAccessRequestValidator : AbstractValidator<UpdateUserAccessRequest>
{
	public UpdateUserAccessRequestValidator()
	{
		RuleFor(x => x.UserAccessId).GreaterThan(0);
	}
}
