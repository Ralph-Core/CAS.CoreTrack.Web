using FluentValidation;

namespace CAS.CoreTrack.Application.Features.SavedSignatures;

public sealed class CreateSavedSignatureRequestValidator : AbstractValidator<CreateSavedSignatureRequest>
{
	public CreateSavedSignatureRequestValidator()
	{
		RuleFor(x => x.Signature).NotEmpty().WithMessage("Draw your signature first.");
		RuleFor(x => x.Signature)
			.Must(SignatureImage.IsValidFormat)
			.WithMessage("The signature could not be read. Clear it and sign again.")
			.When(x => !string.IsNullOrWhiteSpace(x.Signature));
		RuleFor(x => x.Signature).MaximumLength(SignatureImage.MaxLength)
			.WithMessage("The signature is too large. Clear it and sign again.");
	}
}
