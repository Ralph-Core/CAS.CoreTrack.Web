using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Ovr.OvrCascadeTests;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>
/// OvrService and OvrDocumentService on SQLite (see <see cref="OvrDb"/>): the cascade enforced on save (BR-OVR-001),
/// employee and team leads (BR-OVR-002), the four write-ups (BR-OVR-003), completion by both roles (BR-OVR-004), the
/// name snapshots (BR-OVR-005), delete (BR-OVR-007) and the BR-ACC / BR-SIG set of the PIP slice. Each call is its own
/// request.
/// </summary>
public sealed class OvrServiceTests : OvrTestBase
{
	// ---- BR-OVR-001: the cascade on save ------------------------------------------------------------

	[Fact]
	public async Task BR_OVR_001_cascade_endpoint_offers_each_step_from_the_ticks()
	{
		var options = (await As(TlA, s => s.GetCascadeAsync(new OvrCascadeRequest
		{
			ViolationTypeIds = [HouseRules],
			OffenseLevelIds = [Serious, Extreme] // Extreme is not offered for House Rules: no group, no sanction pair
		}))).Data!;

		Assert.Equal([HouseRules, TrainingCoc, OthersViolation], options.Violations.Select(v => v.ViolationTypeId));
		Assert.True(options.Violations.Single(v => v.ViolationTypeId == OthersViolation).RequiresExplanation);
		Assert.Equal([Moderate, Serious], options.OffenseLevels.Select(l => l.OffenseLevelId));
		var group = Assert.Single(options.OffenseItemGroups);
		Assert.Equal(Serious, group.OffenseLevelId);
		Assert.Equal([Sleeping, SeriousOthers], group.Items.Select(i => i.OffenseItemId));
		Assert.Equal([Written, Final], options.Sanctions.Select(s => s.SanctionTypeId));

		// Nothing ticked: only the violations.
		var empty = (await As(TlA, s => s.GetCascadeAsync(new OvrCascadeRequest()))).Data!;
		Assert.Equal(3, empty.Violations.Count);
		Assert.Empty(empty.OffenseLevels);
		Assert.Empty(empty.OffenseItemGroups);
		Assert.Empty(empty.Sanctions);
	}

	[Fact]
	public async Task BR_OVR_001_save_refuses_a_tick_the_cascade_does_not_offer()
	{
		var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewOvr(Agent10) with
		{
			Violations = [new() { ViolationTypeId = HouseRules }, new() { ViolationTypeId = RetiredViolation }],
			OffenseLevelIds = [Serious, Extreme],                 // Extreme: not mapped to House Rules
			OffenseItems = [new() { OffenseItemId = Cheating }],  // Training COC's item, not ticked
			SanctionTypeIds = [Written, Suspension]               // Suspension: not mapped to House Rules x Serious
		}));

		Assert.Equal([OvrMessages.ViolationNotOffered], error.Errors["Violations[1]"]);
		Assert.Equal([OvrMessages.LevelNotOffered], error.Errors["OffenseLevelIds[1]"]);
		Assert.Equal([OvrMessages.ItemNotOffered], error.Errors["OffenseItems[0]"]);
		Assert.Equal([OvrMessages.SanctionNotOffered], error.Errors["SanctionTypeIds[1]"]);
		Assert.Equal(4, error.Errors.Count);
		Assert.Equal(0, Count("ViolationReports"));
	}

	[Fact]
	public async Task BR_OVR_001_multiple_ticks_are_saved_as_separate_rows()
	{
		var created = (await CreateAsync(TlA, NewOvr(Agent10) with
		{
			Violations = [new() { ViolationTypeId = HouseRules }, new() { ViolationTypeId = TrainingCoc }],
			OffenseLevelIds = [Serious, Extreme],
			OffenseItems = [new() { OffenseItemId = Sleeping }, new() { OffenseItemId = Cheating }, new() { OffenseItemId = Fraud }],
			SanctionTypeIds = [Written, Suspension] // one pair (House Rules x Extreme) is unmapped: every sanction offered
		})).Data!;

		Assert.Equal(2, Count("ViolationRecords", $"ReportId = {created.Id}"));
		Assert.Equal(3, Count("OffenseRecords", $"ReportId = {created.Id}"));
		Assert.Equal(2, Count("SanctionRecords", $"ReportId = {created.Id}"));
		Assert.Equal([Serious, Extreme], created.OffenseLevels.Select(l => l.OffenseLevelId));
		// D6 / ADR 0009: the child rows are stamped from IDateTimeProvider; CreatedBy by the interceptor (ADR 0010).
		Assert.Equal(3, Count("OffenseRecords", $"ReportId = {created.Id} AND CreatedAt = '2026-12-03 10:00:00' AND CreatedBy = {TlA}"));
	}

	[Fact]
	public async Task BR_OVR_001_an_edit_keeps_a_retired_tick_but_refuses_a_new_tick_not_offered()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		Db.Exec($"UPDATE ovr.SanctionTypes SET IsActive = 0 WHERE SanctionTypeId = {Written}");

		var kept = (await UpdateAsync(TlA, id, Edit())).Data!;
		Assert.Equal([Written], kept.Sanctions.Select(s => s.SanctionTypeId));

		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			UpdateAsync(TlA, id, Edit() with { SanctionTypeIds = [Written, Suspension] }));
		Assert.Equal([OvrMessages.SanctionNotOffered], error.Errors["SanctionTypeIds[1]"]);
	}

	[Fact]
	public async Task BR_OVR_001_an_edit_cannot_keep_ticks_outside_the_cascade_of_the_new_ticks()
	{
		// The report has House Rules / Serious / Sleeping / Written. The edit swaps the violation to Training COC and
		// keeps the rest: Sleeping belongs to House Rules and Written is not offered for Training COC x Serious.
		var id = await CreateIdAsync(TlA, Agent10);

		var error = await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(TlA, id, Edit() with
		{
			Violations = [new() { ViolationTypeId = TrainingCoc }]
		}));

		Assert.Equal([OvrMessages.ItemNotOffered], error.Errors["OffenseItems[0]"]);
		Assert.Equal([OvrMessages.SanctionNotOffered], error.Errors["SanctionTypeIds[0]"]);
		Assert.Equal(1, Count("ViolationRecords", $"ReportId = {id} AND ViolationTypeId = {HouseRules}"));
	}

	[Fact]
	public async Task BR_OVR_001_a_ticked_level_without_a_policy_violation_is_400_not_dropped()
	{
		// Ruling R14: Moderate has no policy violation under it, and Verbal is offered only through House Rules x Moderate.
		var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewOvr(Agent10) with
		{
			OffenseLevelIds = [Moderate, Serious],
			SanctionTypeIds = [Verbal]
		}));

		Assert.Equal([OvrMessages.LevelWithoutItem], error.Errors["OffenseLevelIds[0]"]);
		Assert.Equal([OvrMessages.SanctionNotOffered], error.Errors["SanctionTypeIds[0]"]);
		Assert.Equal(0, Count("ViolationReports"));
	}

	// ---- BR-OVR-002: employee, team leads, "Others" ------------------------------------------------

	[Fact]
	public async Task BR_OVR_002_at_most_two_team_leads()
	{
		// Validator: none and three are refused, a repeat too.
		var validator = new CreateOvrRequestValidator();
		Assert.Contains(validator.Validate(NewOvr(Agent10) with { TeamLeadIds = [] }).Errors,
			e => e.PropertyName == "TeamLeadIds" && e.ErrorMessage == OvrMessages.TeamLeadRequired);
		Assert.Contains(validator.Validate(NewOvr(Agent10) with { TeamLeadIds = null }).Errors,
			e => e.PropertyName == "TeamLeadIds" && e.ErrorMessage == OvrMessages.TeamLeadRequired);
		Assert.Contains(validator.Validate(NewOvr(Agent10) with { TeamLeadIds = [TlA, TlB, Admin] }).Errors,
			e => e.PropertyName == "TeamLeadIds" && e.ErrorMessage == OvrMessages.TooManyTeamLeads);
		Assert.Contains(validator.Validate(NewOvr(Agent10) with { TeamLeadIds = [TlA, TlA] }).Errors,
			e => e.PropertyName == "TeamLeadIds" && e.ErrorMessage == OvrMessages.TeamLeadRepeated);
		Assert.True(validator.Validate(NewOvr(Agent10) with { TeamLeadIds = [TlA, Admin] }).IsValid);

		// Two are saved as TeamLead1Id / TeamLead2Id; position and department come from HRIS.
		var created = (await CreateAsync(TlA, NewOvr(Agent10) with { TeamLeadIds = [TlA, Admin] })).Data!;
		Assert.Equal(("2", "1"), (Column(created.Id, "TeamLead1Id"), Column(created.Id, "TeamLead2Id")));
		Assert.Equal(["First2 Last2", "First1 Last1"], created.TeamLeads.Select(t => t.Name));
		Assert.Equal(("Position10", 19, "Department19"), (created.PositionTitle, created.DepartmentId, created.DepartmentName));

		// A team lead must come from the picker's set and is never the employee (400 on the field).
		var notOffered = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewOvr(Agent10) with { TeamLeadIds = [Agent11] }));
		Assert.Equal([OvrMessages.TeamLeadNotOffered], notOffered.Errors["TeamLeadIds"]);
		var subject = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(Admin, NewOvr(TlA) with { TeamLeadIds = [TlA] }));
		Assert.Equal([OvrMessages.TeamLeadIsSubject], subject.Errors["TeamLeadIds"]);
	}

	[Fact]
	public async Task BR_OVR_002_others_needs_its_specifics_and_other_ticks_drop_text()
	{
		var request = NewOvr(Agent10) with
		{
			OffenseItems = [new() { OffenseItemId = Sleeping, Specifics = "ignored" }, new() { OffenseItemId = SeriousOthers }]
		};
		var missing = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, request));
		Assert.Equal([OvrMessages.SpecificsRequired], missing.Errors["OffenseItems[1].Specifics"]);

		var saved = (await CreateAsync(TlA, request with
		{
			OffenseItems = [new() { OffenseItemId = Sleeping, Specifics = "ignored" },
				new() { OffenseItemId = SeriousOthers, Specifics = "  Used phone on floor " }]
		})).Data!;
		Assert.Equal([null, "Used phone on floor"], saved.OffenseItems.Select(i => i.Specifics));
	}

	[Fact]
	public async Task BR_OVR_002_the_placement_comes_from_the_directory_for_an_employee_in_scope()
	{
		var placement = (await As(TlA, s => s.GetEmployeePlacementAsync(Agent10))).Data!;
		Assert.Equal(("Position10", 19, "Department19"), (placement.PositionTitle, placement.DepartmentId, placement.DepartmentName));

		// BR-ACC-005: an employee outside the caller's reach is the same 404 as an unknown one.
		await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.GetEmployeePlacementAsync(Agent10)));
	}

	[Fact]
	public async Task BR_OVR_002_the_employee_picker_reads_the_roster_and_is_scoped()
	{
		// ADR 0011: department and business unit are both required; the list is the roster team's members in scope.
		Assert.Equal([Agent10, Agent11], (await Pickers(TlA, p => p.GetEmployeesAsync(ScopePolicies.EmployeeRecord, Sfr3Department, RosterAlpha))).Data!.Select(e => e.Id));
		var admin = (await Pickers(Admin, p => p.GetEmployeesAsync(ScopePolicies.EmployeeRecord, OtherDepartment, RosterBravo))).Data!.Select(e => e.Id).ToList();
		Assert.Contains(Agent20, admin);
		Assert.DoesNotContain(Admin, admin); // BR-ACC-004: never the caller
	}

	[Fact]
	public void BR_OVR_002_the_picker_policy_is_the_employee_record_policy()
	{
		// ViolationReportsController passes ScopePolicies.EmployeeRecord because OvrReader is internal.
		var policy = typeof(IOvrService).Assembly.GetType("CAS.CoreTrack.Application.Features.Ovr.OvrReader", throwOnError: true)!
			.GetField("Policy", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!.GetValue(null);

		Assert.Same(ScopePolicies.EmployeeRecord, policy);
	}

	private async Task<T> Pickers<T>(int employeeId, Func<IRosterPickerService, Task<T>> call)
	{
		await using var request = Db.Request(employeeId);
		return await call(request.ServiceProvider.GetRequiredService<IRosterPickerService>());
	}

	[Fact]
	public async Task BR_OVR_002_team_lead_picker_lists_team_leads_and_managers()
	{
		var leads = (await As(TlA, s => s.GetTeamLeadsAsync())).Data!;
		Assert.Equal([Admin, TlA, TlB], leads.Select(l => l.Id).Order());
	}

	// ---- BR-OVR-003: the four write-ups ----------------------------------------------------------------

	[Theory]
	[InlineData(nameof(CreateOvrRequest.DiscussionSummary), OvrMessages.DiscussionSummaryRequired)]
	[InlineData(nameof(CreateOvrRequest.ViolationSummary), OvrMessages.ViolationSummaryRequired)]
	[InlineData(nameof(CreateOvrRequest.SupervisorCommentsCommitments), OvrMessages.SupervisorCommentsRequired)]
	[InlineData(nameof(CreateOvrRequest.AdditionalNotes), OvrMessages.AdditionalNotesRequired)]
	public async Task BR_OVR_003_four_writeups_required(string field, string message)
	{
		foreach (var empty in new[] { "<p><br></p>", "", null })
		{
			var request = field switch
			{
				nameof(CreateOvrRequest.DiscussionSummary) => NewOvr(Agent10) with { DiscussionSummary = empty },
				nameof(CreateOvrRequest.ViolationSummary) => NewOvr(Agent10) with { ViolationSummary = empty },
				nameof(CreateOvrRequest.SupervisorCommentsCommitments) => NewOvr(Agent10) with { SupervisorCommentsCommitments = empty },
				_ => NewOvr(Agent10) with { AdditionalNotes = empty }
			};

			var error = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, request));
			Assert.Equal([message], error.Errors[field]);
			Assert.Single(error.Errors);
		}

		Assert.Equal(0, Count("ViolationReports"));

		// All four filled, no supervisor signature and no employee comment: saved, Pending, unsigned.
		var created = (await CreateAsync(TlA, NewOvr(Agent10))).Data!;
		Assert.Equal(RecordStatus.Pending, created.Status);
		Assert.Equal("<p>Discussed the incident.</p>", created.DiscussionSummary);
		Assert.Null(created.EmployeeCommentsCommitments);
		Assert.Equal(0, Count("Signatures"));
	}

	// ---- BR-OVR-004: Completed needs both roles ------------------------------------------------------

	[Fact]
	public async Task BR_OVR_004_completed_needs_both_roles()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		// Only the subject acknowledges (the TL who sees it: 409; another agent: 404); the comment is required with it.
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(TlA, id));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent11, id));
		var noComment = await Assert.ThrowsAsync<ValidationException>(() => AcknowledgeAsync(Agent10, id, "<p><br></p>"));
		Assert.Equal([OvrMessages.EmployeeCommentsRequired], noComment.Errors["EmployeeCommentsCommitments"]);

		// Employee signed, no supervisor signature: still Pending (BR-SIG-001 does not apply), and locked for edit.
		await AcknowledgeAsync(Agent10, id);
		Assert.Equal((RecordStatus.Pending, "<p>I will stay awake.</p>"), (Column(id, "Status"), Column(id, "EmployeeCommentsCommitments")));
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));           // once
		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));            // BR-SIG-002
		var detail = await DetailAsync(TlA, id);
		Assert.True(detail.CanSupervisorSign);
		Assert.False(detail.CanEdit);

		// The subject can never sign as Supervisor; the creator signs after the employee: Completed.
		await Assert.ThrowsAsync<ConflictException>(() => SupervisorSignAsync(Agent10, id));
		await SupervisorSignAsync(TlA, id);
		Assert.Equal(RecordStatus.Completed, Column(id, "Status"));
		Assert.Equal(1, Count("Signatures", $"ReportId = {id} AND Role = 'Supervisor' AND SignedByEmployeeId = {TlA}"));
		Assert.Equal(1, Count("Signatures", $"ReportId = {id} AND SignedAt = '2026-12-03 10:00:00'"
			+ " AND Role = 'Employee'"));
		await Assert.ThrowsAsync<ConflictException>(() => SupervisorSignAsync(TlA, id));            // a second one

		// Supervisor signed at create, Employee not yet: Pending; a second supervisor signature is 409; the
		// acknowledgement then completes it.
		var signedAtCreate = await CreateIdAsync(TlA, Agent11, Png);
		Assert.Equal(RecordStatus.Pending, Column(signedAtCreate, "Status"));
		await Assert.ThrowsAsync<ConflictException>(() => SupervisorSignAsync(Admin, signedAtCreate));
		await AcknowledgeAsync(Agent11, signedAtCreate);
		Assert.Equal(RecordStatus.Completed, Column(signedAtCreate, "Status"));
	}

	[Fact]
	public async Task BR_OVR_004_supervisor_sign_follows_the_edit_set_without_the_signed_lock()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		await Assert.ThrowsAsync<NotFoundException>(() => SupervisorSignAsync(TlB, id));  // out of reach: 404
		await Assert.ThrowsAsync<NotFoundException>(() => SupervisorSignAsync(Hr, id));    // HR reaches no OVR: 404
		await SupervisorSignAsync(Admin, id);                                             // Admin: any in scope
		Assert.Equal(1, Count("Signatures", $"ReportId = {id} AND SignedByEmployeeId = {Admin}"));

		// A DL/STL/TL who did not write the report may not sign as its supervisor.
		var byAdmin = await CreateIdAsync(Admin, Agent11);
		await Assert.ThrowsAsync<ConflictException>(() => SupervisorSignAsync(TlA, byAdmin));

		// The subject never signs as Supervisor, even with edit rights over the report (Admin writes about TlA).
		var aboutTl = (await CreateAsync(Admin, NewOvr(TlA) with { TeamLeadIds = [Admin] })).Data!.Id;
		await Assert.ThrowsAsync<ConflictException>(() => SupervisorSignAsync(TlA, aboutTl));
	}

	// ---- BR-OVR-005: name snapshots ------------------------------------------------------------------

	[Fact]
	public async Task BR_OVR_005_names_snapshot()
	{
		var id = (await CreateAsync(TlA, NewOvr(Agent10) with
		{
			OffenseItems = [new() { OffenseItemId = Sleeping }, new() { OffenseItemId = SeriousOthers, Specifics = "Used phone on floor" }]
		})).Data!.Id;

		// The setup is renamed afterwards ...
		Db.Exec($"UPDATE ovr.SanctionTypes SET SanctionName = 'Final Written Warning (new)' WHERE SanctionTypeId = {Written}");
		Db.Exec($"UPDATE ovr.ViolationTypes SET ViolationName = 'House Rules (new)' WHERE ViolationTypeId = {HouseRules}");
		Db.Exec($"UPDATE ovr.OffenseItems SET OffenseName = 'Napping (new)' WHERE OffenseItemId = {Sleeping}");
		Db.Exec($"UPDATE ovr.OffenseLevels SET OffenseLevelName = 'Grave (new)' WHERE OffenseLevelId = {Serious}");

		// ... and the report, and its PDF, still show what was saved.
		var detail = await DetailAsync(TlA, id);
		Assert.Equal(["Written Warning"], detail.Sanctions.Select(s => s.SanctionName));
		Assert.Equal(["Ops House Rules"], detail.Violations.Select(v => v.ViolationName));
		Assert.Equal(["Sleeping on duty", "Others"], detail.OffenseItems.Select(i => i.OffenseName));
		Assert.Equal(["Serious", "Serious"], detail.OffenseItems.Select(i => i.OffenseLevelName));
		Assert.Equal([Serious, Serious], detail.OffenseItems.Select(i => i.OffenseLevelId));
		Assert.Equal(["Serious"], detail.OffenseLevels.Select(l => l.OffenseLevelName));
		Assert.Equal(("First10 Last10", "Position10", 19, "Department19"),
			(detail.EmployeeName, detail.PositionTitle, detail.DepartmentId, detail.DepartmentName));

		var pdf = await Docs(TlA, s => s.GetPdfAsync(id));
		Assert.Equal($"OVR-{id}.pdf", pdf.FileName);
		var (template, model) = Db.Pdf.Rendered[^1];
		Assert.Equal(OvrDocumentService.PdfTemplate, template);
		var report = Assert.IsType<OvrDocumentModel>(model).Report;
		Assert.Equal(["Written Warning"], report.Sanctions.Select(s => s.SanctionName));
		Assert.Equal("Others", report.OffenseItems[1].OffenseName);
	}

	// ---- BR-OVR-007: delete ------------------------------------------------------------------------

	[Fact]
	public async Task BR_OVR_007_delete_follows_role_table()
	{
		// Signed: the TL creator is refused (409); Admin deletes it, soft, children kept.
		var signed = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, signed);
		await Assert.ThrowsAsync<ConflictException>(() => DeleteAsync(TlA, signed));
		await DeleteAsync(Admin, signed);
		Assert.Equal("1", Column(signed, "IsDeleted"));
		Assert.Equal(1, Count("ViolationRecords", $"ReportId = {signed}"));
		Assert.Equal(1, Count("Signatures", $"ReportId = {signed}"));
		var gone = await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Admin, signed));
		Assert.Equal(Missing(signed), gone.Message);

		// Unsigned: its creator deletes it.
		var unsigned = await CreateIdAsync(TlA, Agent11);
		await DeleteAsync(TlA, unsigned);
		Assert.Equal("1", Column(unsigned, "IsDeleted"));

		// Not the creator (TL) 409; the subject 409; out of reach 404 (HR reaches no OVR; another team's TL).
		var byAdmin = await CreateIdAsync(Admin, Agent10);
		await Assert.ThrowsAsync<ConflictException>(() => DeleteAsync(TlA, byAdmin));
		await Assert.ThrowsAsync<ConflictException>(() => DeleteAsync(Agent10, byAdmin));
		await Assert.ThrowsAsync<NotFoundException>(() => DeleteAsync(Hr, byAdmin));
		await Assert.ThrowsAsync<NotFoundException>(() => DeleteAsync(TlB, byAdmin));
		Assert.Equal("0", Column(byAdmin, "IsDeleted"));

		// The flags agree with the endpoint.
		Assert.False((await DetailAsync(TlA, byAdmin)).CanDelete);
		Assert.True((await DetailAsync(Admin, byAdmin)).CanDelete);
	}

	// ---- BR-ACC / BR-SIG ------------------------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_004_nobody_writes_an_ovr_about_themselves()
	{
		await Assert.ThrowsAsync<ConflictException>(() => CreateAsync(TlA, NewOvr(TlA)));
		Assert.Equal(0, Count("ViolationReports"));
	}

	[Fact]
	public async Task BR_ACC_005_a_report_outside_scope_is_404_and_so_is_its_pdf()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		var detail = await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlB, id));
		Assert.Equal(Missing(id), detail.Message);
		var pdf = await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, s => s.GetPdfAsync(id)));
		Assert.Equal(Missing(id), pdf.Message);
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, id));
		Assert.Empty(Db.Pdf.Rendered);
	}

	[Fact]
	public async Task BR_ACC_003_a_report_about_senior_staff_is_hidden_from_a_team_lead_and_from_an_om_peer()
	{
		var aboutStl = await CreateIdAsync(TlA, Agent10);
		var aboutOm = await CreateIdAsync(Admin, Agent11);
		Ovr.Senior[Agent10] = [AccessTypeCodes.SeniorTeamLead];
		Ovr.Senior[Agent11] = [AccessTypeCodes.OperationsManager];

		var tl = await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlA, aboutStl));
		Assert.Equal(Missing(aboutStl), tl.Message);
		Assert.DoesNotContain(aboutStl, (await As(TlA, s => s.GetTableAsync(new OvrTableRequest { Length = 10 }))).Data!.Data.Select(r => r.Id));
		var om = await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlB, aboutOm, AccessTypeCodes.OperationsManager));
		Assert.Equal(Missing(aboutOm), om.Message);
		Assert.DoesNotContain(aboutOm,
			(await As(TlB, s => s.GetTableAsync(new OvrTableRequest { Length = 10 }), AccessTypeCodes.OperationsManager)).Data!.Data.Select(r => r.Id));
		Assert.Equal(aboutStl, (await DetailAsync(Admin, aboutStl)).Id);
	}

	[Fact]
	public async Task BR_ACC_001_the_table_and_my_records_list_only_reachable_reports()
	{
		var mine = await CreateIdAsync(TlA, Agent10);
		var other = await CreateIdAsync(TlB, Agent20);

		var tlA = (await As(TlA, s => s.GetTableAsync(new OvrTableRequest { Length = 10 }))).Data!;
		Assert.Equal([mine], tlA.Data.Select(r => r.Id));
		Assert.Equal(("First10 Last10", "First2 Last2"), (tlA.Data[0].EmployeeName, tlA.Data[0].EvaluatorName));
		var admin = (await As(Admin, s => s.GetTableAsync(new OvrTableRequest { Length = 10 }))).Data!;
		Assert.Equal(2, admin.RecordsTotal);
		Assert.Equal(new OvrDashboardSummaryDto { Records = 2, Pending = 2, Completed = 0 },
			(await As(Admin, s => s.GetDashboardSummaryAsync(new OvrDashboardSummaryRequest()))).Data);

		Assert.Equal([other], (await As(Agent20, s => s.GetMineAsync())).Data!.Select(r => r.Id));
		Assert.Empty((await As(Agent11, s => s.GetMineAsync())).Data!);
	}

	[Fact]
	public async Task BR_SIG_008_acknowledge_with_a_stale_version_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var seen = Ovr.Version(id);
		Db.SetNow(Now.AddMinutes(1));
		await UpdateAsync(TlA, id, Edit());

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id, version: seen));
		Assert.Equal(RecordVersion.ChangedMessage, error.Message);
		Assert.Equal(0, Count("Signatures", $"ReportId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_002_an_edit_loaded_before_the_employee_signs_and_saved_after_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		Db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("<p>Discussed the incident.</p>", Column(id, "DiscussionSummary"));
		Assert.Equal(1, Count("Signatures", $"ReportId = {id} AND Role = 'Employee'"));
	}

	[Fact]
	public async Task BR_SIG_002_the_creator_edits_until_the_employee_signs_and_names_are_copied_again()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		Db.Exec($"UPDATE ovr.SanctionTypes SET SanctionName = 'Written Warning v2' WHERE SanctionTypeId = {Written}");

		var edited = (await UpdateAsync(TlA, id, Edit())).Data!;

		Assert.Equal("<p>Edited discussion.</p>", edited.DiscussionSummary);
		Assert.Equal(["Written Warning v2"], edited.Sanctions.Select(s => s.SanctionName)); // BR-OVR-005: copied on save
		Assert.Equal(1, Count("SanctionRecords", $"ReportId = {id}"));
		Assert.Equal(TlA.ToString(), Column(id, "UpdatedBy"));
	}

	[Fact]
	public async Task Ovr_dashboard_business_unit_filter_uses_the_roster_team()
	{
		// ISS-001 / ADR 0011 section 6: Business Unit = the Team Roster team (500 holds Agent10), not the HRIS team (100).
		var a = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlB, Agent20);

		var byRoster = (await As(Admin, s => s.GetTableAsync(new OvrTableRequest { Length = 50, BusinessUnitId = RosterAlpha }))).Data!;
		Assert.Equal([a], byRoster.Data.Select(r => r.Id));
		Assert.Empty((await As(Admin, s => s.GetTableAsync(new OvrTableRequest { Length = 50, BusinessUnitId = AlphaTeam }))).Data!.Data);
	}
}
