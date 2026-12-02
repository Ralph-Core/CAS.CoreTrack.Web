using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Ovr.OvrCascadeTests;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>
/// BR-OVR-006: the OVR setup lists and the two maps, Admin only (real ADMIN access type on top of ovrsettings.*), codes
/// required and unique across ALL rows (the deployed constraints are not filtered by IsActive), and the composite FK
/// of the cascade (an item or a sanction rule needs its violation x level pair in the map). Runs the real services over
/// SQLite (<see cref="OvrDb"/>); the harness passes the controllers' [HasPermission] gate, so a non-Admin "holding
/// ovrsettings.*" is just a non-Admin request.
/// </summary>
public sealed class OvrSetupTests : IDisposable
{
	private readonly OvrDb _ovr = new();

	public void Dispose() => _ovr.Dispose();

	private async Task<T> Setup<T>(Func<IOvrSetupService, Task<T>> call, int employeeId = Admin)
	{
		await using var request = _ovr.Db.Request(employeeId);
		return await call(request.ServiceProvider.GetRequiredService<IOvrSetupService>());
	}

	private async Task<T> Maps<T>(Func<IOvrSetupMapService, Task<T>> call, int employeeId = Admin)
	{
		await using var request = _ovr.Db.Request(employeeId);
		return await call(request.ServiceProvider.GetRequiredService<IOvrSetupMapService>());
	}

	private async Task<string> Conflict(Func<Task> act) => (await Assert.ThrowsAsync<ConflictException>(act)).Message;

	private long Count(string table, string where = "1 = 1") => _ovr.Db.Scalar($"SELECT COUNT(*) FROM ovr.{table} WHERE {where}");

	// ---- BR-OVR-006: Admin only -----------------------------------------------------------------

	public static TheoryData<string> EveryCall() => new()
	{
		"GetViolationTypes", "GetViolationType", "CreateViolationType", "UpdateViolationType", "DeleteViolationType",
		"GetOffenseLevels", "GetOffenseLevel", "CreateOffenseLevel", "UpdateOffenseLevel", "DeleteOffenseLevel",
		"GetSanctionTypes", "GetSanctionType", "CreateSanctionType", "UpdateSanctionType", "DeleteSanctionType",
		"GetOffenseItems", "GetOffenseItem", "CreateOffenseItem", "UpdateOffenseItem", "DeleteOffenseItem",
		"GetLevelMap", "AddLevelMap", "RemoveLevelMap", "GetSanctionMap", "AddSanctionMap", "RemoveSanctionMap"
	};

	private Task Call(string name, int employeeId) => name switch
	{
		"GetViolationTypes" => Setup(s => s.GetViolationTypesAsync(), employeeId),
		"GetViolationType" => Setup(s => s.GetViolationTypeAsync(HouseRules), employeeId),
		"CreateViolationType" => Setup(s => s.CreateViolationTypeAsync(new("NEW", "New", null, false, null)), employeeId),
		"UpdateViolationType" => Setup(s => s.UpdateViolationTypeAsync(HouseRules, new("OHR", "Renamed", null, false, 1, true)), employeeId),
		"DeleteViolationType" => Setup(s => s.DeleteViolationTypeAsync(HouseRules), employeeId),
		"GetOffenseLevels" => Setup(s => s.GetOffenseLevelsAsync(), employeeId),
		"GetOffenseLevel" => Setup(s => s.GetOffenseLevelAsync(Serious), employeeId),
		"CreateOffenseLevel" => Setup(s => s.CreateOffenseLevelAsync(new("NEW", "New", null)), employeeId),
		"UpdateOffenseLevel" => Setup(s => s.UpdateOffenseLevelAsync(Serious, new("SER", "Renamed", 2, true)), employeeId),
		"DeleteOffenseLevel" => Setup(s => s.DeleteOffenseLevelAsync(Serious), employeeId),
		"GetSanctionTypes" => Setup(s => s.GetSanctionTypesAsync(), employeeId),
		"GetSanctionType" => Setup(s => s.GetSanctionTypeAsync(Written), employeeId),
		"CreateSanctionType" => Setup(s => s.CreateSanctionTypeAsync(new("NEW", "New", null, null)), employeeId),
		"UpdateSanctionType" => Setup(s => s.UpdateSanctionTypeAsync(Written, new("WW", "Renamed", null, 2, true)), employeeId),
		"DeleteSanctionType" => Setup(s => s.DeleteSanctionTypeAsync(Written), employeeId),
		"GetOffenseItems" => Setup(s => s.GetOffenseItemsAsync(), employeeId),
		"GetOffenseItem" => Setup(s => s.GetOffenseItemAsync(Sleeping), employeeId),
		"CreateOffenseItem" => Setup(s => s.CreateOffenseItemAsync(new(HouseRules, Serious, "NEW", "New", null, false, null)), employeeId),
		"UpdateOffenseItem" => Setup(s => s.UpdateOffenseItemAsync(Sleeping, new(HouseRules, Serious, "SLEEP", "Renamed", null, false, 1, true)), employeeId),
		"DeleteOffenseItem" => Setup(s => s.DeleteOffenseItemAsync(Sleeping), employeeId),
		"GetLevelMap" => Maps(s => s.GetLevelMapAsync(), employeeId),
		"AddLevelMap" => Maps(s => s.AddLevelMapAsync(new(TrainingCoc, Moderate)), employeeId),
		"RemoveLevelMap" => Maps(s => s.RemoveLevelMapAsync(1), employeeId),
		"GetSanctionMap" => Maps(s => s.GetSanctionMapAsync(), employeeId),
		"AddSanctionMap" => Maps(s => s.AddSanctionMapAsync(new(HouseRules, Moderate, Written)), employeeId),
		"RemoveSanctionMap" => Maps(s => s.RemoveSanctionMapAsync(1), employeeId),
		_ => throw new ArgumentOutOfRangeException(nameof(name))
	};

	[Theory]
	[MemberData(nameof(EveryCall))]
	public async Task BR_OVR_006_setup_is_admin_only(string call)
	{
		// A Team Lead (any non-Admin) who holds every ovrsettings.* code is refused on every call: 409, nothing written.
		var before = (Count("ViolationTypes"), Count("OffenseLevels"), Count("SanctionTypes"), Count("OffenseItems"),
			Count("ViolationOffenseLevelMap"), Count("ViolationOffenseLevelSanctionMap"), Count("ViolationTypes", "IsActive = 0"));

		Assert.Equal(OvrSetupAccess.AdminOnlyMessage, await Conflict(() => Call(call, TlA)));

		Assert.Equal(before, (Count("ViolationTypes"), Count("OffenseLevels"), Count("SanctionTypes"), Count("OffenseItems"),
			Count("ViolationOffenseLevelMap"), Count("ViolationOffenseLevelSanctionMap"), Count("ViolationTypes", "IsActive = 0")));
		Assert.Equal("OHR", _ovr.Db.Text("SELECT ViolationTypeCode FROM ovr.ViolationTypes WHERE ViolationTypeId = 11"));
	}

	[Fact]
	public async Task BR_OVR_006_admin_can_read_and_write_and_the_audit_is_stamped()
	{
		var created = (await Setup(s => s.CreateViolationTypeAsync(new("NEW", "New violation", "d", false, 5)))).Data!;

		Assert.Equal(("NEW", "New violation", true), (created.Code, created.Name, created.IsActive));
		Assert.Equal(Admin, Convert.ToInt32(_ovr.Db.Scalar($"SELECT CreatedBy FROM ovr.ViolationTypes WHERE ViolationTypeId = {created.Id}")));
		// Retired rows are listed too, so Admin can reactivate them.
		Assert.Contains((await Setup(s => s.GetViolationTypesAsync())).Data!, v => v.Id == RetiredViolation && !v.IsActive);
	}

	// ---- codes: required, trimmed, unique across ALL rows ----------------------------------------

	[Fact]
	public async Task BR_OVR_006_code_is_trimmed_and_unique_even_against_a_retired_row()
	{
		var created = (await Setup(s => s.CreateViolationTypeAsync(new("  TRAIN-X  ", "Trainx", null, false, null)))).Data!;
		Assert.Equal("TRAIN-X", created.Code);

		// An active row holds it.
		Assert.Contains("already exists", await Conflict(() => Setup(s => s.CreateViolationTypeAsync(new("train-x", "Other", null, false, null)))));
		// A retired row holds it too (the constraint is not filtered by IsActive): clear message, not a SQL exception.
		var retired = await Conflict(() => Setup(s => s.CreateViolationTypeAsync(new("OLD", "Reuse", null, false, null))));
		Assert.Contains("retired", retired);
		Assert.Equal(1, Count("ViolationTypes", "ViolationTypeCode = 'OLD'"));
	}

	[Fact]
	public async Task BR_OVR_006_migrated_code_stays_editable_but_cannot_take_another_rows_code()
	{
		// Renaming a code to a free one works; keeping one's own code works; taking another row's code is 409.
		var renamed = (await Setup(s => s.UpdateOffenseLevelAsync(Serious, new("SERIOUS", "Serious", 2, true)))).Data!;
		Assert.Equal("SERIOUS", renamed.Code);
		Assert.Equal("SERIOUS", (await Setup(s => s.UpdateOffenseLevelAsync(Serious, new("SERIOUS", "Serious!", 2, true)))).Data!.Code);
		Assert.Contains("already exists", await Conflict(() => Setup(s => s.UpdateOffenseLevelAsync(Serious, new("MOD", "Serious", 2, true)))));
		Assert.Contains("retired", await Conflict(() => Setup(s => s.UpdateSanctionTypeAsync(Written, new("OLDS", "Written", null, 2, true)))));
	}

	[Fact]
	public async Task BR_OVR_006_item_code_is_unique_within_its_violation_and_level_only()
	{
		// SLEEP exists under House Rules + Serious: a second one there is 409; the same code under Moderate is fine.
		Assert.Contains("already exists", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(HouseRules, Serious, "sleep", "Another", null, false, null)))));
		Assert.Contains("retired", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(HouseRules, Serious, "OLDI", "Another", null, false, null)))));
		Assert.NotNull((await Setup(s => s.CreateOffenseItemAsync(new(HouseRules, Moderate, "SLEEP", "Sleeping", null, false, null)))).Data);
	}

	[Fact]
	public void BR_OVR_006_code_and_name_are_required()
	{
		Assert.False(new CreateOvrViolationTypeRequestValidator().Validate(new CreateOvrViolationTypeRequest("  ", "Name", null, false, null)).IsValid);
		Assert.False(new CreateOvrViolationTypeRequestValidator().Validate(new CreateOvrViolationTypeRequest("C", " ", null, false, null)).IsValid);
		Assert.False(new CreateOvrOffenseLevelRequestValidator().Validate(new CreateOvrOffenseLevelRequest("", "Name", null)).IsValid);
		Assert.False(new CreateOvrSanctionTypeRequestValidator().Validate(new CreateOvrSanctionTypeRequest("", "Name", null, null)).IsValid);
		Assert.False(new CreateOvrOffenseItemRequestValidator().Validate(new CreateOvrOffenseItemRequest(1, 1, "", "Name", null, false, null)).IsValid);
		Assert.False(new UpdateOvrOffenseItemRequestValidator().Validate(new UpdateOvrOffenseItemRequest(1, 1, "C", "", null, false, null, true)).IsValid);
		Assert.False(new CreateOvrOffenseLevelRequestValidator().Validate(new CreateOvrOffenseLevelRequest(new string('x', 301), "Name", null)).IsValid);
		Assert.False(new CreateOvrOffenseLevelRequestValidator().Validate(new CreateOvrOffenseLevelRequest("C", "Name", -1)).IsValid);
		Assert.True(new CreateOvrOffenseLevelRequestValidator().Validate(new CreateOvrOffenseLevelRequest("C", "Name", 0)).IsValid);
	}

	// ---- availability (ADR 0002) -----------------------------------------------------------------

	[Fact]
	public async Task BR_OVR_006_delete_retires_the_row_and_edit_reactivates_it()
	{
		await Setup(s => s.DeleteSanctionTypeAsync(Final));
		Assert.Equal(0, Count("SanctionTypes", $"SanctionTypeId = {Final} AND IsActive = 1"));
		Assert.Equal(1, Count("SanctionTypes", $"SanctionTypeId = {Final}"));

		var back = (await Setup(s => s.UpdateSanctionTypeAsync(Final, new("FWW", "Final Written Warning", null, 3, true)))).Data!;
		Assert.True(back.IsActive);
	}

	[Fact]
	public async Task BR_OVR_006_missing_row_is_404()
	{
		await Assert.ThrowsAsync<NotFoundException>(() => Setup(s => s.GetViolationTypeAsync(999)));
		await Assert.ThrowsAsync<NotFoundException>(() => Setup(s => s.DeleteOffenseItemAsync(999)));
	}

	// ---- the composite FK: items need their pair in the map ---------------------------------------

	[Fact]
	public async Task BR_OVR_006_item_needs_its_violation_level_pair_in_the_map()
	{
		// Training COC is not mapped to Moderate: 409 with a clear message, no SQL exception, nothing saved.
		var message = await Conflict(() => Setup(s => s.CreateOffenseItemAsync(new(TrainingCoc, Moderate, "NEW", "New", null, false, null))));
		Assert.Contains("not mapped", message);
		Assert.Equal(0, Count("OffenseItems", "OffenseCode = 'NEW'"));

		// The same check on edit when the item moves to an unmapped pair.
		Assert.Contains("not mapped", await Conflict(() =>
			Setup(s => s.UpdateOffenseItemAsync(Sleeping, new(TrainingCoc, Moderate, "SLEEP", "Sleeping", null, false, 1, true)))));

		// After the pair is added the item saves.
		await Maps(s => s.AddLevelMapAsync(new(TrainingCoc, Moderate)));
		Assert.NotNull((await Setup(s => s.CreateOffenseItemAsync(new(TrainingCoc, Moderate, "NEW", "New", null, false, null)))).Data);
	}

	[Fact]
	public async Task BR_OVR_006_others_item_has_no_violation_only_when_it_asks_for_an_explanation()
	{
		var others = (await Setup(s => s.CreateOffenseItemAsync(new(null, Moderate, "MOD-OTH", "Others", null, true, 9)))).Data!;
		Assert.Null(others.ViolationTypeId);
		Assert.Contains("violation", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(null, Moderate, "MOD-X", "Plain", null, false, null)))), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task BR_OVR_006_item_refuses_a_missing_or_retired_violation_or_level_with_409()
	{
		Assert.Contains("violation", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(RetiredViolation, Serious, "NEW", "New", null, false, null)))), StringComparison.OrdinalIgnoreCase);
		Assert.Contains("level", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(HouseRules, RetiredLevel, "NEW", "New", null, false, null)))), StringComparison.OrdinalIgnoreCase);
		Assert.Contains("violation", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(999, Serious, "NEW", "New", null, false, null)))), StringComparison.OrdinalIgnoreCase);
		Assert.Contains("level", await Conflict(() =>
			Setup(s => s.CreateOffenseItemAsync(new(HouseRules, 999, "NEW", "New", null, false, null)))), StringComparison.OrdinalIgnoreCase);
	}

	[Fact]
	public async Task BR_OVR_006_retired_item_can_be_edited_in_place_without_re_checking_unchanged_references()
	{
		// RetiredItem sits on House Rules + Serious (both active); editing its name works and may reactivate it.
		var updated = (await Setup(s => s.UpdateOffenseItemAsync(RetiredItem, new(HouseRules, Serious, "OLDI", "Back again", null, false, 5, true)))).Data!;
		Assert.True(updated.IsActive);
		Assert.Equal("Ops House Rules", updated.ViolationName);
		Assert.Equal("Serious", updated.OffenseLevelName);
	}

	// ---- the maps ---------------------------------------------------------------------------------

	[Fact]
	public async Task BR_OVR_006_level_map_add_is_unique_and_needs_available_violation_and_level()
	{
		var added = (await Maps(s => s.AddLevelMapAsync(new(OthersViolation, Moderate)))).Data!;
		Assert.Equal(("Others", "Moderate"), (added.ViolationName, added.OffenseLevelName));

		Assert.Contains("already", await Conflict(() => Maps(s => s.AddLevelMapAsync(new(OthersViolation, Moderate)))));
		await Conflict(() => Maps(s => s.AddLevelMapAsync(new(RetiredViolation, Moderate))));
		await Conflict(() => Maps(s => s.AddLevelMapAsync(new(HouseRules, 999))));
	}

	[Fact]
	public async Task BR_OVR_006_removing_a_pair_that_still_has_items_or_sanction_rules_is_409()
	{
		var houseSerious = MapId("ViolationOffenseLevelMap", HouseRules, Serious);

		// House Rules + Serious has items (and sanction rules): refused, the message says what depends on it.
		var message = await Conflict(() => Maps(s => s.RemoveLevelMapAsync(houseSerious)));
		Assert.Contains("item", message);
		Assert.Contains("sanction", message);
		Assert.Equal(1, Count("ViolationOffenseLevelMap", $"MapId = {houseSerious}"));

		// An empty pair goes: add one, remove it.
		var empty = (await Maps(s => s.AddLevelMapAsync(new(OthersViolation, Moderate)))).Data!;
		await Maps(s => s.RemoveLevelMapAsync(empty.MapId));
		Assert.Equal(0, Count("ViolationOffenseLevelMap", $"MapId = {empty.MapId}"));
		await Assert.ThrowsAsync<NotFoundException>(() => Maps(s => s.RemoveLevelMapAsync(empty.MapId)));
	}

	[Fact]
	public async Task BR_OVR_006_sanction_map_needs_the_pair_and_an_available_sanction_and_is_unique()
	{
		// Training COC + Moderate is not a pair.
		Assert.Contains("not mapped", await Conflict(() => Maps(s => s.AddSanctionMapAsync(new(TrainingCoc, Moderate, Written)))));
		// Retired / missing sanction.
		await Conflict(() => Maps(s => s.AddSanctionMapAsync(new(HouseRules, Moderate, RetiredSanction))));
		await Conflict(() => Maps(s => s.AddSanctionMapAsync(new(HouseRules, Moderate, 999))));
		// Duplicate.
		Assert.Contains("already", await Conflict(() => Maps(s => s.AddSanctionMapAsync(new(HouseRules, Serious, Written)))));

		var added = (await Maps(s => s.AddSanctionMapAsync(new(HouseRules, Moderate, Written)))).Data!;
		Assert.Equal(("Ops House Rules", "Moderate", "Written Warning"), (added.ViolationName, added.OffenseLevelName, added.SanctionName));

		// A sanction rule has no IsActive: removing it is a real delete.
		await Maps(s => s.RemoveSanctionMapAsync(added.MapId));
		Assert.Equal(0, Count("ViolationOffenseLevelSanctionMap", $"MapId = {added.MapId}"));
	}

	[Fact]
	public async Task BR_OVR_006_map_lists_carry_the_names()
	{
		var levelMap = (await Maps(s => s.GetLevelMapAsync())).Data!;
		Assert.Equal(Setup_.LevelMap.Count, levelMap.Count);
		Assert.All(levelMap, m => Assert.False(string.IsNullOrEmpty(m.ViolationName) || string.IsNullOrEmpty(m.OffenseLevelName)));
		Assert.Equal(Setup_.SanctionMap.Count, (await Maps(s => s.GetSanctionMapAsync())).Data!.Count);
	}

	private static OvrSetup Setup_ => OvrCascadeTests.Setup;

	private int MapId(string table, int violation, int level) =>
		(int)_ovr.Db.Scalar($"SELECT MapId FROM ovr.{table} WHERE ViolationTypeId = {violation} AND OffenseLevelId = {level} LIMIT 1");
}
