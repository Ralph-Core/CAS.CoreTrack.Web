using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Scorecards;
using CAS.CoreTrack.Infrastructure.Documents;
using CAS.CoreTrack.Application.Common.Interfaces;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Scorecard;

/// <summary>BR-SCR-001 / BR-SCR-004 request validation: the old form's messages, one per missing item.</summary>
public class ScorecardValidatorTests
{
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly DateTime Seen = new(2026, 12, 3, 10, 0, 0);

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

		Assert.Equal([ScorecardMessages.AgentCommentsRequired, ScorecardMessages.EmployeeSignatureRequired, RecordVersion.RequiredMessage], errors);
		Assert.True(validator.Validate(new AcknowledgeScorecardRequest { AgentComments = "I will improve.", Signature = Png, Version = Seen }).IsValid);
	}

	// ---- SEC L5: bounded comments and period ----

	[Fact]
	public void BR_SCR_007_validator_leaves_the_4000_text_cap_to_the_service()
	{
		// The cap counts visible text of the sanitised value, so it moved to ScorecardService.
		var over = new string('x', 4001);
		var edit = new UpdateScorecardRequest
		{
			EvaluationDate = Valid.EvaluationDate, PeriodStartDate = Valid.PeriodStartDate, PeriodEndDate = Valid.PeriodEndDate
		};

		Assert.Empty(Errors(Valid with { SupervisorComments = over }));
		Assert.True(new UpdateScorecardRequestValidator().Validate(edit with { SupervisorComments = over }).IsValid);
		Assert.Equal("Supervisor comments must be 4,000 characters or fewer.", ScorecardMessages.SupervisorCommentsTooLong);
	}

	[Fact]
	public void Raw_supervisor_comments_over_the_ceiling_are_refused()
	{
		var over = new string('x', 12_000_001);
		var edit = new UpdateScorecardRequest
		{
			EvaluationDate = Valid.EvaluationDate, PeriodStartDate = Valid.PeriodStartDate, PeriodEndDate = Valid.PeriodEndDate
		};

		Assert.Equal([ScorecardMessages.SupervisorCommentsTooLarge], Errors(Valid with { SupervisorComments = over }));
		Assert.Equal([ScorecardMessages.SupervisorCommentsTooLarge],
			new UpdateScorecardRequestValidator().Validate(edit with { SupervisorComments = over }).Errors.Select(e => e.ErrorMessage));
	}

	[Fact]
	public void BR_SCR_004_agent_comments_are_at_most_4000_characters()
	{
		var validator = new AcknowledgeScorecardRequestValidator();

		Assert.True(validator.Validate(new AcknowledgeScorecardRequest { AgentComments = new string('x', 4000), Signature = Png, Version = Seen }).IsValid);
		Assert.Equal([ScorecardMessages.AgentCommentsTooLong],
			validator.Validate(new AcknowledgeScorecardRequest { AgentComments = new string('x', 4001), Signature = Png, Version = Seen })
				.Errors.Select(e => e.ErrorMessage));
		Assert.Equal("Agent comments/commitments must be 4,000 characters or fewer.", ScorecardMessages.AgentCommentsTooLong);
	}

	[Fact]
	public void BR_SCR_001_the_period_is_at_most_366_days_on_create_edit_and_preview()
	{
		var start = new DateOnly(2024, 1, 1);
		var leapYear = new DateOnly(2024, 12, 31);   // 366 days, both ends included: allowed
		var oneMore = new DateOnly(2025, 1, 1);      // 367 days: refused
		var edit = new UpdateScorecardRequest { EvaluationDate = Valid.EvaluationDate, SupervisorComments = "Ok", PeriodStartDate = start };
		var preview = new ScorecardSummaryReportRequest { EmployeeId = 10, PeriodStartDate = start };

		Assert.Empty(Errors(Valid with { PeriodStartDate = start, PeriodEndDate = leapYear }));
		Assert.Equal([ScorecardMessages.PeriodTooLong], Errors(Valid with { PeriodStartDate = start, PeriodEndDate = oneMore }));
		Assert.True(new UpdateScorecardRequestValidator().Validate(edit with { PeriodEndDate = leapYear }).IsValid);
		Assert.Equal([ScorecardMessages.PeriodTooLong],
			new UpdateScorecardRequestValidator().Validate(edit with { PeriodEndDate = oneMore }).Errors.Select(e => e.ErrorMessage));
		Assert.True(new ScorecardSummaryReportRequestValidator().Validate(preview with { PeriodEndDate = leapYear }).IsValid);
		Assert.Equal([ScorecardMessages.PeriodTooLong],
			new ScorecardSummaryReportRequestValidator().Validate(preview with { PeriodEndDate = oneMore }).Errors.Select(e => e.ErrorMessage));
		Assert.Equal("Evaluation period must be 366 days or fewer.", ScorecardMessages.PeriodTooLong);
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
