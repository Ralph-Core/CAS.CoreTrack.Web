using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.Pips;
using static CAS.CoreTrack.Application.Tests.Pips.PipDb;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>
/// PipCheckInService on SQLite: the notes per objective (BR-PIP-003), completion (BR-PIP-004), who adds, edits and
/// signs (BR-PIP-005), the separate signatures (BR-PIP-006) and check-in delete (BR-PIP-008), with the races R2 guards.
/// </summary>
public sealed class PipCheckInServiceTests : PipTestBase
{
	// ---- BR-PIP-003: a note per objective ------------------------------------------------------

	[Fact]
	public async Task BR_PIP_003_each_objective_needs_a_note()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		// Five of the six active objectives: refused, keyed to the missing one, nothing saved.
		var missing = await Assert.ThrowsAsync<ValidationException>(() =>
			AddCheckInAsync(TlA, id, NewCheckIn(AllNotes().Take(5).ToArray())));
		Assert.Equal([PipMessages.ObjectiveMissing], missing.Errors[$"Notes.{Objective6}"]);
		Assert.Single(missing.Errors);

		// An empty editor ("<p><br></p>") is no note.
		var empty = await Assert.ThrowsAsync<ValidationException>(() =>
			AddCheckInAsync(TlA, id, NewCheckIn([.. AllNotes().Where(n => n.ObjectiveId != 3), Note(3, "<p><br></p>")])));
		Assert.Equal([PipMessages.NoteRequired], empty.Errors["Notes.3"]);
		Assert.Equal(0, Count("WeeklyCheckInLogs"));
		Assert.Equal(0, Count("ReviewObjectiveRecords"));
		Assert.Equal(0, Count("WeeklyCheckInSignatures"));

		// All six, the four dates and the manager signature: saved, the manager is the caller and the employee the
		// PIP's subject, each objective's name copied onto its note.
		var detail = (await AddCheckInAsync(TlA, id)).Data!;
		var checkIn = Assert.Single(detail.CheckIns);
		Assert.Equal(((int?)TlA, "First2 Last2"), (checkIn.ManagerId, checkIn.ManagerName));
		Assert.Equal(Agent10.ToString(), CheckInColumn(checkIn.CheckInId, "EmployeeId"));
		Assert.Equal(TlA.ToString(), CheckInColumn(checkIn.CheckInId, "CreatedBy")); // ADR 0010
		Assert.Equal((new DateOnly(2026, 12, 8), new DateOnly(2026, 12, 9), new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 7)),
			(checkIn.CheckInDate, checkIn.WeeklyCheckoutDate, checkIn.EvaluationStart, checkIn.EvaluationEnd));
		Assert.Equal("2026-12-08 00:00:00", CheckInColumn(checkIn.CheckInId, "CheckInDate")); // stored as a midnight DATETIME
		Assert.Equal(ActiveObjectives, checkIn.Notes.Select(n => n.ObjectiveId));
		Assert.Equal("<p>Note on objective 1</p>", checkIn.Notes[0].Notes);
		Assert.Equal(6, Count("ReviewObjectiveRecords", $"SessionId = {id} AND ObjectiveName IS NOT NULL AND CreatedAt = '2026-12-03 10:00:00'"));
		Assert.Equal("Quality", Db.Text("SELECT ObjectiveName FROM pip.ReviewObjectiveRecords WHERE ObjectiveId = 1"));
	}

	[Fact]
	public async Task BR_PIP_003_the_objective_set_must_be_the_active_set()
	{
		var id = await CreateIdAsync(TlA, Agent10);

		var unknown = await Assert.ThrowsAsync<ValidationException>(() => AddCheckInAsync(TlA, id, NewCheckIn([.. AllNotes(), Note(99)])));
		Assert.Equal([PipMessages.ObjectiveNotOffered], unknown.Errors["Notes.99"]);

		var retired = await Assert.ThrowsAsync<ValidationException>(() =>
			AddCheckInAsync(TlA, id, NewCheckIn([.. AllNotes(), Note(RetiredObjective)])));
		Assert.Equal([PipMessages.ObjectiveNotOffered], retired.Errors[$"Notes.{RetiredObjective}"]);

		var duplicate = await Assert.ThrowsAsync<ValidationException>(() =>
			AddCheckInAsync(TlA, id, NewCheckIn([.. AllNotes(), Note(Objective1, "again")])));
		Assert.Equal([PipMessages.ObjectiveDuplicated], duplicate.Errors[$"Notes.{Objective1}"]);

		Assert.Equal(0, Count("WeeklyCheckInLogs"));
	}

	[Fact]
	public async Task BR_PIP_003_an_edit_keeps_a_retired_objective_adds_no_new_one_and_refreshes_the_names()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		Db.Exec("UPDATE pip.ReviewObjectives SET IsActive = 0 WHERE ObjectiveId = 6");
		Db.Exec("UPDATE pip.ReviewObjectives SET IsActive = 1 WHERE ObjectiveId = 7");
		Db.Exec("UPDATE pip.ReviewObjectives SET ObjectiveName = 'Quality of Work' WHERE ObjectiveId = 1");

		// The set already on the check-in (6 included, although retired since); 7 was not on it.
		var added = await Assert.ThrowsAsync<ValidationException>(() =>
			UpdateCheckInAsync(TlA, id, checkInId, EditCheckIn([.. AllNotes(), Note(RetiredObjective)])));
		Assert.Equal([PipMessages.ObjectiveNotOffered], added.Errors[$"Notes.{RetiredObjective}"]);
		var dropped = await Assert.ThrowsAsync<ValidationException>(() =>
			UpdateCheckInAsync(TlA, id, checkInId, EditCheckIn(AllNotes().Take(5).ToArray())));
		Assert.Equal([PipMessages.ObjectiveMissing], dropped.Errors[$"Notes.{Objective6}"]);

		Db.SetNow(Now.AddMinutes(5));
		var edited = Assert.Single((await UpdateCheckInAsync(TlA, id, checkInId)).Data!.CheckIns);

		Assert.Equal(ActiveObjectives, edited.Notes.Select(n => n.ObjectiveId));
		Assert.Equal("<p>Edited note 6</p>", edited.Notes[^1].Notes);
		Assert.Equal("Quality of Work", edited.Notes[0].ObjectiveName);   // snapshotted on every write
		Assert.Equal("Process Compliance", edited.Notes[^1].ObjectiveName);
		Assert.Equal((new DateOnly(2026, 12, 15), Now.AddMinutes(5)), (edited.CheckInDate, edited.Version));
		Assert.Equal(1, Count("WeeklyCheckInSignatures", $"WeeklyCheckInId = {checkInId}")); // not re-signed
		Assert.Equal(6, Count("ReviewObjectiveRecords", $"WeeklyCheckInId = {checkInId} AND UpdatedBy = {TlA}"));
	}

	[Fact]
	public async Task BR_PIP_003_no_active_review_objective_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		Db.Exec("UPDATE pip.ReviewObjectives SET IsActive = 0");

		var refused = await Assert.ThrowsAsync<ConflictException>(() => AddCheckInAsync(TlA, id));
		Assert.Equal("No review objectives are configured. Ask an administrator to set them up.", refused.Message);
		Assert.Equal(1, Count("WeeklyCheckInLogs"));

		// A hidden PIP is still 404 first; an existing check-in keeps its own objectives on edit.
		await Assert.ThrowsAsync<NotFoundException>(() => AddCheckInAsync(TlB, id));
		Assert.True((await UpdateCheckInAsync(TlA, id, checkInId)).IsSuccess);
	}

	// ---- SEC M1: the check-in cap ------------------------------------------------------------------

	[Fact]
	public async Task SEC_M1_the_27th_live_check_in_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var first = 0;
		for (var n = 0; n < PipRules.MaxCheckIns; n++)
		{
			var added = await AddCheckInIdAsync(TlA, id);
			if (n == 0) first = added;
		}
		Assert.Equal(26, PipRules.MaxCheckIns);

		var refused = await Assert.ThrowsAsync<ConflictException>(() => AddCheckInAsync(Admin, id));
		Assert.Equal("This PIP already has the maximum of 26 weekly check-ins.", refused.Message);
		Assert.Equal(26, Count("WeeklyCheckInLogs", $"SessionId = {id}"));

		// The cap counts live check-ins: after a delete there is room for one more.
		await DeleteCheckInAsync(TlA, id, first);
		Assert.True((await AddCheckInAsync(TlA, id)).IsSuccess);
		Assert.Equal(26, Count("WeeklyCheckInLogs", $"SessionId = {id} AND IsDeleted = 0"));
	}

	// ---- BR-PIP-004: completion ------------------------------------------------------------------

	[Fact]
	public async Task BR_PIP_004_pending_until_every_checkin_signed()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var first = await AddCheckInIdAsync(TlA, id);
		var second = await AddCheckInIdAsync(TlA, id);

		await AcknowledgeAsync(Agent10, id);
		Assert.Equal("Pending", Column(id, "Status")); // the PIP is signed, two check-ins are not

		await AcknowledgeCheckInAsync(Agent10, id, first);
		Assert.Equal("Pending", Column(id, "Status")); // one unsigned live check-in

		await AcknowledgeCheckInAsync(Agent10, id, second);
		Assert.Equal("Completed", Column(id, "Status"));
		Assert.Equal(RecordStatus.Completed, (await DetailAsync(TlA, id)).Status);
	}

	[Fact]
	public async Task BR_PIP_004_signing_the_check_ins_first_completes_the_pip_when_it_is_signed()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);

		// Signing a check-in does not wait for the PIP (old parity), and does not complete it.
		await AcknowledgeCheckInAsync(Agent10, id, checkInId);
		Assert.Equal("Pending", Column(id, "Status"));

		await AcknowledgeAsync(Agent10, id);
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task BR_PIP_004_adding_a_checkin_to_a_completed_pip_returns_it_to_pending()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		Assert.Equal("Completed", Column(id, "Status"));

		Db.SetNow(Now.AddMinutes(1));
		var checkInId = await AddCheckInIdAsync(TlA, id);
		Assert.Equal("Pending", Column(id, "Status"));
		// R2: the PIP row is written too (UpdatedAt moves), so a race on its status is a 409.
		Assert.Equal((Now.AddMinutes(1), TlA.ToString()), (Pip.Version(id), Column(id, "UpdatedBy")));

		await AcknowledgeCheckInAsync(Agent10, id, checkInId);
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task BR_PIP_004_deleting_the_last_unsigned_checkin_of_a_signed_pip_completes_it()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var signedCheckIn = await AddCheckInIdAsync(TlA, id);
		var unsigned = await AddCheckInIdAsync(TlA, id);
		await AcknowledgeCheckInAsync(Agent10, id, signedCheckIn);
		await AcknowledgeAsync(Agent10, id);
		Assert.Equal("Pending", Column(id, "Status"));

		Assert.True((await DeleteCheckInAsync(TlA, id, unsigned)).IsSuccess); // the creator, unsigned check-in

		Assert.Equal("Completed", Column(id, "Status"));
		Assert.Equal("1", CheckInColumn(unsigned, "IsDeleted"));             // soft
		Assert.Equal([signedCheckIn], (await DetailAsync(TlA, id)).CheckIns.Select(c => c.CheckInId));
	}

	[Fact]
	public async Task R2_two_check_in_acknowledgements_racing_on_the_last_two_cannot_both_leave_the_pip_pending()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var first = await AddCheckInIdAsync(TlA, id);
		var second = await AddCheckInIdAsync(TlA, id);
		await AcknowledgeAsync(Agent10, id);
		var secondVersion = Pip.CheckInVersion(second);
		// Request B signs the first check-in between request A's reads (both unsigned) and A's write, a minute later
		// (the token is a timestamp: the frozen test clock would give B's write the value A read).
		Db.BeforeNextSave = async () =>
		{
			Db.SetNow(Now.AddMinutes(1));
			await AcknowledgeCheckInAsync(Agent10, id, first);
		};

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeCheckInAsync(Agent10, id, second, secondVersion));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(0, Count("WeeklyCheckInSignatures", $"WeeklyCheckInId = {second} AND Role = 'Employee'"));
		// A retry sees B's signature and completes the PIP.
		await AcknowledgeCheckInAsync(Agent10, id, second);
		Assert.Equal("Completed", Column(id, "Status"));
	}

	// ---- BR-PIP-005: who adds, edits and signs ------------------------------------------------------

	[Fact]
	public async Task BR_PIP_005_creator_adds_checkin_after_signing()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		var detail = (await AddCheckInAsync(TlA, id)).Data!;

		Assert.Single(detail.CheckIns);
		Assert.Equal(RecordStatus.Pending, detail.Status);
		Assert.True(detail.CheckIns[0].CanEdit);
		Assert.True(detail.CanAddCheckIn);
	}

	[Fact]
	public async Task BR_PIP_005_other_tl_cannot()
	{
		// Another Team Lead of Alpha team wrote the PIP; TlA, a Team Lead of the same team who did not, is refused.
		var id = await CreateIdAsync(TlA, Agent10);
		Db.Exec($"UPDATE pip.Sessions SET CreatedBy = {OtherTl} WHERE SessionId = {id}");

		await Assert.ThrowsAsync<ConflictException>(() => AddCheckInAsync(TlA, id));
		Assert.False((await DetailAsync(TlA, id)).CanAddCheckIn);
		Assert.Equal(0, Count("WeeklyCheckInLogs"));

		// Admin, OM and BPM add to any PIP they reach; the TL still cannot edit or delete that check-in.
		var checkInId = await AddCheckInIdAsync(Admin, id);
		await AddCheckInIdAsync(Admin, id, AccessTypeCodes.OperationsManager);
		await AddCheckInIdAsync(Admin, id, AccessTypeCodes.BusinessProcessManager);
		await Assert.ThrowsAsync<ConflictException>(() => UpdateCheckInAsync(TlA, id, checkInId));
		await Assert.ThrowsAsync<ConflictException>(() => DeleteCheckInAsync(TlA, id, checkInId));
		Assert.Equal(3, Count("WeeklyCheckInLogs", "IsDeleted = 0"));
	}

	[Fact]
	public async Task BR_PIP_005_the_subject_cannot_add_a_checkin_to_their_own_pip()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		// Even as an Admin (BR-ACC-004 holds for every type).
		var byAdmin = (await CreateAsync(Admin, NewPip(TlA) with { L1ManagerId = TlB })).Data!.Id; // SEC L1: TlA cannot be their own L1

		await Assert.ThrowsAsync<ConflictException>(() => AddCheckInAsync(Agent10, id));
		await Assert.ThrowsAsync<ConflictException>(() => AddCheckInAsync(TlA, byAdmin, null, AccessTypeCodes.Admin));
		Assert.Equal(0, Count("WeeklyCheckInLogs"));
	}

	[Fact]
	public async Task BR_PIP_005_a_signed_checkin_is_locked_for_the_creator_and_admin()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		await AcknowledgeCheckInAsync(Agent10, id, checkInId);

		await Assert.ThrowsAsync<ConflictException>(() => UpdateCheckInAsync(TlA, id, checkInId));
		await Assert.ThrowsAsync<ConflictException>(() => UpdateCheckInAsync(Admin, id, checkInId));

		Assert.Equal("<p>Note on objective 1</p>",
			Db.Text($"SELECT Notes FROM pip.ReviewObjectiveRecords WHERE WeeklyCheckInId = {checkInId} AND ObjectiveId = 1"));
		var flags = (await DetailAsync(TlA, id)).CheckIns.Single();
		Assert.Equal((true, false, false), (flags.IsSignedByEmployee, flags.CanEdit, flags.CanDelete));
		Assert.True((await DetailAsync(Admin, id)).CheckIns.Single().CanDelete);
	}

	[Fact]
	public async Task BR_PIP_005_checkin_acknowledge_with_a_stale_version_is_409()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		var opened = (await DetailAsync(Agent10, id)).CheckIns.Single().Version;

		Db.SetNow(Now.AddMinutes(5));
		await UpdateCheckInAsync(TlA, id, checkInId);

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeCheckInAsync(Agent10, id, checkInId, opened));
		Assert.Equal(RecordVersion.ChangedMessage, error.Message);
		Assert.Equal(0, Count("WeeklyCheckInSignatures", $"WeeklyCheckInId = {checkInId} AND Role = 'Employee'"));
	}

	[Fact]
	public async Task BR_PIP_005_only_the_subject_signs_a_checkin_and_only_once()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeCheckInAsync(TlA, id, checkInId));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeCheckInAsync(Agent11, id, checkInId));
		Assert.True((await DetailAsync(Agent10, id)).CheckIns.Single().CanAcknowledge);

		Assert.True((await AcknowledgeCheckInAsync(Agent10, id, checkInId)).IsSuccess);
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeCheckInAsync(Agent10, id, checkInId));
		Assert.False((await DetailAsync(Agent10, id)).CheckIns.Single().CanAcknowledge);
		Assert.Equal(1, Count("WeeklyCheckInSignatures", $"WeeklyCheckInId = {checkInId} AND Role = 'Employee'"));
	}

	[Fact]
	public async Task BR_PIP_005_a_checkin_of_another_pip_or_a_deleted_one_is_404()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var other = await CreateIdAsync(TlA, Agent11);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		var deletedCheckIn = await AddCheckInIdAsync(TlA, id);
		await DeleteCheckInAsync(TlA, id, deletedCheckIn);

		Assert.Equal(MissingCheckIn(checkInId),
			(await Assert.ThrowsAsync<NotFoundException>(() => UpdateCheckInAsync(TlA, other, checkInId))).Message);
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeCheckInAsync(Agent10, id, deletedCheckIn));
		await Assert.ThrowsAsync<NotFoundException>(() => DeleteCheckInAsync(Admin, id, deletedCheckIn));
		await Assert.ThrowsAsync<NotFoundException>(() => UpdateCheckInAsync(Admin, id, 999));
	}

	// ---- BR-PIP-006: separate signatures ------------------------------------------------------------

	[Fact]
	public async Task BR_PIP_006_checkin_has_separate_signatures()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var checkInId = await AddCheckInIdAsync(TlA, id);
		Db.SetNow(Now.AddMinutes(2));
		await AcknowledgeCheckInAsync(Agent10, id, checkInId);

		var detail = await DetailAsync(TlA, id);

		// The PIP: only the Supervisor (the employee signed the check-in, not the PIP).
		Assert.Equal([PipSigning.Supervisor], detail.Signatures.Select(g => g.Role));
		// The check-in: its own Manager and Employee rows in pip.WeeklyCheckInSignatures.
		var signatures = detail.CheckIns.Single().Signatures;
		Assert.Equal([(PipSigning.Manager, (int?)TlA, Now), (PipSigning.Employee, (int?)Agent10, Now.AddMinutes(2))],
			signatures.Select(g => (g.Role, g.SignedByEmployeeId, g.SignedAt)));
		Assert.Equal(2, Count("WeeklyCheckInSignatures", $"WeeklyCheckInId = {checkInId}"));
		Assert.Equal(1, Count("Signatures", $"SessionId = {id}"));
		Assert.False(detail.IsSignedByEmployee);
		Assert.True(detail.CheckIns.Single().IsSignedByEmployee);
	}

	// ---- BR-PIP-008: check-in delete ------------------------------------------------------------------

	[Fact]
	public async Task BR_PIP_008_checkin_delete_follows_role_table()
	{
		var id = await CreateIdAsync(TlA, Agent10);
		var signedCheckIn = await AddCheckInIdAsync(TlA, id);
		var unsigned = await AddCheckInIdAsync(TlA, id);
		await AcknowledgeCheckInAsync(Agent10, id, signedCheckIn);

		// The PIP's creator (a TL): the signed one is refused, the unsigned one goes.
		await Assert.ThrowsAsync<ConflictException>(() => DeleteCheckInAsync(TlA, id, signedCheckIn));
		Assert.True((await DeleteCheckInAsync(TlA, id, unsigned)).IsSuccess);
		// The subject never deletes.
		await Assert.ThrowsAsync<ConflictException>(() => DeleteCheckInAsync(Agent10, id, signedCheckIn));

		// Admin deletes the signed one, even after the employee signed the PIP; the status is recomputed.
		await AcknowledgeAsync(Agent10, id);
		Assert.Equal("Completed", Column(id, "Status"));
		Assert.True((await DeleteCheckInAsync(Admin, id, signedCheckIn)).IsSuccess);

		Assert.Equal(("1", "1"), (CheckInColumn(signedCheckIn, "IsDeleted"), CheckInColumn(unsigned, "IsDeleted")));
		Assert.Equal("Completed", Column(id, "Status")); // signed PIP, no live check-in
		Assert.Empty((await DetailAsync(TlA, id)).CheckIns);
	}
}
