using FluentValidation;

namespace CAS.CoreTrack.Application.Features.UserAccessTypes;

public sealed class CreateUserAccessTypeRequestValidator : AbstractValidator<CreateUserAccessTypeRequest>
{
	public CreateUserAccessTypeRequestValidator()
	{
		// Same shape as the seeded codes (ADMIN, TEAM_LEAD, ...); case is normalised by the service.
		RuleFor(x => x.AccessTypeCode).NotEmpty().MaximumLength(50)
			.Matches(@"^\s*[A-Za-z][A-Za-z0-9_]*\s*$")
			.WithMessage("Access type code may contain only letters, digits and underscores, starting with a letter.");
		RuleFor(x => x.AccessTypeName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0).When(x => x.DisplayOrder.HasValue);
	}
}

public sealed class UpdateUserAccessTypeRequestValidator : AbstractValidator<UpdateUserAccessTypeRequest>
{
	public UpdateUserAccessTypeRequestValidator()
	{
		RuleFor(x => x.AccessTypeName).NotEmpty().MaximumLength(50);
		RuleFor(x => x.DisplayOrder).GreaterThanOrEqualTo(0).When(x => x.DisplayOrder.HasValue);
	}
}
