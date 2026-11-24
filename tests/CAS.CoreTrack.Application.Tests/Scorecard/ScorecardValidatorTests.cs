using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Infrastructure.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>BR-SCR-001 / BR-SCR-004 request validation: the old form's messages, one per missing item.</summary>
public class ScorecardValidatorTests
{
	private const string Png = "data:image/png;base64,iVBORw0KGgo=";

	private static readonly CreateScorecardRequest Valid = new()
	{
		DepartmentId = 19,
		EmployeeId = 10,
		EvaluationDate = new DateOnly(2026, 12, 3),
		PeriodStartDate = new DateOnly(2026, 11, 1),
		PeriodEndDate = new DateOnly(2026, 11, 30),
		SupervisorComments = "Good month.",
		SupervisorSignature = Png
	};

	private static List<string> Errors(CreateScorecardRequest request) =>
		new CreateScorecardRequestValidator().Validate(request).Errors.Select(e => e.ErrorMessage).ToList();

	[Fact]
	public void BR_SCR_001_a_complete_request_passes() => Assert.Empty(Errors(Valid));

	[Fact]
	public void BR_SCR_001_each_missing_item_has_its_own_message()
	{
		var errors = Errors(new CreateScorecardRequest());

		Assert.Equal(
			[ScorecardMessages.DepartmentRequired, ScorecardMessages.EmployeeRequired, ScorecardMessages.EvaluationDateRequired,
			 ScorecardMessages.PeriodRequired, ScorecardMessages.SupervisorCommentsRequired, ScorecardMessages.SupervisorSignatureRequired],
			errors);
	}

	[Fact]
	public void BR_SCR_001_blank_comments_are_missing()
	{
		Assert.Equal([ScorecardMessages.SupervisorCommentsRequired], Errors(Valid with { SupervisorComments = "   " }));
		Assert.Equal("Supervisor comments are required.", ScorecardMessages.SupervisorCommentsRequired);
	}

	[Fact]
	public void BR_SCR_001_period_start_after_end_is_refused()
	{
		var errors = Errors(Valid with { PeriodStartDate = new DateOnly(2026, 11, 15), PeriodEndDate = new DateOnly(2026, 11, 10) });

		Assert.Equal(["Evaluation period is required."], errors);
		Assert.Empty(Errors(Valid with { PeriodStartDate = new DateOnly(2026, 11, 10), PeriodEndDate = new DateOnly(2026, 11, 10) }));
	}

	[Fact]
	public void BR_SCR_001_signature_must_be_a_png_data_url()
	{
		Assert.Equal(["Supervisor signature is required."], Errors(Valid with { SupervisorSignature = "" }));
		Assert.Single(Errors(Valid with { SupervisorSignature = "data:image/jpeg;base64,AAAA" }));
	}

	[Fact]
	public void BR_SCR_004_comments_and_signature_are_both_required()
	{
		var validator = new AcknowledgeScorecardRequestValidator();

		var errors = validator.Validate(new AcknowledgeScorecardRequest { AgentComments = " " }).Errors.Select(e => e.ErrorMessage);

		Assert.Equal([ScorecardMessages.AgentCommentsRequired, ScorecardMessages.EmployeeSignatureRequired], errors);
		Assert.True(validator.Validate(new AcknowledgeScorecardRequest { AgentComments = "I will improve.", Signature = Png }).IsValid);
	}

	[Fact]
	public void BR_SCR_004_email_layout_is_the_old_template_with_its_placeholders_filled()
	{
		var html = new HtmlEmailTemplate(Clock()).Render("Hi ", "SCORECARD ACKNOWLEDGEMENT", "<p>Body</p>");

		Assert.Contains("SCORECARD ACKNOWLEDGEMENT", html);
		Assert.Contains("<p>Body</p>", html);
		Assert.Contains("core-icon.png", html);
		Assert.DoesNotContain("[EmailBody]", html);
		Assert.DoesNotContain("[Subject]", html);
		Assert.DoesNotContain("[EmailTo]", html);
		Assert.DoesNotContain("[Year]", html);
		Assert.Contains("2026 ©", html);
	}

	private static IDateTimeProvider Clock()
	{
		var clock = Substitute.For<IDateTimeProvider>();
		clock.Now.Returns(new DateTime(2026, 12, 3, 10, 0, 0));
		return clock;
	}

	[Fact]
	public void The_template_fills_its_tokens_in_one_pass_and_never_rescans_supplied_text()
	{
		var html = new HtmlEmailTemplate(Clock()).Render("[Year]", "[EmailBody]", "<p>[Year] and [EmailBody] and [Subject]</p>");

		Assert.Contains("<p>[Year] and [EmailBody] and [Subject]</p>", html);
		Assert.Contains("[EmailBody]", html);
		Assert.Contains("2026 ©", html);
	}
}
