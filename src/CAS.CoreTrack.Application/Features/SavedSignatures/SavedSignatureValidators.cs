using CAS.CoreTrack.Application.Common.Records;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.SavedSignatures;

public sealed class CreateSavedSignatureRequestValidator : AbstractValidator<CreateSavedSignatureRequest>
{
	public CreateSavedSignatureRequestValidator()
	{
		RuleFor(x => x.Signature)
			.Custom((value, context) =>
			{
				var message = SignatureImage.Validate(value);
				if (message is not null) context.AddFailure(message);
			});
	}
}
