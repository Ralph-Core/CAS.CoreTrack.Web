using CAS.CoreTrack.Application.Features.SavedSignatures;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Application.Tests.Documents;
using CAS.CoreTrack.Infrastructure.Documents.Pdf;
using SignatureRules = CAS.CoreTrack.Application.Common.Records.SignatureImage;
using PdfSignature = CAS.CoreTrack.Infrastructure.Documents.Pdf.SignatureImage;

namespace CAS.CoreTrack.Application.Tests.Records;

/// <summary>
/// SEC H1 (signature image bomb). <see cref="SignatureRules.Validate"/> guards create, acknowledge and saved
/// signatures; the PDF decoder applies the same PNG header check to stored rows (migrated rows never passed
/// the validator). Both read the size from the PNG header, before anything decodes the pixels.
/// </summary>
public sealed class SignatureImageTests
{
	static SignatureImageTests() =>
		QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

	private static readonly byte[] OnePixel = Convert.FromBase64String(TestPngs.DataUrl[TestPngs.Prefix.Length..]);

	/// <summary>
	/// A decoder stand-in that records whether it ran. It never decodes what it is given (it returns a 1x1
	/// image), so a test that hands it the bomb cannot take the test host down when the guard is missing.
	/// </summary>
	private sealed class RecordingLoader
	{
		public int Calls { get; private set; }

		public QuestPDF.Infrastructure.Image Load(byte[] bytes)
		{
			Calls++;
			return QuestPDF.Infrastructure.Image.FromBinaryData(OnePixel);
		}
	}

	// ---- Validate ----

	[Fact]
	public void D5_SecH1_a_40000_by_40000_png_is_refused_and_it_is_the_size_not_the_length_that_stops_it()
	{
		Assert.True(TestPngs.Bomb.Length <= SignatureRules.MaxLength, $"bomb is {TestPngs.Bomb.Length} characters");

		Assert.Equal(SignatureRules.TooLargeMessage, SignatureRules.Validate(TestPngs.Bomb));
	}

	[Fact]
	public void D5_SecH1_another_format_behind_the_png_prefix_is_unreadable()
	{
		Assert.Equal(SignatureRules.UnreadableMessage, SignatureRules.Validate(TestPngs.JpegBehindPngPrefix));
		Assert.Equal(SignatureRules.UnreadableMessage, SignatureRules.Validate(TestPngs.WebpBehindPngPrefix));
		Assert.Equal(SignatureRules.UnreadableMessage, SignatureRules.Validate(TestPngs.SignatureWithoutIhdr));
		Assert.Equal(SignatureRules.UnreadableMessage, SignatureRules.Validate(TestPngs.Prefix + "iVBORw0KGgo=")); // signature only
		Assert.Equal(SignatureRules.UnreadableMessage, SignatureRules.Validate(TestPngs.Prefix + "!!!not base64!!!"));
	}

	[Fact]
	public void D5_SecH1_a_normal_signature_passes() => Assert.Null(SignatureRules.Validate(TestPngs.DataUrl));

	[Theory]
	[InlineData(SignatureRules.MaxWidth, SignatureRules.MaxHeight, true)]
	[InlineData(1, 1, true)]
	[InlineData(SignatureRules.MaxWidth + 1, SignatureRules.MaxHeight, false)]
	[InlineData(SignatureRules.MaxWidth, SignatureRules.MaxHeight + 1, false)]
	public void D5_SecH1_the_size_cap_is_2000_by_1000_inclusive(int width, int height, bool accepted)
	{
		var result = SignatureRules.Validate(TestPngs.ToDataUrl(TestPngs.Header(width, height)));

		Assert.Equal(accepted ? null : SignatureRules.TooLargeMessage, result);
		Assert.Equal((2000, 1000), (SignatureRules.MaxWidth, SignatureRules.MaxHeight));
	}

	[Fact]
	public void D5_SecH1_the_length_cap_is_500000_characters()
	{
		Assert.Equal(500_000, SignatureRules.MaxLength);
		Assert.Equal(SignatureRules.TooLargeMessage,
			SignatureRules.Validate(TestPngs.Prefix + new string('A', SignatureRules.MaxLength)));
	}

	[Fact]
	public void D5_SecH1_saved_and_scorecard_signatures_use_the_same_check()
	{
		Assert.False(new CreateSavedSignatureRequestValidator().Validate(new CreateSavedSignatureRequest(TestPngs.Bomb)).IsValid);
		Assert.False(new CreateSavedSignatureRequestValidator()
			.Validate(new CreateSavedSignatureRequest(TestPngs.JpegBehindPngPrefix)).IsValid);
		Assert.False(new AcknowledgeScorecardRequestValidator()
			.Validate(new AcknowledgeScorecardRequest { AgentComments = "Noted", Signature = TestPngs.Bomb }).IsValid);
		Assert.False(new AcknowledgeScorecardRequestValidator()
			.Validate(new AcknowledgeScorecardRequest { AgentComments = "Noted", Signature = TestPngs.WebpBehindPngPrefix }).IsValid);
	}

	// ---- the PDF decoder ----

	[Fact]
	public void D5_SecH1_pdf_decoder_blanks_the_bomb_without_decoding_it()
	{
		var loader = new RecordingLoader();

		Assert.Null(PdfSignature.Decode(TestPngs.Bomb, loader.Load));
		Assert.Equal(0, loader.Calls);
	}

	[Fact]
	public void D5_SecH1_pdf_decoder_blanks_other_formats_without_decoding_them()
	{
		var loader = new RecordingLoader();

		Assert.Null(PdfSignature.Decode(TestPngs.JpegBehindPngPrefix, loader.Load));
		Assert.Null(PdfSignature.Decode(TestPngs.WebpBehindPngPrefix, loader.Load));
		Assert.Null(PdfSignature.Decode(TestPngs.ToDataUrl(TestPngs.Header(SignatureRules.MaxWidth + 1, 1)), loader.Load));
		Assert.Equal(0, loader.Calls);
	}

	[Fact]
	public void D5_SecH1_pdf_decoder_still_draws_a_normal_signature()
	{
		var loader = new RecordingLoader();

		using var image = PdfSignature.Decode(TestPngs.DataUrl, loader.Load);

		Assert.NotNull(image);
		Assert.Equal(1, loader.Calls);
	}

	[Fact]
	public async Task D5_SecH1_a_pdf_with_a_bomb_signature_renders_with_a_blank_line()
	{
		var detail = QuestPdfRendererTests.Detail(supervisorSignature: TestPngs.Bomb, employeeSignature: TestPngs.Bomb);

		var bytes = await new QuestPdfRenderer().RenderAsync(ScorecardDocumentService.PdfTemplate, detail);

		Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);
	}
}
