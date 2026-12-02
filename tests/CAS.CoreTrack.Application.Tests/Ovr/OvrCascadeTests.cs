using CAS.CoreTrack.Application.Features.Ovr;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>
/// BR-OVR-001: the pure cascade (<see cref="OvrCascade"/>) over a small setup. The ids say what a row is: violations
/// 1x, levels 2x, items 3xx, sanctions 4x; a 9 marks a retired (inactive) row.
/// </summary>
public sealed class OvrCascadeTests
{
	// Violations: Ops House Rules (mapped to Moderate + Serious), Training COC (Serious + Extreme), Others (unmapped).
	public const int HouseRules = 11, TrainingCoc = 12, OthersViolation = 13, RetiredViolation = 19;

	// Levels
	public const int Moderate = 21, Serious = 22, Extreme = 23, RetiredLevel = 29;

	// Items: (violation, level)
	public const int LateLogin = 311;        // House Rules, Moderate
	public const int Sleeping = 312;         // House Rules, Serious
	public const int Cheating = 322;         // Training COC, Serious
	public const int Fraud = 323;            // Training COC, Extreme
	public const int SeriousOthers = 302;    // no violation, Serious, RequiresExplanation
	public const int RetiredItem = 319;      // House Rules, Serious, retired

	// Sanctions
	public const int Verbal = 41, Written = 42, Final = 43, Suspension = 44, RetiredSanction = 49;

	public static readonly OvrSetup Setup = new(
		Violations:
		[
			new(TrainingCoc, "TCOC", "Training COC", false, 2, true),
			new(HouseRules, "OHR", "Ops House Rules", false, 1, true),
			new(OthersViolation, "OTH", "Others", true, 3, true),
			new(RetiredViolation, "OLD", "Retired violation", false, 0, false),
		],
		Levels:
		[
			new(Serious, "SER", "Serious", 2, true),
			new(Moderate, "MOD", "Moderate", 1, true),
			new(Extreme, "EXT", "Extreme", 3, true),
			new(RetiredLevel, "OLDL", "Retired level", 0, false),
		],
		Items:
		[
			new(LateLogin, HouseRules, Moderate, "LATE", "Late login", false, 1, true),
			new(Sleeping, HouseRules, Serious, "SLEEP", "Sleeping on duty", false, 1, true),
			new(Cheating, TrainingCoc, Serious, "CHEAT", "Cheating on an assessment", false, 2, true),
			new(Fraud, TrainingCoc, Extreme, "FRAUD", "Fraud", false, 1, true),
			new(SeriousOthers, null, Serious, "SER-OTH", "Others", true, 9, true),
			new(RetiredItem, HouseRules, Serious, "OLDI", "Retired item", false, 0, false),
		],
		Sanctions:
		[
			new(Written, "WW", "Written Warning", 2, true),
			new(Verbal, "VW", "Verbal Warning", 1, true),
			new(Final, "FWW", "Final Written Warning", 3, true),
			new(Suspension, "SUS", "Suspension", 4, true),
			new(RetiredSanction, "OLDS", "Retired sanction", 0, false),
		],
		LevelMap:
		[
			new(HouseRules, Moderate), new(HouseRules, Serious), new(HouseRules, RetiredLevel),
			new(TrainingCoc, Serious), new(TrainingCoc, Extreme),
		],
		SanctionMap:
		[
			new(HouseRules, Moderate, Verbal),
			new(HouseRules, Serious, Written), new(HouseRules, Serious, Final), new(HouseRules, Serious, RetiredSanction),
			new(TrainingCoc, Serious, Final), new(TrainingCoc, Serious, Suspension),
			// Training COC + Extreme is mapped only to a retired sanction: no ACTIVE mapping, so it falls back.
			new(TrainingCoc, Extreme, RetiredSanction),
		]);

	private static int[] Ids(IEnumerable<OvrSetupLevel> rows) => rows.Select(r => r.Id).ToArray();
	private static int[] Ids(IEnumerable<OvrSetupItem> rows) => rows.Select(r => r.Id).ToArray();
	private static int[] Ids(IEnumerable<OvrSetupSanction> rows) => rows.Select(r => r.Id).ToArray();

	[Fact]
	public void BR_OVR_001_cascade_narrows()
	{
		// (1) every active violation, in display order.
		Assert.Equal([HouseRules, TrainingCoc, OthersViolation], OvrCascade.Violations(Setup).Select(v => v.Id));

		// (2) nothing before a violation is ticked; "Ops House Rules" offers Moderate and Serious, not Extreme (the
		// acceptance example) and never a retired level; two violations offer the union.
		Assert.Empty(OvrCascade.LevelsFor(Setup, []));
		Assert.Equal([Moderate, Serious], Ids(OvrCascade.LevelsFor(Setup, [HouseRules])));
		Assert.Equal([Moderate, Serious, Extreme], Ids(OvrCascade.LevelsFor(Setup, [HouseRules, TrainingCoc])));

		// (3) every ticked violation is mapped to Serious: only their Serious items plus the Serious "Others" item.
		Assert.Equal([Sleeping, SeriousOthers], Ids(OvrCascade.ItemsFor(Setup, [HouseRules], Serious)));
		Assert.Equal([Sleeping, Cheating, SeriousOthers], Ids(OvrCascade.ItemsFor(Setup, [HouseRules, TrainingCoc], Serious)));
		Assert.Empty(OvrCascade.ItemsFor(Setup, [], Serious));

		// (4) nothing until a violation AND a level are ticked; then the mapped active sanctions, in display order.
		Assert.Empty(OvrCascade.SanctionsFor(Setup, [HouseRules], []));
		Assert.Empty(OvrCascade.SanctionsFor(Setup, [], [Serious]));
		Assert.Equal([Written, Final], Ids(OvrCascade.SanctionsFor(Setup, [HouseRules], [Serious])));
		Assert.Equal([Verbal, Written, Final], Ids(OvrCascade.SanctionsFor(Setup, [HouseRules], [Moderate, Serious])));
		Assert.Equal([Written, Final, Suspension], Ids(OvrCascade.SanctionsFor(Setup, [HouseRules, TrainingCoc], [Serious])));
	}

	[Fact]
	public void BR_OVR_001_a_violation_with_no_level_mapped_offers_every_active_level()
	{
		Assert.Equal([Moderate, Serious, Extreme], Ids(OvrCascade.LevelsFor(Setup, [OthersViolation])));
		Assert.Equal([Moderate, Serious, Extreme], Ids(OvrCascade.LevelsFor(Setup, [HouseRules, OthersViolation])));
	}

	[Fact]
	public void BR_OVR_001_one_ticked_violation_unmapped_for_the_level_offers_every_item_of_that_level()
	{
		// Training COC has no Moderate row, so Moderate offers every active Moderate item.
		Assert.Equal([LateLogin], Ids(OvrCascade.ItemsFor(Setup, [HouseRules, TrainingCoc], Moderate)));
		// "Others" is mapped nowhere, so Serious offers every active Serious item (Cheating included, retired not).
		Assert.Equal([Sleeping, Cheating, SeriousOthers], Ids(OvrCascade.ItemsFor(Setup, [HouseRules, OthersViolation], Serious)));
	}

	private static OvrTickInput Ticks(int[] violations, int[] levels, int[] items, int[] sanctions) => new(
		violations.Select(v => new OvrViolationTickRequest { ViolationTypeId = v }).ToList(), levels,
		items.Select(i => new OvrOffenseTickRequest { OffenseItemId = i }).ToList(), sanctions);

	[Fact]
	public void BR_OVR_001_kept_ticks_are_exempt_only_from_the_active_check()
	{
		var kept = new OvrKeptTicks(new HashSet<int>(), new HashSet<int>(), new HashSet<int> { RetiredItem },
			new HashSet<int> { RetiredSanction });

		// A retired item and sanction already on the report may stay while they still fit the ticks ...
		var ticks = OvrCascade.Resolve(Setup, Ticks([HouseRules], [Serious], [RetiredItem], [RetiredSanction]), kept);
		Assert.Equal([RetiredItem], ticks.Items.Select(i => i.Item.Id));
		Assert.Equal([RetiredSanction], ticks.Sanctions.Select(s => s.Id));

		// ... but not once the violation they belong to is unticked (Training COC x Serious is mapped, so only its own
		// items and the "Others" item are offered, and its sanctions are Final and Suspension).
		var error = Assert.Throws<CAS.CoreTrack.Application.Common.Exceptions.ValidationException>(() =>
			OvrCascade.Resolve(Setup, Ticks([TrainingCoc], [Serious], [RetiredItem], [RetiredSanction]), kept));
		Assert.Equal([OvrMessages.ItemNotOffered], error.Errors["OffenseItems[0]"]);
		Assert.Equal([OvrMessages.SanctionNotOffered], error.Errors["SanctionTypeIds[0]"]);
	}

	[Fact]
	public void BR_OVR_001_a_ticked_level_without_a_policy_violation_is_refused()
	{
		// Ruling R14: Moderate has no item under it; it would not be stored, so it is refused, never dropped.
		var error = Assert.Throws<CAS.CoreTrack.Application.Common.Exceptions.ValidationException>(() =>
			OvrCascade.Resolve(Setup, Ticks([HouseRules], [Moderate, Serious], [Sleeping], [Verbal]), OvrKeptTicks.None));
		Assert.Equal([OvrMessages.LevelWithoutItem], error.Errors["OffenseLevelIds[0]"]);
		// Verbal was offered only through House Rules x Moderate, so it has no justifying level left either.
		Assert.Equal([OvrMessages.SanctionNotOffered], error.Errors["SanctionTypeIds[0]"]);
		Assert.Equal(2, error.Errors.Count);
	}

	[Fact]
	public void BR_OVR_001_unmapped_sanctions_fall_back_to_all()
	{
		string[] all = ["Verbal Warning", "Written Warning", "Final Written Warning", "Suspension"];

		// A ticked pair with no sanction row at all (Ops House Rules x Extreme) offers every active sanction ...
		Assert.Equal(all, OvrCascade.SanctionsFor(Setup, [HouseRules], [Serious, Extreme]).Select(s => s.Name));
		// ... so does a pair mapped only to a retired sanction (Training COC x Extreme) ...
		Assert.Equal(all, OvrCascade.SanctionsFor(Setup, [TrainingCoc], [Extreme]).Select(s => s.Name));
		// ... and a violation with no map row at all; the retired sanction is never offered.
		Assert.DoesNotContain(RetiredSanction, Ids(OvrCascade.SanctionsFor(Setup, [OthersViolation], [Serious])));
		Assert.Equal(4, OvrCascade.SanctionsFor(Setup, [OthersViolation], [Serious]).Count);
	}
}
