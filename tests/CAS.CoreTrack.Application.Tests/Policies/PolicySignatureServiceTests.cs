using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Features.Policies;
using CAS.CoreTrack.Application.Tests.Scorecard;
using static CAS.CoreTrack.Application.Tests.Policies.PolicyDb;

namespace CAS.CoreTrack.Application.Tests.Policies;

/// <summary>Acknowledgement (BR-POL-005), management and copy signatures (BR-POL-006) on SQLite, races included.</summary>
public sealed class PolicySignatureServiceTests : PolicyTestBase
{
	[Fact]
	public async Task BR_POL_005_one_acknowledgment_per_employee()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));

		var first = await AcknowledgeAsync(Agent10, id);
		Assert.Equal(PolicyMessages.Acknowledged, first.Message);
		// The caller is the employee; the time is the server's (ADR 0009).
		Assert.Equal(1, Pol.Count("Acknowledgments", $"DocumentId = {id} AND EmployeeId = {Agent10}"));
		Assert.StartsWith("2026-12-03 10:00:00", Pol.Column("Acknowledgments", "SignedAt", $"DocumentId = {id}"));

		// The service check...
		var again = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));
		Assert.Equal(PolicyMessages.AlreadyAcknowledged, again.Message);

		// ...and the unique key when two requests race: the other request commits inside this one's save.
		Pol.Db.BeforeNextSave = () => AcknowledgeAsync(Agent11, id);
		var race = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent11, id));
		Assert.Equal(PolicyMessages.AlreadyAcknowledged, race.Message);
		Assert.IsType<UniqueConstraintException>(race.InnerException);
		Assert.Equal(1, Pol.Count("Acknowledgments", $"DocumentId = {id} AND EmployeeId = {Agent11}"));
	}

	[Fact]
	public async Task BR_POL_005_not_assigned_manager_is_409_and_stranger_is_404()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));

		var manager = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(PolicyDb.Admin, id));
		Assert.Equal(PolicyMessages.NotAssigned, manager.Message);
		var stranger = await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent20, id));
		Assert.Equal(Missing(id), stranger.Message);
		// A login with no HRIS id is in no required set: refused as not assigned (here: Admin manages, so 409).
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(null, id, [AccessTypeCodes.Admin]));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(null, id, [AccessTypeCodes.Agent]));
		Assert.Equal(0, Pol.Count("Acknowledgments"));
	}

	[Fact]
	public async Task BR_POL_005_acknowledging_does_not_wait_for_management_signatures()
	{
		var id = await CreateIdAsync(ToEmployees(Agent20));
		await AcknowledgeAsync(Agent20, id);
		Assert.Equal(PolicyStatuses.Acknowledged, Assert.Single(await MineAsync(Agent20)).Status);
	}

	[Fact]
	public async Task BR_POL_006_management_sign_with_a_role_not_required_is_400()
	{
		var id = await CreateIdAsync(ToDepartments(Department19)); // Management only

		var refused = await Assert.ThrowsAsync<ValidationException>(() => SignAsync(PolicyDb.Admin, id, HrManagerRole));
		Assert.Equal([PolicyMessages.RoleNotRequired], refused.Errors[nameof(SignPolicyRequest.ManagementRoleId)]);
		Assert.Equal(0, Pol.Count("ManagementSignatures"));
	}

	[Fact]
	public async Task BR_POL_006_resign_keeps_the_old_row_soft_deleted_and_records_the_signer()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));

		await SignAsync(PolicyDb.Admin, id);
		Pol.Db.SetNow(ScorecardDb.Now.AddMinutes(1));
		await SignAsync(Om, id);

		Assert.Equal(2, Pol.Count("ManagementSignatures", $"DocumentId = {id}"));
		Assert.Equal(1, Pol.Count("ManagementSignatures", $"DocumentId = {id} AND IsDeleted = 1 AND SignedByEmployeeId = {PolicyDb.Admin}"));
		const string active = "IsDeleted = 0";
		// Who-columns (ruling R6): the LOGIN user id, the HRIS id, the name snapshot; the server's time.
		Assert.Equal((Om + 1000).ToString(), Pol.Column("ManagementSignatures", "SignedByUserId", active));
		Assert.Equal(Om.ToString(), Pol.Column("ManagementSignatures", "SignedByEmployeeId", active));
		Assert.Equal($"First{Om} Last{Om}", Pol.Column("ManagementSignatures", "SignedByName", active));
		Assert.StartsWith("2026-12-03 10:01:00", Pol.Column("ManagementSignatures", "SignedAt", active));

		var signer = Assert.Single((await SummaryAsync(PolicyDb.Admin, id)).Signers);
		Assert.True(signer.Signed);
		Assert.Equal($"First{Om} Last{Om}", signer.SignerName);
		Assert.True((await TableAsync(PolicyDb.Admin)).Data.Single().ManagementSigned);
	}

	/// <summary>
	/// The signature saves run in one transaction, and the SQLite harness shares one connection, so a second request
	/// cannot commit inside it. The race is the unique index's answer, which <c>UnitOfWork</c> turns into
	/// <see cref="UniqueConstraintException"/> (proved in UniqueViolationsTests against these very indexes); here the
	/// save raises it and the service must answer its 409 and save nothing.
	/// </summary>
	[Theory]
	[InlineData(PolicySignatureService.ManagementSignatureUnique, false)]
	[InlineData(PolicySignatureService.CopySignatureUnique, true)]
	public async Task BR_POL_006_a_unique_index_race_on_a_signature_is_409(string index, bool copy)
	{
		var id = await CreateIdAsync(ToDepartments(Department19));
		await AcknowledgeAsync(Agent10, id);

		Pol.Db.BeforeNextSave = () => throw new UniqueConstraintException(index, new InvalidOperationException("race"));
		var race = await Assert.ThrowsAsync<ConflictException>(() =>
			copy ? SignCopyAsync(PolicyDb.Admin, id, Agent10) : SignAsync(PolicyDb.Admin, id));

		Assert.Equal(PolicyMessages.SignedConcurrently, race.Message);
		Assert.Equal(0, Pol.Count("ManagementSignatures") + Pol.Count("EmployeeAdminSignatures"));
	}

	[Fact]
	public async Task BR_POL_006_resign_saves_the_old_row_before_the_new_one_so_the_index_never_sees_two()
	{
		// Over the real filtered unique index: a re-sign must not trip it (the soft delete is saved first).
		var id = await CreateIdAsync(ToDepartments(Department19));
		await SignAsync(PolicyDb.Admin, id);
		await SignAsync(PolicyDb.Admin, id);
		await SignAsync(PolicyDb.Admin, id);

		Assert.Equal((3, 1), (Pol.Count("ManagementSignatures"), Pol.Count("ManagementSignatures", "IsDeleted = 0")));
	}

	[Fact]
	public async Task BR_POL_006_copy_sign_before_acknowledgement_is_409_then_history_kept()
	{
		var id = await CreateIdAsync(ToDepartments(Department19));

		var early = await Assert.ThrowsAsync<ConflictException>(() => SignCopyAsync(PolicyDb.Admin, id, Agent10));
		Assert.Equal(PolicyMessages.NotAcknowledgedYet, early.Message);

		await AcknowledgeAsync(Agent10, id);
		Assert.Equal(PolicyMessages.CopySigned, (await SignCopyAsync(PolicyDb.Admin, id, Agent10)).Message);
		await SignCopyAsync(Dl19, id, Agent10);

		Assert.Equal(1, Pol.Count("EmployeeAdminSignatures", $"DocumentId = {id} AND EmployeeId = {Agent10} AND IsDeleted = 1"));
		Assert.Equal(Dl19.ToString(), Pol.Column("EmployeeAdminSignatures", "SignedByEmployeeId", "IsDeleted = 0"));
		var row = (await SummaryAsync(PolicyDb.Admin, id)).Employees.Single(e => e.EmployeeId == Agent10);
		Assert.True(row.CopySigned);
		Assert.Equal($"First{Dl19} Last{Dl19}", row.CopySignedBy);
	}

	[Fact]
	public async Task BR_POL_006_signing_needs_manage_reach_and_an_hris_employee()
	{
		var id = await CreateIdAsync(ToDepartments(Department7));

		// Dl19 does not manage a department-7 document; an assignee does not manage it either.
		await Assert.ThrowsAsync<NotFoundException>(() => SignAsync(Dl19, id));
		await Assert.ThrowsAsync<NotFoundException>(() => SignAsync(Agent20, id));
		// A login with no HRIS id: refused as RecordLifecycle refuses one (409).
		var noEmployee = await Assert.ThrowsAsync<ConflictException>(() =>
			Signing(null, s => s.SignAsync(id, new SignPolicyRequest { ManagementRoleId = ManagementRole, Signature = Png }),
				[AccessTypeCodes.Admin]));
		Assert.Equal(PolicyMessages.NotAnEmployeeSigner, noEmployee.Message);
		Assert.Equal(0, Pol.Count("ManagementSignatures"));
	}
}
