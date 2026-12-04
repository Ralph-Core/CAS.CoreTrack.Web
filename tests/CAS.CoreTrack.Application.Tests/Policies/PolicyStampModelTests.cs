using CAS.CoreTrack.Application.Features.Policies;
using static CAS.CoreTrack.Application.Features.Policies.PolicyStampModelBuilder;

namespace CAS.CoreTrack.Application.Tests.Policies;

/// <summary>Ruling R7's fill rules (<see cref="PolicyStampModelBuilder"/>), without a document.</summary>
public sealed class PolicyStampModelTests
{
	private const string Hr = "{HRManagerSignature}";
	private static readonly DateTime At = new(2026, 12, 3, 14, 5, 9);
	private static readonly string[] Known = [ManagementSignature, Hr, "{RetiredSignature}"];

	private static PolicyStampSignature Sig(string name) => new($"data:image/png;base64,{name}", name, At);

	[Fact]
	public void BR_POL_003_each_required_role_fills_its_own_placeholder_and_the_rest_are_blanked()
	{
		var model = Build(Known,
			[new PolicyStampSigner(ManagementSignature, Sig("Mia Cruz")), new PolicyStampSigner(Hr, null)],
			acknowledgement: null, copySignature: null);

		var fill = Assert.Single(model.Fills);
		Assert.Equal((ManagementSignature, "data:image/png;base64,Mia Cruz", "Mia Cruz / December 03, 2026 02:05:09 PM"),
			(fill.Placeholder, fill.SignatureDataUrl, fill.Caption));
		Assert.Equal([EmployeeSignature, Hr, "{RetiredSignature}"], model.Blanks);
	}

	[Fact]
	public void BR_POL_003_the_owners_acknowledgement_fills_employee_signature()
	{
		var model = Build(Known, [], acknowledgement: Sig("Ana Reyes"), copySignature: null);

		Assert.Equal("Ana Reyes / December 03, 2026 02:05:09 PM", model.Fills.Single(f => f.Placeholder == EmployeeSignature).Caption);
		Assert.DoesNotContain(EmployeeSignature, model.Blanks);
	}

	[Fact]
	public void BR_POL_006_a_copy_signature_replaces_the_management_slot()
	{
		var model = Build(Known, [new PolicyStampSigner(ManagementSignature, Sig("Mia Cruz")), new PolicyStampSigner(Hr, Sig("Hal Ng"))],
			acknowledgement: Sig("Ana Reyes"), copySignature: Sig("Lee Tan"));

		var fills = model.Fills.ToDictionary(f => f.Placeholder, f => f.Caption);
		Assert.StartsWith("Lee Tan /", fills[ManagementSignature]);
		Assert.StartsWith("Hal Ng /", fills[Hr]); // other roles keep their own signature
		Assert.StartsWith("Ana Reyes /", fills[EmployeeSignature]);
		Assert.Equal(["{RetiredSignature}"], model.Blanks);
	}

	[Fact]
	public void BR_POL_006_a_copy_signature_fills_the_management_slot_even_when_management_is_not_required()
	{
		var model = Build(Known, [new PolicyStampSigner(Hr, null)], acknowledgement: null, copySignature: Sig("Lee Tan"));

		Assert.Equal([ManagementSignature], model.Fills.Select(f => f.Placeholder));
	}

	[Fact]
	public void BR_POL_003_caption_without_a_name_is_the_date_alone()
	{
		Assert.Equal("December 03, 2026 02:05:09 PM", Caption(null, At));
		Assert.Equal("Ana Reyes / December 03, 2026 02:05:09 PM", Caption("  Ana Reyes ", At));
	}

	[Fact]
	public void SEC_L2_caption_drops_xml_illegal_characters_and_lone_surrogates()
	{
		Assert.Equal("Ana Reyes / December 03, 2026 02:05:09 PM", Caption("Ana\u0001 Reyes\uD800", At));
		Assert.Equal("December 03, 2026 02:05:09 PM", Caption("\u0001\uDC00", At));
		// A valid pair (an emoji) and ordinary text stay.
		Assert.Equal("Ana 😀 / December 03, 2026 02:05:09 PM", Caption("Ana 😀", At));
		Assert.Equal("ab", PolicyStampModelBuilder.XmlSafe("a\uD800\u0001b\uDFFF"));
	}
}
