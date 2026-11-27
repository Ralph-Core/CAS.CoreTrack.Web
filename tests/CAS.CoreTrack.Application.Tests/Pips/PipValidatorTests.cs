using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Pips;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>The request validators (no database): BR-PIP-001 periods, BR-PIP-002 issue bounds, BR-PIP-003 check-in fields, R7/R10.</summary>
public sealed class PipValidatorTests
{
	private const string Png = Records.TestPngs.DataUrl;

	private static CreatePipRequest Valid() => new()
	{
		EmployeeId = Agent10,
		L1ManagerId = TlA,
		L2ManagerId = Admin,
		PeriodStart = new DateOnly(2026, 12, 1),
		PeriodEnd = new DateOnly(2026, 12, 11),
		DurationStart = new DateOnly(2026, 12, 1),
		DurationEnd = new DateOnly(2027, 2, 28),
		FirstMonthEndReview = new DateOnly(2026, 12, 31),
		Issues = [new PipIssueRequest { Issue = "a", IssueDetails = "b" }],
		SupervisorSignature = Png
	};

	private static IDictionary<string, string[]> Errors(CreatePipRequest request) =>
		new CreatePipRequestValidator().Validate(request).ToDictionary();

	[Fact]
	public void A_complete_request_is_valid() => Assert.Empty(Errors(Valid()));

	[Fact]
	public void R7_required_fields_carry_the_old_forms_messages()
	{
		var errors = Errors(new CreatePipRequest());

		Assert.Equal([PipMessages.EmployeeRequired], errors["EmployeeId"]);
		Assert.Equal([PipMessages.L1ManagerRequired], errors["L1ManagerId"]);
		Assert.Equal([PipMessages.L2ManagerRequired], errors["L2ManagerId"]);
		Assert.Equal([PipMessages.PeriodStartRequired], errors["PeriodStart"]);
		Assert.Equal([PipMessages.PeriodEndRequired], errors["PeriodEnd"]);
		Assert.Equal([PipMessages.DurationStartRequired], errors["DurationStart"]);
		Assert.Equal([PipMessages.DurationEndRequired], errors["DurationEnd"]);
		Assert.Equal([PipMessages.FirstMonthReviewRequired], errors["FirstMonthEndReview"]);
		Assert.Equal([PipMessages.AtLeastOneIssue], errors["Issues"]);
		Assert.Equal([PipMessages.SupervisorSignatureRequired], errors["SupervisorSignature"]);
		Assert.False(errors.ContainsKey("SecondMonthEndReview")); // optional (validation.js:46)
	}

	[Fact]
	public void BR_PIP_001_period_end_before_start_is_400_on_period_end()
	{
		var errors = Errors(Valid() with { PeriodEnd = new DateOnly(2026, 11, 30) });
		Assert.Equal([PipMessages.PeriodEndBeforeStart], errors["PeriodEnd"]);

		var duration = Errors(Valid() with { DurationEnd = new DateOnly(2026, 11, 30) });
		Assert.Equal([PipMessages.DurationEndBeforeStart], duration["DurationEnd"]);
	}

	[Fact]
	public void BR_PIP_001_a_period_longer_than_999_99_weeks_is_400()
	{
		var start = new DateOnly(2026, 1, 1);
		Assert.Equal([PipMessages.PeriodTooLong], Errors(Valid() with { PeriodStart = start, PeriodEnd = start.AddDays(7000) })["PeriodEnd"]);
		Assert.Empty(Errors(Valid() with { PeriodStart = start, PeriodEnd = start.AddDays(6998) }));
	}

	[Fact]
	public void BR_PIP_002_twenty_one_issues_are_400()
	{
		var issues = Enumerable.Range(1, 21).Select(n => new PipIssueRequest { Issue = $"{n}", IssueDetails = "d" }).ToList();

		Assert.Equal([PipMessages.TooManyIssues], Errors(Valid() with { Issues = issues })["Issues"]);
		Assert.Empty(Errors(Valid() with { Issues = issues.Take(20).ToList() }));
	}

	[Fact]
	public void BR_PIP_003_check_in_needs_the_four_dates_the_notes_and_the_manager_signature()
	{
		var errors = new CreatePipCheckInRequestValidator().Validate(new CreatePipCheckInRequest()).ToDictionary();

		Assert.Equal([PipMessages.CheckInDateRequired], errors["CheckInDate"]);
		Assert.Equal([PipMessages.WeeklyCheckoutDateRequired], errors["WeeklyCheckoutDate"]);
		Assert.Equal([PipMessages.EvaluationStartRequired], errors["EvaluationStart"]);
		Assert.Equal([PipMessages.EvaluationEndRequired], errors["EvaluationEnd"]);
		Assert.Equal([PipMessages.NotesInvalid], errors["Notes"]);
		Assert.Equal([PipMessages.ManagerSignatureRequired], errors["ManagerSignature"]);

		var reversed = new CreatePipCheckInRequestValidator().Validate(new CreatePipCheckInRequest
		{
			CheckInDate = new DateOnly(2026, 12, 8),
			WeeklyCheckoutDate = new DateOnly(2026, 12, 9),
			EvaluationStart = new DateOnly(2026, 12, 7),
			EvaluationEnd = new DateOnly(2026, 12, 1),
			Notes = [new PipCheckInNoteRequest { ObjectiveId = 1, Notes = "n" }],
			ManagerSignature = Png
		}).ToDictionary();
		Assert.Equal([PipMessages.EvaluationEndBeforeStart], Assert.Single(reversed).Value);

		// An edit does not ask for the signature again.
		Assert.False(new UpdatePipCheckInRequestValidator().Validate(new UpdatePipCheckInRequest()).ToDictionary()
			.ContainsKey("ManagerSignature"));
	}

	[Fact]
	public void SEC_I1_pip_dates_outside_2000_to_2100_are_400_on_their_field()
	{
		var errors = Errors(Valid() with
		{
			PeriodStart = new DateOnly(1999, 12, 31),
			PeriodEnd = new DateOnly(2000, 1, 10),
			DurationStart = new DateOnly(1753, 1, 1),
			DurationEnd = new DateOnly(2101, 1, 1),
			FirstMonthEndReview = new DateOnly(1, 1, 1),
			SecondMonthEndReview = new DateOnly(9999, 12, 31)
		});
		foreach (var field in new[] { "PeriodStart", "DurationStart", "DurationEnd", "FirstMonthEndReview", "SecondMonthEndReview" })
			Assert.Equal([PipMessages.DateOutOfRange], errors[field]);
		Assert.False(errors.ContainsKey("PeriodEnd"));

		// The bounds themselves are accepted, on create and on edit.
		var edge = Valid() with
		{
			PeriodStart = new DateOnly(2000, 1, 1),
			PeriodEnd = new DateOnly(2000, 1, 10),
			DurationStart = new DateOnly(2100, 12, 1),
			DurationEnd = new DateOnly(2100, 12, 31),
			FirstMonthEndReview = new DateOnly(2000, 1, 1),
			SecondMonthEndReview = new DateOnly(2100, 12, 31)
		};
		Assert.Empty(Errors(edge));
		var edit = new UpdatePipRequest
		{
			L1ManagerId = TlA, L2ManagerId = Admin, PeriodStart = edge.PeriodStart, PeriodEnd = new DateOnly(2101, 1, 1),
			DurationStart = edge.DurationStart, DurationEnd = edge.DurationEnd, FirstMonthEndReview = edge.FirstMonthEndReview,
			Issues = edge.Issues
		};
		Assert.Contains(PipMessages.DateOutOfRange, new UpdatePipRequestValidator().Validate(edit).ToDictionary()["PeriodEnd"]);
	}

	[Fact]
	public void SEC_I1_check_in_dates_outside_2000_to_2100_are_400_on_their_field()
	{
		var request = new CreatePipCheckInRequest
		{
			CheckInDate = new DateOnly(1999, 12, 31),
			WeeklyCheckoutDate = new DateOnly(2101, 1, 1),
			EvaluationStart = new DateOnly(1753, 1, 1),
			EvaluationEnd = new DateOnly(9999, 12, 31),
			Notes = [new PipCheckInNoteRequest { ObjectiveId = 1, Notes = "n" }],
			ManagerSignature = Png
		};
		var errors = new CreatePipCheckInRequestValidator().Validate(request).ToDictionary();
		foreach (var field in new[] { "CheckInDate", "WeeklyCheckoutDate", "EvaluationStart", "EvaluationEnd" })
			Assert.Equal([PipMessages.DateOutOfRange], errors[field]);

		var edit = new UpdatePipCheckInRequest
		{
			CheckInDate = new DateOnly(2000, 1, 1),
			WeeklyCheckoutDate = new DateOnly(2100, 12, 31),
			EvaluationStart = new DateOnly(2000, 1, 1),
			EvaluationEnd = new DateOnly(2101, 1, 1),
			Notes = request.Notes
		};
		Assert.Equal([PipMessages.DateOutOfRange], Assert.Single(new UpdatePipCheckInRequestValidator().Validate(edit).ToDictionary()).Value);
	}

	[Fact]
	public void R10_acknowledgements_need_a_signature_and_the_version_read()
	{
		var pip = new AcknowledgePipRequestValidator().Validate(new AcknowledgePipRequest()).ToDictionary();
		Assert.Equal([PipMessages.EmployeeSignatureRequired], pip["Signature"]);
		Assert.Equal([RecordVersion.RequiredMessage], pip["Version"]);

		var checkIn = new AcknowledgePipCheckInRequestValidator().Validate(new AcknowledgePipCheckInRequest()).ToDictionary();
		Assert.Equal([PipMessages.EmployeeSignatureRequired], checkIn["Signature"]);
		Assert.Equal([RecordVersion.RequiredMessage], checkIn["Version"]);
		Assert.True(new AcknowledgePipCheckInRequestValidator()
			.Validate(new AcknowledgePipCheckInRequest { Signature = Png, Version = Now }).IsValid);
	}
}
