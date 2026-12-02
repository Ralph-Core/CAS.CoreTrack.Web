using FluentValidation;

namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>Column sizes of the ovr setup tables (ovr_tables.sql).</summary>
public static class OvrSetupLimits
{
	public const int CodeLength = 300;
	public const int NameLength = 300;
	public const int SanctionDescriptionLength = 500;
}

internal static class OvrSetupRules
{
	// BR-OVR-006: the code is required (trimmed before it is stored; uniqueness is the service's, it needs the DB).
	public static IRuleBuilderOptions<T, string> Code<T>(this IRuleBuilder<T, string> rule) =>
		rule.Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Code is required.")
			.Must(v => (v ?? string.Empty).Trim().Length <= OvrSetupLimits.CodeLength)
			.WithMessage($"Code must be at most {OvrSetupLimits.CodeLength} characters.");

	public static IRuleBuilderOptions<T, string> Name<T>(this IRuleBuilder<T, string> rule) =>
		rule.Must(v => !string.IsNullOrWhiteSpace(v)).WithMessage("Name is required.")
			.Must(v => (v ?? string.Empty).Trim().Length <= OvrSetupLimits.NameLength)
			.WithMessage($"Name must be at most {OvrSetupLimits.NameLength} characters.");

	public static IRuleBuilderOptions<T, int?> Order<T>(this IRuleBuilder<T, int?> rule) =>
		rule.Must(v => v is null or >= 0).WithMessage("Display order cannot be negative.");
}

public sealed class CreateOvrViolationTypeRequestValidator : AbstractValidator<CreateOvrViolationTypeRequest>
{
	public CreateOvrViolationTypeRequestValidator()
	{
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class UpdateOvrViolationTypeRequestValidator : AbstractValidator<UpdateOvrViolationTypeRequest>
{
	public UpdateOvrViolationTypeRequestValidator()
	{
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class CreateOvrOffenseLevelRequestValidator : AbstractValidator<CreateOvrOffenseLevelRequest>
{
	public CreateOvrOffenseLevelRequestValidator()
	{
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class UpdateOvrOffenseLevelRequestValidator : AbstractValidator<UpdateOvrOffenseLevelRequest>
{
	public UpdateOvrOffenseLevelRequestValidator()
	{
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class CreateOvrSanctionTypeRequestValidator : AbstractValidator<CreateOvrSanctionTypeRequest>
{
	public CreateOvrSanctionTypeRequestValidator()
	{
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.Description).MaximumLength(OvrSetupLimits.SanctionDescriptionLength);
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class UpdateOvrSanctionTypeRequestValidator : AbstractValidator<UpdateOvrSanctionTypeRequest>
{
	public UpdateOvrSanctionTypeRequestValidator()
	{
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.Description).MaximumLength(OvrSetupLimits.SanctionDescriptionLength);
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class CreateOvrOffenseItemRequestValidator : AbstractValidator<CreateOvrOffenseItemRequest>
{
	public CreateOvrOffenseItemRequestValidator()
	{
		RuleFor(x => x.OffenseLevelId).GreaterThan(0);
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class UpdateOvrOffenseItemRequestValidator : AbstractValidator<UpdateOvrOffenseItemRequest>
{
	public UpdateOvrOffenseItemRequestValidator()
	{
		RuleFor(x => x.OffenseLevelId).GreaterThan(0);
		RuleFor(x => x.Code).Code();
		RuleFor(x => x.Name).Name();
		RuleFor(x => x.DisplayOrder).Order();
	}
}

public sealed class CreateOvrLevelMapRequestValidator : AbstractValidator<CreateOvrLevelMapRequest>
{
	public CreateOvrLevelMapRequestValidator()
	{
		RuleFor(x => x.ViolationTypeId).GreaterThan(0);
		RuleFor(x => x.OffenseLevelId).GreaterThan(0);
	}
}

public sealed class CreateOvrSanctionMapRequestValidator : AbstractValidator<CreateOvrSanctionMapRequest>
{
	public CreateOvrSanctionMapRequestValidator()
	{
		RuleFor(x => x.ViolationTypeId).GreaterThan(0);
		RuleFor(x => x.OffenseLevelId).GreaterThan(0);
		RuleFor(x => x.SanctionTypeId).GreaterThan(0);
	}
}
