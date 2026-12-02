namespace CAS.CoreTrack.Application.Features.Ovr;

/// <summary>An ovr.ViolationTypes row as the cascade sees it.</summary>
public sealed record OvrSetupViolation(int Id, string Code, string Name, bool RequiresExplanation, int? DisplayOrder, bool IsActive);

/// <summary>An ovr.OffenseLevels row as the cascade sees it.</summary>
public sealed record OvrSetupLevel(int Id, string Code, string Name, int? DisplayOrder, bool IsActive);

/// <summary>An ovr.OffenseItems row (a "policy violation") as the cascade sees it.</summary>
public sealed record OvrSetupItem(int Id, int? ViolationTypeId, int? OffenseLevelId, string Code, string Name,
	bool RequiresExplanation, int? DisplayOrder, bool IsActive);

/// <summary>An ovr.SanctionTypes row as the cascade sees it.</summary>
public sealed record OvrSetupSanction(int Id, string Code, string Name, int? DisplayOrder, bool IsActive);

/// <summary>One ovr.ViolationOffenseLevelMap row.</summary>
public sealed record OvrLevelPair(int ViolationTypeId, int OffenseLevelId);

/// <summary>One ovr.ViolationOffenseLevelSanctionMap row.</summary>
public sealed record OvrSanctionRule(int ViolationTypeId, int OffenseLevelId, int SanctionTypeId);

/// <summary>
/// The whole OVR setup, active AND retired rows (a report being edited may keep a retired tick, and its name is still
/// copied from here, BR-OVR-005). The setup lists are small (dozens of rows), so the reader loads them whole.
/// </summary>
public sealed record OvrSetup(
	IReadOnlyList<OvrSetupViolation> Violations,
	IReadOnlyList<OvrSetupLevel> Levels,
	IReadOnlyList<OvrSetupItem> Items,
	IReadOnlyList<OvrSetupSanction> Sanctions,
	IReadOnlyList<OvrLevelPair> LevelMap,
	IReadOnlyList<OvrSanctionRule> SanctionMap);

/// <summary>A ticked violation after the check, with its trimmed "Others" text (BR-OVR-002).</summary>
public sealed record OvrResolvedViolation(OvrSetupViolation Violation, string? Specifics);

/// <summary>A ticked policy violation after the check, with its level (the snapshot, BR-OVR-005) and "Others" text.</summary>
public sealed record OvrResolvedItem(OvrSetupItem Item, OvrSetupLevel Level, string? Specifics);

/// <summary>The ticks to save (BR-OVR-001), in the order posted.</summary>
public sealed record OvrTicks(
	IReadOnlyList<OvrResolvedViolation> Violations,
	IReadOnlyList<OvrResolvedItem> Items,
	IReadOnlyList<OvrSetupSanction> Sanctions);

/// <summary>The ticks posted for a save.</summary>
public sealed record OvrTickInput(
	IReadOnlyList<OvrViolationTickRequest> Violations,
	IReadOnlyList<int> OffenseLevelIds,
	IReadOnlyList<OvrOffenseTickRequest> OffenseItems,
	IReadOnlyList<int> SanctionTypeIds);

/// <summary>
/// The ticks already saved on the report being edited. Ruling R14: a kept tick is exempt ONLY from "must be active"
/// (the setup may have retired it since); it must still fit the cascade of what is ticked now, as a new tick does.
/// </summary>
public sealed record OvrKeptTicks(
	IReadOnlySet<int> Violations,
	IReadOnlySet<int> Levels,
	IReadOnlySet<int> Items,
	IReadOnlySet<int> Sanctions)
{
	public static readonly OvrKeptTicks None = new(new HashSet<int>(), new HashSet<int>(), new HashSet<int>(), new HashSet<int>());
}

/// <summary>
/// BR-OVR-001: the OVR form's cascade, PURE (setup and ticks in, options out; no I/O), so the client's form, the
/// <c>GET /cascade</c> endpoint and the save check all answer from the same rules. Only active setup rows are ever
/// offered (ADR 0002), each list in display order (DisplayOrder, then id). Carried over from the old hook
/// (cas.opsportal.web.client/src/features/ovr/hooks/useOvrForm.js:71-179), except that "Others" is the item's
/// <c>RequiresExplanation</c> flag, not the hard-coded ids 9, 20, 24 and 39 for the policy items (useOvrForm.js:99, services/ovr.js:88, DataEntry.jsx:17-22) and 8 for the violation (DataEntry.jsx:16) (BR-OVR-002).
/// </summary>
public static class OvrCascade
{
	/// <summary>BR-OVR-001 (1): every active violation, in display order.</summary>
	public static IReadOnlyList<OvrSetupViolation> Violations(OvrSetup setup) =>
		setup.Violations.Where(v => v.IsActive).OrderBy(v => v.DisplayOrder ?? int.MaxValue).ThenBy(v => v.Id).ToList();

	/// <summary>
	/// BR-OVR-001 (2): nothing until a violation is ticked; then the active levels mapped to the ticked violations
	/// (union); every active level when ANY ticked violation has no active level mapped at all.
	/// </summary>
	public static IReadOnlyList<OvrSetupLevel> LevelsFor(OvrSetup setup, IReadOnlyCollection<int> violationIds)
	{
		if (violationIds.Count == 0) return [];

		var active = setup.Levels.Where(l => l.IsActive)
			.OrderBy(l => l.DisplayOrder ?? int.MaxValue).ThenBy(l => l.Id).ToList();
		var activeIds = active.Select(l => l.Id).ToHashSet();
		var mapped = setup.LevelMap.Where(m => activeIds.Contains(m.OffenseLevelId))
			.ToLookup(m => m.ViolationTypeId, m => m.OffenseLevelId);

		// BR-OVR-001: a ticked violation with no (active) level mapped falls back to every level (useOvrForm.js:84).
		if (violationIds.Any(v => !mapped[v].Any())) return active;

		var offered = violationIds.SelectMany(v => mapped[v]).ToHashSet();
		return active.Where(l => offered.Contains(l.Id)).ToList();
	}

	/// <summary>
	/// BR-OVR-001 (3): the policy-violation group of ONE ticked level. When every ticked violation has a (violation,
	/// level) map row, the active items of that level that belong to a ticked violation, plus the level's "Others"
	/// items (<c>RequiresExplanation</c>); when any ticked violation has no map row for the level, every active item
	/// of the level. Nothing when no violation is ticked.
	/// </summary>
	public static IReadOnlyList<OvrSetupItem> ItemsFor(OvrSetup setup, IReadOnlyCollection<int> violationIds, int levelId)
	{
		if (violationIds.Count == 0) return [];

		var ofLevel = setup.Items.Where(i => i.IsActive && i.OffenseLevelId == levelId)
			.OrderBy(i => i.DisplayOrder ?? int.MaxValue).ThenBy(i => i.Id).ToList();

		// BR-OVR-001: any ticked violation without a row for this level shows the whole level (useOvrForm.js:124-129).
		var mappedToLevel = setup.LevelMap.Where(m => m.OffenseLevelId == levelId).Select(m => m.ViolationTypeId).ToHashSet();
		if (violationIds.Any(v => !mappedToLevel.Contains(v))) return ofLevel;

		// BR-OVR-002: "Others" is the item's RequiresExplanation flag, not the old hard-coded ids.
		return ofLevel.Where(i => i.RequiresExplanation || (i.ViolationTypeId is { } v && violationIds.Contains(v))).ToList();
	}

	/// <summary>
	/// BR-OVR-001 (4): nothing until a violation and a level are ticked; then the active sanctions mapped to the
	/// ticked violation x level pairs (union); every active sanction when ANY ticked pair has no active sanction
	/// mapped (BR-OVR-008: the map is data).
	/// </summary>
	public static IReadOnlyList<OvrSetupSanction> SanctionsFor(OvrSetup setup, IReadOnlyCollection<int> violationIds,
		IReadOnlyCollection<int> levelIds)
	{
		if (violationIds.Count == 0 || levelIds.Count == 0) return [];

		var active = setup.Sanctions.Where(s => s.IsActive)
			.OrderBy(s => s.DisplayOrder ?? int.MaxValue).ThenBy(s => s.Id).ToList();
		var activeIds = active.Select(s => s.Id).ToHashSet();
		var mapped = setup.SanctionMap.Where(m => activeIds.Contains(m.SanctionTypeId))
			.ToLookup(m => (m.ViolationTypeId, m.OffenseLevelId), m => m.SanctionTypeId);

		var pairs = violationIds.SelectMany(v => levelIds.Select(l => (v, l))).ToList();

		// BR-OVR-001: a ticked pair with no (active) sanction mapped falls back to every sanction (useOvrForm.js:163-166).
		if (pairs.Any(p => !mapped[p].Any())) return active;

		var offered = pairs.SelectMany(p => mapped[p]).ToHashSet();
		return active.Where(s => offered.Contains(s.Id)).ToList();
	}

	/// <summary>
	/// BR-OVR-001: the options of every step for the given ticks (GET /cascade). A ticked level that is no longer
	/// offered gets no item group and does not count for the sanctions, so the client can drop its downstream ticks.
	/// </summary>
	public static OvrCascadeDto Options(OvrSetup setup, IReadOnlyCollection<int> violationIds, IReadOnlyCollection<int> levelIds)
	{
		var violations = violationIds.Distinct().ToList();
		var levels = LevelsFor(setup, violations);
		var tickedLevels = levels.Where(l => levelIds.Contains(l.Id)).ToList();

		return new OvrCascadeDto
		{
			Violations = Violations(setup)
				.Select(v => new OvrViolationOptionDto { ViolationTypeId = v.Id, Name = v.Name, RequiresExplanation = v.RequiresExplanation })
				.ToList(),
			OffenseLevels = levels.Select(l => new OvrOffenseLevelOptionDto { OffenseLevelId = l.Id, Name = l.Name }).ToList(),
			OffenseItemGroups = tickedLevels.Select(l => new OvrOffenseItemGroupDto
			{
				OffenseLevelId = l.Id,
				OffenseLevelName = l.Name,
				Items = ItemsFor(setup, violations, l.Id)
					.Select(i => new OvrOffenseItemOptionDto { OffenseItemId = i.Id, Name = i.Name, RequiresExplanation = i.RequiresExplanation })
					.ToList()
			}).ToList(),
			Sanctions = SanctionsFor(setup, violations, tickedLevels.Select(l => l.Id).ToList())
				.Select(s => new OvrSanctionOptionDto { SanctionTypeId = s.Id, Name = s.Name })
				.ToList()
		};
	}

	/// <summary>
	/// BR-OVR-001 / BR-OVR-002 (server enforcement, ruling for open question (am)): the ticks to save. Every tick must be
	/// offered by the cascade for the ticks above it; a tick in <paramref name="kept"/> is exempt ONLY from "must be
	/// active" (ruling R14): the cascade runs over the setup with the kept rows counted as active, so a kept item still
	/// needs its level ticked and its violation offered, and a kept sanction a ticked pair it is mapped to (or the
	/// fallback). Every ticked level needs a policy violation under it (R14: it is stored only through its items, so it
	/// is refused, never dropped). A RequiresExplanation violation or item needs its "Please specify:" text, trimmed
	/// (text on any other tick is dropped). Every refusal is collected and thrown as ONE 400, keyed to the tick
	/// (<c>Violations[i]</c>, <c>OffenseLevelIds[i]</c>, <c>OffenseItems[i]</c>, <c>SanctionTypeIds[i]</c>, and
	/// <c>.Specifics</c>). The composite FKs are the database backstop.
	/// </summary>
	public static OvrTicks Resolve(OvrSetup setup, OvrTickInput input, OvrKeptTicks kept)
	{
		// R14: kept rows are treated as active; nothing else about them is exempt.
		setup = WithKeptActive(setup, kept);

		var errors = new Dictionary<string, string[]>();
		var violationsById = setup.Violations.ToDictionary(v => v.Id);
		var levelsById = setup.Levels.ToDictionary(l => l.Id);
		var itemsById = setup.Items.ToDictionary(i => i.Id);
		var sanctionsById = setup.Sanctions.ToDictionary(s => s.Id);

		// (1) violations: active (or kept).
		var violations = new List<OvrResolvedViolation>();
		for (var i = 0; i < input.Violations.Count; i++)
		{
			var tick = input.Violations[i];
			if (!violationsById.TryGetValue(tick.ViolationTypeId, out var violation)
				|| !violation.IsActive
				|| violations.Any(v => v.Violation.Id == violation.Id))
			{
				errors[$"Violations[{i}]"] = [OvrMessages.ViolationNotOffered];
				continue;
			}

			// BR-OVR-002: "Others (please specify)".
			if (Specifics(violation.RequiresExplanation, tick.Specifics, $"Violations[{i}].Specifics", errors, out var text))
				violations.Add(new OvrResolvedViolation(violation, text));
		}

		var violationIds = violations.Select(v => v.Violation.Id).ToList();

		// (2) levels: offered for the ticked violations.
		var offeredLevels = LevelsFor(setup, violationIds).Select(l => l.Id).ToHashSet();
		var levels = new List<OvrSetupLevel>();
		for (var i = 0; i < input.OffenseLevelIds.Count; i++)
		{
			var id = input.OffenseLevelIds[i];
			if (!levelsById.TryGetValue(id, out var level) || !offeredLevels.Contains(id) || levels.Contains(level))
			{
				errors[$"OffenseLevelIds[{i}]"] = [OvrMessages.LevelNotOffered];
				continue;
			}

			// R14: a level is stored only through its policy violations, so one must be ticked under it (judged on the
			// posted items, so an item refused below does not also refuse its level).
			if (!input.OffenseItems.Any(t => itemsById.TryGetValue(t.OffenseItemId, out var posted) && posted.OffenseLevelId == id))
			{
				errors[$"OffenseLevelIds[{i}]"] = [OvrMessages.LevelWithoutItem];
				continue;
			}

			levels.Add(level);
		}

		var levelIds = levels.Select(l => l.Id).ToList();

		// (3) policy violations: under a ticked level and offered in that level's group.
		var items = new List<OvrResolvedItem>();
		for (var i = 0; i < input.OffenseItems.Count; i++)
		{
			var tick = input.OffenseItems[i];
			var level = itemsById.TryGetValue(tick.OffenseItemId, out var item) && item.OffenseLevelId is { } l
				? levels.FirstOrDefault(x => x.Id == l)
				: null;
			if (item is null || level is null
				|| !ItemsFor(setup, violationIds, level.Id).Contains(item)
				|| items.Any(x => x.Item.Id == item.Id))
			{
				errors[$"OffenseItems[{i}]"] = [OvrMessages.ItemNotOffered];
				continue;
			}

			// BR-OVR-002: the "Others" item of a level.
			if (Specifics(item.RequiresExplanation, tick.Specifics, $"OffenseItems[{i}].Specifics", errors, out var text))
				items.Add(new OvrResolvedItem(item, level, text));
		}

		// (4) sanctions: offered for the ticked violation x level pairs (the levels that passed above).
		var offeredSanctions = SanctionsFor(setup, violationIds, levelIds).Select(s => s.Id).ToHashSet();
		var sanctions = new List<OvrSetupSanction>();
		for (var i = 0; i < input.SanctionTypeIds.Count; i++)
		{
			var id = input.SanctionTypeIds[i];
			if (!sanctionsById.TryGetValue(id, out var sanction) || !offeredSanctions.Contains(id) || sanctions.Contains(sanction))
			{
				errors[$"SanctionTypeIds[{i}]"] = [OvrMessages.SanctionNotOffered];
				continue;
			}

			sanctions.Add(sanction);
		}

		if (errors.Count > 0) throw new Common.Exceptions.ValidationException(errors);
		return new OvrTicks(violations, items, sanctions);
	}

	/// <summary>
	/// Ruling R14: the setup as an edit sees it, with the rows already on the report counted as active. Only the
	/// active flag changes, so the maps (and the fallbacks) judge kept ticks exactly as they judge new ones.
	/// </summary>
	private static OvrSetup WithKeptActive(OvrSetup setup, OvrKeptTicks kept) => setup with
	{
		Violations = setup.Violations.Select(v => kept.Violations.Contains(v.Id) ? v with { IsActive = true } : v).ToList(),
		Levels = setup.Levels.Select(l => kept.Levels.Contains(l.Id) ? l with { IsActive = true } : l).ToList(),
		Items = setup.Items.Select(i => kept.Items.Contains(i.Id) ? i with { IsActive = true } : i).ToList(),
		Sanctions = setup.Sanctions.Select(s => kept.Sanctions.Contains(s.Id) ? s with { IsActive = true } : s).ToList()
	};

	/// <summary>BR-OVR-002: required (trimmed) text on a RequiresExplanation tick; dropped on any other.</summary>
	private static bool Specifics(bool required, string? posted, string key, Dictionary<string, string[]> errors, out string? text)
	{
		text = null;
		if (!required) return true;

		if (string.IsNullOrWhiteSpace(posted))
		{
			errors[key] = [OvrMessages.SpecificsRequired];
			return false;
		}

		text = posted.Trim();
		return true;
	}
}
