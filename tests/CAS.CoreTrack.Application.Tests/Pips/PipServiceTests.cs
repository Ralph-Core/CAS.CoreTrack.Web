using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Pips;
using static CAS.CoreTrack.Application.Tests.Pips.PipDb;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>
/// PipService and PipDocumentService on SQLite (see <see cref="PipDb"/>): the review length (BR-PIP-001), the issues
/// and the form (BR-PIP-002), the saved department (BR-PIP-007), delete (BR-PIP-008), edit until signed (BR-SIG-002),
/// the acknowledgement, the lists, the caller's flags and the BR-ACC / BR-SIG set of the Coaching slice. Check-ins
/// are in <see cref="PipCheckInServiceTests"/>, Home in <see cref="PipHomeSourcesTests"/>. Each call is its own request.
/// </summary>
public sealed class PipServiceTests : PipTestBase
{
	// ---- BR-PIP-001: review length -------------------------------------------------------------

	[Fact]
	public async Task BR_PIP_001_review_length_is_computed_by_the_server_and_recomputed_on_edit()
	{
		var created = (await CreateAsync(TlA, NewPip(Agent10))).Data!;
		Assert.Equal(1.57m, created.ReviewLength);   // 2026-12-01..11 = 11 days, not 2 weeks
		Assert.Equal("1.57", Column(created.Id, "ReviewLength"));

		// BR-SIG-002: the creator edits the period before the employee signs; the length follows.
		var edited = (await UpdateAsync(TlA, created.Id, Edit(new DateOnly(2026, 12, 14)))).Data!;
		Assert.Equal(2.00m, edited.ReviewLength);
		Assert.Equal((PeriodStart, new DateOnly(2026, 12, 14)), (edited.PeriodStart, edited.PeriodEnd));
	}

	// ---- BR-PIP-002: issues ------------------------------------------------------------------------

	[Fact]
	public async Task BR_PIP_002_new_pip_has_four_issues()
	{
		// The form offers four empty cards (ruling R8) ...
		var form = (await As(TlA, s => s.GetFormAsync())).Data!;
		Assert.Equal(4, form.DefaultIssueCount);
		Assert.Equal(20, form.MaxIssues);

		// ... and the card count is the user's: 1 and 6 complete issues are both saved as they are.
		var one = (await CreateAsync(TlA, NewPip(Agent10, Issue("Only one")))).Data!;
		Assert.Equal(["<p>Only one</p>"], one.Issues.Select(i => i.Issue));

		var six = (await CreateAsync(TlA, NewPip(Agent11,
			Enumerable.Range(1, 6).Select(n => Issue($"Issue {n}", $"Detail {n}")).ToArray()))).Data!;
		Assert.Equal(Enumerable.Range(1, 6).Select(n => $"<p>Issue {n}</p>"), six.Issues.Select(i => i.Issue));
		Assert.Equal(6, Count("Issues", $"SessionId = {six.Id}"));
		Assert.Equal(6, Count("Issues", $"SessionId = {six.Id} AND CreatedAt = '2026-12-03 10:00:00'")); // D6
	}

	[Fact]
	public async Task BR_PIP_002_half_filled_issue_row_is_400_and_fully_empty_rows_are_dropped()
	{
		// Quill's empty editor is "<p><br></p>": a row with an Issue and that as its details is half-filled.
		var half = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewPip(Agent10, Issue(), Issue("Missing details", "<p><br></p>"))));
		Assert.Equal([PipMessages.IssueDetailsRequired], half.Errors["Issues[1].IssueDetails"]);
		Assert.Single(half.Errors);

		var noIssue = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewPip(Agent10, Issue("<p><br></p>", null), Issue("", "  "))));
		Assert.Equal([PipMessages.AtLeastOneIssue], noIssue.Errors["Issues"]);
		Assert.Equal(0, Count("Sessions"));
		Assert.Equal(0, Count("Signatures"));

		// A fully empty card is dropped; an image-only field is content (the old IsHtmlEmpty).
		var image = $"<p><img src=\"{Png}\"></p>";
		var saved = (await CreateAsync(TlA, NewPip(Agent10, Issue("First"), Issue("<p><br></p>", "<p><br></p>"),
			Issue(image, "Screenshot of the queue")))).Data!;
		Assert.Equal(2, saved.Issues.Count);
		Assert.Contains("<img", saved.Issues[1].Issue);
	}

	[Fact]
	public async Task BR_SCR_007_pattern_issues_are_sanitised_and_hostile_markup_refused()
	{
		var created = (await CreateAsync(TlA, NewPip(Agent10, Issue("<p>Late <strong>twice</strong></p>", "x")))).Data!;
		Assert.Equal("<p>Late <strong>twice</strong></p>", created.Issues[0].Issue);

		var hostile = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewPip(Agent11, Issue(), Issue("<p>Late</p><script>alert(1)</script>", "x"))));
		Assert.Equal([PipMessages.Issue.Unsupported], hostile.Errors["Issues[1].Issue"]);

		var img = $"<img src=\"{Png}\">";
		var tooMany = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewPip(Agent11,
			Issue("x", "<p>" + string.Concat(Enumerable.Repeat(img, 7)) + "</p>"))));
		Assert.Equal(["Performance issue detail can hold at most 6 images."], tooMany.Errors["Issues[0].IssueDetails"]);
	}

	// ---- BR-PIP-007: department and titles ----------------------------------------------------------

	[Fact]
	public async Task BR_PIP_007_department_saved_at_create_and_not_changed_by_an_edit()
	{
		var created = (await CreateAsync(Admin, NewPip(Agent20))).Data!;
		Assert.Equal((OtherDepartment, "Department7"), (created.DepartmentId, created.DepartmentName));
		Assert.Equal(("Position20", "Team Lead", "Operations Manager"), (created.PositionTitle, created.L1PositionTitle, created.L2PositionTitle));
		Assert.Equal(("First2 Last2", "First1 Last1"), (created.L1ManagerName, created.L2ManagerName));

		// HRIS moves the employee and renames the positions: the department stays, the titles are refreshed on edit.
		Db.Exec("UPDATE app.OperationEmployeeView SET DepartmentId = 19, DepartmentName = 'Department19', Position = 'Senior Agent' WHERE EmployeeId = 20");
		Db.Exec("UPDATE app.OperationEmployeeView SET Position = 'Team Lead II' WHERE EmployeeId = 2");
		var edited = (await UpdateAsync(Admin, created.Id, Edit())).Data!;

		Assert.Equal((OtherDepartment, "Department7"), (edited.DepartmentId, edited.DepartmentName));
		Assert.Equal(("Senior Agent", "Team Lead II"), (edited.PositionTitle, edited.L1PositionTitle));
		Assert.Equal(("7", "Department7"), (Column(created.Id, "DepartmentId"), Column(created.Id, "DepartmentName")));
	}

	[Fact]
	public async Task BR_PIP_007_an_unknown_manager_is_400_and_nothing_is_saved()
	{
		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			CreateAsync(TlA, NewPip(Agent10) with { L2ManagerId = 999 }));

		Assert.Equal([PipMessages.L2ManagerUnknown], error.Errors["L2ManagerId"]);
		Assert.Equal(0, Count("Sessions"));
	}

	// ---- BR-SIG / BR-ACC (the Coaching set) -------------------------------------------------------------

	[Fact]
	public async Task BR_SIG_001_create_is_pending_with_the_supervisor_signature()
	{
		var created = (await CreateAsync(TlA, NewPip(Agent10))).Data!;

		Assert.Equal(RecordStatus.Pending, created.Status);
		Assert.False(created.IsSignedByEmployee);
		Assert.Equal((TlA, TlA, Now, Now), (created.CreatedBy, created.SupervisorId, created.CreatedAt, created.Version));
		Assert.Equal(("First10 Last10", "First2 Last2", "RosterAlpha"), (created.EmployeeName, created.SupervisorName, created.BusinessUnit));
		var signature = Assert.Single(created.Signatures);
		Assert.Equal((PipSigning.Supervisor, (int?)TlA, Now, Png), (signature.Role, signature.SignedByEmployeeId, signature.SignedAt, signature.Signature));
		Assert.Equal("Supervisor", Db.Text($"SELECT Role FROM pip.Signatures WHERE SessionId = {created.Id}"));
		Assert.Equal(("Pending", "0", TlA.ToString()), (Column(created.Id, "Status"), Column(created.Id, "IsDeleted"), Column(created.Id, "CreatedBy")));
		Assert.Null(Column(created.Id, "StatusId")); // ruling R1: never written
	}

	[Fact]
	public async Task BR_SIG_002_pip_edit_after_the_employee_signs_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		// The creator and an Admin alike, even with a refused body (the lock wins over the 400).
		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));
		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(Admin, id, Edit(null, Issue("x", "<p><br></p>"))));

		Assert.Equal("<p>Late logins</p>", Db.Text($"SELECT Issue FROM pip.Issues WHERE SessionId = {id}"));
		Assert.Equal(1, Count("Issues", $"SessionId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_002_tl_cannot_edit_or_delete_another_creators_pip_admin_can_edit_pending()
	{
		var id = await CreateIdAsync(Admin, Agent10); // in TlA's team, written by Admin

		await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));

		var edited = (await UpdateAsync(Admin, id, Edit(null, Issue("By admin", "Detail"), Issue("Second", "Detail 2")))).Data!;
		Assert.Equal(["<p>By admin</p>", "<p>Second</p>"], edited.Issues.Select(i => i.Issue)); // the set is replaced
		Assert.Equal(2, Count("Issues", $"SessionId = {id}"));
		Assert.Equal(new DateOnly(2027, 1, 31), edited.SecondMonthEndReview);
		Assert.Equal(Admin.ToString(), Column(id, "UpdatedBy"));
	}

	[Fact]
	public async Task BR_ACC_004_cannot_create_about_self()
	{
		await Assert.ThrowsAsync<ConflictException>(() => CreateAsync(TlA, NewPip(TlA)));
		await Assert.ThrowsAsync<ConflictException>(() => CreateAsync(Admin, NewPip(Admin)));

		Assert.Equal(0, Count("Sessions"));
		Assert.Equal(0, Count("Signatures"));
	}

	[Fact]
	public async Task BR_ACC_002_only_the_subject_acknowledges()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		// TlA sees the PIP but is not the employee: 409. Agent11 cannot see it: 404.
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(TlA, id));
		Assert.Equal(Missing(id), (await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent11, id))).Message);
		Assert.Equal(0, Count("Signatures", $"SessionId = {id} AND Role = 'Employee'"));

		Assert.True((await AcknowledgeAsync(Agent10, id)).IsSuccess);
		var detail = await DetailAsync(Agent10, id);
		Assert.Equal(RecordStatus.Completed, detail.Status); // BR-PIP-004: signed, no check-in
		var employee = Assert.Single(detail.Signatures, g => g.Role == PipSigning.Employee);
		Assert.Equal(((int?)Agent10, Now), (employee.SignedByEmployeeId, employee.SignedAt));
	}

	[Fact]
	public async Task BR_ACC_001_hr_reaches_no_pip()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		// Decision #2 = D2: HR's reach in EmployeeRecord is None, so every PIP is the missing-record 404.
		Assert.Equal(Missing(id), (await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, id))).Message);
		Assert.Empty((await As(Hr, s => s.GetTableAsync(new PipTableRequest { Length = 10 }))).Data!.Data);
		await Assert.ThrowsAsync<NotFoundException>(() => CreateAsync(Hr, NewPip(Agent10)));
		Assert.Equal(1, Count("Sessions"));
	}

	[Fact]
	public async Task BR_ACC_005_other_team_returns_404()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);

		var thrown = new List<NotFoundException>
		{
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => UpdateAsync(TlB, id, Edit())),
			await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.DeleteAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetPdfAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Agent20, id)),
		};
		Assert.All(thrown, e => Assert.Equal(Missing(id), e.Message));

		var checkIn = new List<NotFoundException>
		{
			await Assert.ThrowsAsync<NotFoundException>(() => AddCheckInAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => UpdateCheckInAsync(TlB, id, checkInId)),
			await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeCheckInAsync(TlB, id, checkInId)),
			await Assert.ThrowsAsync<NotFoundException>(() => DeleteCheckInAsync(TlB, id, checkInId)),
		};
		Assert.Equal(Missing(id), checkIn[0].Message);
		Assert.All(checkIn.Skip(1), e => Assert.Equal(MissingCheckIn(checkInId), e.Message));

		var table = await As(TlB, s => s.GetTableAsync(new PipTableRequest { Length = 50 }));
		Assert.Empty(table.Data!.Data);
		Assert.Equal(0, table.Data.RecordsTotal);
		Assert.Empty(Db.Pdf.Rendered);
		Assert.Equal(1, Count("WeeklyCheckInLogs"));
		Assert.Equal(0, Count("WeeklyCheckInLogs", "IsDeleted = 1 OR UpdatedAt IS NOT NULL"));
	}

	[Fact]
	public async Task BR_SIG_006_second_employee_signature_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(1, Count("Signatures", $"SessionId = {id} AND Role = 'Employee'"));
	}

	[Fact]
	public async Task BR_SIG_006_double_acknowledgement_race_stores_one_signature()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var version = Pip.Version(id);
		// Request B acknowledges between request A's read (unsigned) and A's write.
		Db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id, version);

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id, version));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(1, Count("Signatures", $"SessionId = {id} AND Role = 'Employee'"));
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task BR_SIG_001_acknowledge_with_a_stale_version_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var opened = (await DetailAsync(Agent10, id)).Version;

		Db.SetNow(Now.AddMinutes(5));
		await UpdateAsync(TlA, id, Edit());

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id, opened));
		Assert.Equal(RecordVersion.ChangedMessage, error.Message);
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, Count("Signatures", $"SessionId = {id} AND Role = 'Employee'"));

		Assert.True((await AcknowledgeAsync(Agent10, id, (await DetailAsync(Agent10, id)).Version)).IsSuccess);
	}

	[Fact]
	public async Task BR_SIG_002_edit_loaded_before_signing_and_saved_after_is_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		Db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => UpdateAsync(TlA, id, Edit()));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("<p>Late logins</p>", Db.Text($"SELECT Issue FROM pip.Issues WHERE SessionId = {id}"));
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task SEC_M4_an_edit_committed_between_the_acknowledgements_read_and_its_save_is_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		Db.BeforeNextSave = async () =>
		{
			Db.SetNow(Now.AddMinutes(1));
			await UpdateAsync(TlA, id, Edit());
		};

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, Count("Signatures", $"SessionId = {id} AND Role = 'Employee'"));
	}

	[Fact]
	public async Task BR_SIG_007_acknowledgement_loaded_before_a_delete_and_saved_after_is_refused()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		Db.BeforeNextSave = () => As(Admin, s => s.DeleteAsync(id));

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(("1", "Pending"), (Column(id, "IsDeleted"), Column(id, "Status")));
		Assert.Equal(0, Count("Signatures", $"SessionId = {id} AND Role = 'Employee'"));
	}

	// ---- BR-PIP-008: delete ---------------------------------------------------------------------------

	[Fact]
	public async Task BR_PIP_008_delete_follows_role_table()
	{
		// DL/STL/TL: their own, only while the employee has not signed the PIP.
		var signed = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, signed);
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(signed)));
		Assert.Equal("0", Column(signed, "IsDeleted"));

		// Another creator's PIP: 409 for a TL, unsigned or not.
		var byAdmin = await CreateIdAsync(Admin, Agent11);
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(byAdmin)));

		// Admin, OM and BPM: any PIP, even signed (soft).
		foreach (var code in new[] { AccessTypeCodes.Admin, AccessTypeCodes.OperationsManager, AccessTypeCodes.BusinessProcessManager })
		{
			var id = await CreateIdAsync(TlA, Agent10);
			await AcknowledgeAsync(Agent10, id);
			Assert.True((await As(Admin, s => s.DeleteAsync(id), code)).IsSuccess);
			Assert.Equal("1", Column(id, "IsDeleted"));
		}

		// The creator deletes an unsigned PIP; its check-ins are kept but no longer reachable.
		var own = await CreateIdAsync(TlA, Agent11);
		var checkInId = await AddCheckInIdAsync(TlA, own);
		Assert.True((await As(TlA, s => s.DeleteAsync(own))).IsSuccess);

		Assert.Equal("1", Column(own, "IsDeleted"));
		Assert.Equal(1, Count("WeeklyCheckInLogs", $"SessionId = {own} AND IsDeleted = 0"));
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Admin, own));
		Assert.Equal(MissingCheckIn(checkInId),
			(await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeCheckInAsync(Agent11, own, checkInId))).Message);
		await Assert.ThrowsAsync<NotFoundException>(() => UpdateCheckInAsync(Admin, own, checkInId));
	}

	[Fact]
	public async Task BR_PIP_008_tl_creator_cannot_delete_an_unsigned_pip_holding_an_employee_signed_check_in()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var signedCheckIn = await AddCheckInIdAsync(TlA, id);
		await AddCheckInIdAsync(TlA, id); // a second one, unsigned
		await AcknowledgeCheckInAsync(Agent10, id, signedCheckIn);

		// The PIP itself is unsigned, so its edit stays open (R9) ...
		var detail = await DetailAsync(TlA, id);
		Assert.Equal((false, true, false), (detail.IsSignedByEmployee, detail.CanEdit, detail.CanDelete));
		Assert.True((await UpdateAsync(TlA, id, Edit())).IsSuccess);

		// ... but the delete rule counts the employee-signed check-in: 409 for the DL/STL/TL creator.
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));
		Assert.Equal("0", Column(id, "IsDeleted"));

		// Admin/OM/BPM: any, even signed.
		Assert.True((await DetailAsync(Admin, id)).CanDelete);
		Assert.True((await As(Admin, s => s.DeleteAsync(id))).IsSuccess);
		Assert.Equal("1", Column(id, "IsDeleted"));
	}

	[Fact]
	public async Task BR_PIP_008_tl_creator_deletes_an_unsigned_pip_whose_check_ins_are_unsigned_or_deleted()
	{
		// Only unsigned check-ins: 200.
		var unsigned = await CreateIdAsync(TlA, Agent10);
		await AddCheckInIdAsync(TlA, unsigned);
		await AddCheckInIdAsync(TlA, unsigned);
		Assert.True((await DetailAsync(TlA, unsigned)).CanDelete);
		Assert.True((await As(TlA, s => s.DeleteAsync(unsigned))).IsSuccess);
		Assert.Equal("1", Column(unsigned, "IsDeleted"));

		// An employee-signed check-in that an Admin deleted is no longer live, so it no longer counts.
		var id = await CreateIdAsync(TlA, Agent11);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		await AcknowledgeCheckInAsync(Agent11, id, checkInId);
		await DeleteCheckInAsync(Admin, id, checkInId);
		Assert.True((await DetailAsync(TlA, id)).CanDelete);
		Assert.True((await As(TlA, s => s.DeleteAsync(id))).IsSuccess);
	}

	[Fact]
	public async Task BR_PIP_008_list_rows_flag_an_employee_signature_on_the_pip_or_a_live_check_in()
	{
		var none = await CreateIdAsync(TlA, Agent10);
		await AddCheckInIdAsync(TlA, none);

		var pipSigned = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, pipSigned);

		var checkInSigned = await CreateIdAsync(TlA, Agent10);
		var signed = await AddCheckInIdAsync(TlA, checkInSigned);
		await AcknowledgeCheckInAsync(Agent10, checkInSigned, signed);

		var deletedSigned = await CreateIdAsync(TlA, Agent10);
		var removed = await AddCheckInIdAsync(TlA, deletedSigned);
		await AcknowledgeCheckInAsync(Agent10, deletedSigned, removed);
		await DeleteCheckInAsync(Admin, deletedSigned, removed);

		var expected = new Dictionary<int, bool> { [none] = false, [pipSigned] = true, [checkInSigned] = true, [deletedSigned] = false };

		var table = (await As(TlA, s => s.GetTableAsync(new PipTableRequest { Length = 10 }))).Data!;
		Assert.Equal(expected, table.Data.ToDictionary(r => r.Id, r => r.HasEmployeeSignature));
		var mine = (await As(Agent10, s => s.GetMineAsync())).Data!;
		Assert.Equal(expected, mine.ToDictionary(r => r.Id, r => r.HasEmployeeSignature));
	}

	// ---- SEC L1: the L1 / L2 managers ----------------------------------------------------------------

	[Fact]
	public async Task SEC_L1_a_manager_outside_the_picker_set_is_400_and_nothing_is_saved()
	{
		// Agent11 is a known employee but not a Team Lead or Manager.
		var l1 = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewPip(Agent10) with { L1ManagerId = Agent11 }));
		Assert.Equal([PipMessages.L1ManagerNotOffered], l1.Errors["L1ManagerId"]);

		// An inactive Team Lead has left the picker too.
		Db.Exec("UPDATE app.OperationEmployeeView SET IsActive = 0 WHERE EmployeeId = 3");
		var l2 = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(TlA, NewPip(Agent10) with { L2ManagerId = TlB }));
		Assert.Equal([PipMessages.L2ManagerNotOffered], l2.Errors["L2ManagerId"]);

		Assert.Equal(0, Count("Sessions"));
	}

	[Fact]
	public async Task SEC_L1_the_subject_as_their_own_manager_is_400()
	{
		// TlB is in the picker set, but is the PIP's subject here.
		var l1 = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(Admin, NewPip(TlB) with { L1ManagerId = TlB }));
		Assert.Equal([PipMessages.L1ManagerIsSubject], l1.Errors["L1ManagerId"]);
		var l2 = await Assert.ThrowsAsync<ValidationException>(() => CreateAsync(Admin, NewPip(TlB) with { L2ManagerId = TlB }));
		Assert.Equal([PipMessages.L2ManagerIsSubject], l2.Errors["L2ManagerId"]);

		Assert.Equal(0, Count("Sessions"));
	}

	[Fact]
	public async Task SEC_L1_an_unchanged_migrated_manager_is_kept_on_edit_a_changed_one_is_checked()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		// Migrated shapes: the L1 has since left the picker set (no longer a Team Lead) and the L2 is the subject.
		Db.Exec("UPDATE app.OperationEmployeeView SET Position = 'Senior Agent' WHERE EmployeeId = 2");
		Db.Exec($"UPDATE pip.Sessions SET L2ManagerId = {Agent10} WHERE SessionId = {id}");

		var kept = (await UpdateAsync(TlA, id, Edit() with { L2ManagerId = Agent10 })).Data!;
		Assert.Equal((TlA, (int?)Agent10), (kept.L1ManagerId!.Value, kept.L2ManagerId));
		Assert.Equal("Senior Agent", kept.L1PositionTitle);

		// A changed value meets the create rule.
		var l1 = await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(TlA, id, Edit() with { L1ManagerId = Agent11, L2ManagerId = Agent10 }));
		Assert.Equal([PipMessages.L1ManagerNotOffered], l1.Errors["L1ManagerId"]);
		var l2 = await Assert.ThrowsAsync<ValidationException>(() => UpdateAsync(TlA, id, Edit() with { L2ManagerId = Agent11 }));
		Assert.Equal([PipMessages.L2ManagerNotOffered], l2.Errors["L2ManagerId"]);
		Assert.True((await UpdateAsync(TlA, id, Edit() with { L2ManagerId = Admin })).IsSuccess);
	}

	// ---- lists, flags, form, pickers, PDF ----------------------------------------------------------------

	[Fact]
	public async Task BR_ACC_001_table_and_tiles_are_scoped_and_filtered()
	{
		var a = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlA, Agent11);
		await CreateIdAsync(TlB, Agent20);
		var deleted = await CreateIdAsync(TlA, Agent11);
		await As(TlA, s => s.DeleteAsync(deleted));
		await AcknowledgeAsync(Agent10, a);

		var mine = (await As(TlA, s => s.GetTableAsync(new PipTableRequest { Length = 10, SortColumn = "EmployeeName" }))).Data!;
		Assert.Equal(["First10 Last10", "First11 Last11"], mine.Data.Select(r => r.EmployeeName));
		Assert.Equal(2, mine.RecordsTotal);
		Assert.Equal(("Position10", "Department19", Now, "Completed", (int?)TlA, "First2 Last2"),
			(mine.Data[0].EmployeePosition, mine.Data[0].DepartmentName, mine.Data[0].ReportDate, mine.Data[0].Status,
				mine.Data[0].EvaluatorId, mine.Data[0].EvaluatorName));

		var other = (await As(Admin, s => s.GetTableAsync(new PipTableRequest { Length = 10, DepartmentId = OtherDepartment }))).Data!;
		Assert.Equal([Agent20], other.Data.Select(r => r.EmployeeId));
		var team = (await As(Admin, s => s.GetTableAsync(new PipTableRequest { Length = 10, BusinessUnitId = RosterAlpha }))).Data!;
		Assert.Equal(2, team.RecordsTotal);
		var searched = (await As(Admin, s => s.GetTableAsync(new PipTableRequest { Length = 10, Search = "Last11" }))).Data!;
		Assert.Equal([Agent11], searched.Data.Select(r => r.EmployeeId));

		var tiles = (await As(TlA, s => s.GetDashboardSummaryAsync(new PipDashboardSummaryRequest()))).Data!;
		Assert.Equal((2, 1, 1), (tiles.Records, tiles.Pending, tiles.Completed)); // the deleted PIP counts nowhere
		var adminTiles = (await As(Admin, s => s.GetDashboardSummaryAsync(new PipDashboardSummaryRequest { DepartmentId = Sfr3Department }))).Data!;
		Assert.Equal((2, 1, 1), (adminTiles.Records, adminTiles.Pending, adminTiles.Completed));
	}

	[Fact]
	public async Task Mine_lists_only_pips_about_me_in_every_status()
	{
		var first = await CreateIdAsync(TlA, Agent10);
		Db.SetNow(Now.AddDays(1));
		var second = await CreateIdAsync(Admin, Agent10);
		await CreateIdAsync(TlA, Agent11);
		await AcknowledgeAsync(Agent10, first);

		var mine = (await As(Agent10, s => s.GetMineAsync())).Data!;

		Assert.Equal([second, first], mine.Select(r => r.Id));
		Assert.Equal(["Pending", "Completed"], mine.Select(r => r.Status));
	}

	[Fact]
	public async Task Detail_flags_follow_the_rules_the_endpoints_enforce()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		var creator = await DetailAsync(TlA, id);
		Assert.Equal((true, true, true, false), (creator.CanEdit, creator.CanDelete, creator.CanAddCheckIn, creator.CanAcknowledge));
		var subject = await DetailAsync(Agent10, id);
		Assert.Equal((false, false, false, true), (subject.CanEdit, subject.CanDelete, subject.CanAddCheckIn, subject.CanAcknowledge));
		var admin = await DetailAsync(Admin, id);
		Assert.Equal((true, true, true, false), (admin.CanEdit, admin.CanDelete, admin.CanAddCheckIn, admin.CanAcknowledge));

		// Signed: the creator may no longer edit or delete the PIP, but still adds check-ins (BR-PIP-005).
		await AcknowledgeAsync(Agent10, id);
		var afterSigning = await DetailAsync(TlA, id);
		Assert.Equal((false, false, true), (afterSigning.CanEdit, afterSigning.CanDelete, afterSigning.CanAddCheckIn));
		Assert.Equal((false, true), ((await DetailAsync(Admin, id)).CanEdit, (await DetailAsync(Admin, id)).CanDelete));
		Assert.False((await DetailAsync(Agent10, id)).CanAcknowledge);

		// A Team Lead who only holds pip.view sees no write flag.
		await using var request = Db.RequestWithPermissions(TlA, ["pip.view"]);
		var service = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IPipService>(request.ServiceProvider);
		var viewOnly = (await service.GetByIdAsync(id)).Data!;
		Assert.Equal((false, false, false), (viewOnly.CanEdit, viewOnly.CanDelete, viewOnly.CanAddCheckIn));
	}

	[Fact]
	public async Task Form_lists_the_active_review_objectives_in_order()
	{
		Db.Exec("UPDATE pip.ReviewObjectives SET DisplayOrder = 0 WHERE ObjectiveId = 6");

		var form = (await As(Agent10, s => s.GetFormAsync())).Data!;

		Assert.Equal([6, 1, 2, 3, 4, 5], form.ReviewObjectives.Select(o => o.ObjectiveId)); // the retired 7 is not offered
		Assert.Equal("Process Compliance", form.ReviewObjectives[0].Name);
	}

	[Fact]
	public async Task Managers_lists_active_operations_team_leads_and_managers_by_name()
	{
		Db.Exec("UPDATE app.OperationEmployeeView SET Position = 'Team Lead' WHERE EmployeeId = 2");
		Db.Exec("UPDATE app.OperationEmployeeView SET Position = 'Operations Manager' WHERE EmployeeId = 1");
		Db.Exec("UPDATE app.OperationEmployeeView SET Position = 'Team Lead', IsActive = 0 WHERE EmployeeId = 3");

		var managers = (await As(TlA, s => s.GetManagersAsync())).Data!;

		Assert.Equal([(Admin, "First1 Last1"), (TlA, "First2 Last2")], managers.Select(m => (m.Id, m.Name)));
	}

	[Fact]
	public void The_dropdowns_use_the_roster_picker_with_the_pip_policy()
	{
		// PipsController's dropdowns/* call IRosterPickerService with PipReader.Policy. The Scorecard picker tests pin
		// ScorecardReader.Policy, so they speak for PIP only while the two are the same policy
		// (both readers are internal, hence reflection).
		static object Policy(string reader) =>
			typeof(IPipService).Assembly.GetType($"CAS.CoreTrack.Application.Features.{reader}", throwOnError: true)!
				.GetField("Policy", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)!.GetValue(null)!;

		Assert.Same(Policy("Scorecards.ScorecardReader"), Policy("Pips.PipReader"));
		Assert.Same(ScopePolicies.EmployeeRecord, Policy("Pips.PipReader"));
	}

	[Fact]
	public async Task Pdf_renders_the_pip_with_its_live_check_ins_in_order_and_is_named_after_the_id()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var first = await AddCheckInIdAsync(TlA, id);
		Db.SetNow(Now.AddDays(7));
		var second = await AddCheckInIdAsync(TlA, id);
		var removed = await AddCheckInIdAsync(TlA, id);
		await DeleteCheckInAsync(TlA, id, removed);

		var pdf = await Docs(Agent10, d => d.GetPdfAsync(id));

		Assert.Equal($"PIP-{id}.pdf", pdf.FileName);
		var (template, model) = Assert.Single(Db.Pdf.Rendered);
		Assert.Equal(PipDocumentService.PdfTemplate, template);
		var document = Assert.IsType<PipDocumentModel>(model);
		Assert.Equal(id, document.Pip.Id);
		Assert.Equal([first, second], document.Pip.CheckIns.Select(c => c.CheckInId));
		Assert.Equal(["Quality", "Productivity", "Attendance", "Behaviour", "Communication", "Process Compliance"],
			document.Pip.CheckIns[0].Notes.Select(n => n.ObjectiveName));
	}

	[Fact]
	public async Task Pip_dashboard_business_unit_filter_uses_the_roster_team()
	{
		// ISS-001 / ADR 0011 section 6: Business Unit = the Team Roster team (500 holds Agent10), not the HRIS team (100).
		var a = await CreateIdAsync(TlA, Agent10);
		await CreateIdAsync(TlB, Agent20);

		var byRoster = (await As(Admin, s => s.GetTableAsync(new PipTableRequest { Length = 50, BusinessUnitId = RosterAlpha }))).Data!;
		Assert.Equal([Agent10], byRoster.Data.Select(r => r.EmployeeId));
		Assert.Empty((await As(Admin, s => s.GetTableAsync(new PipTableRequest { Length = 50, BusinessUnitId = AlphaTeam }))).Data!.Data);
	}
}
