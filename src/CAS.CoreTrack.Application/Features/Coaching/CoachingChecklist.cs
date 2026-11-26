using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;

namespace CAS.CoreTrack.Application.Features.Coaching;

/// <summary>A tick as it will be saved: the category it sits under, the item, and the "Others" text (null when not kept).</summary>
internal sealed record CoachingTick(int CategoryId, int ItemId, string? Specifics);

/// <summary>
/// The checklist settings (cch.Categories, cch.Items, cch.CategoryItemMap, cch.DepartmentItemMap) read once per
/// request and judged in memory: four small lookup tables (19 items seeded), so the form, the tick checks and the
/// detail's merged checklist all apply the SAME rules (BR-CCH-005, rulings R7 and R8):
/// <list type="bullet">
/// <item>Offered on a new log = active category, active item, a member of the category, and fitting the
/// department.</item>
/// <item>Membership: a category with any CategoryItemMap rows holds exactly those items (ordered by the map's
/// DisplayOrder, then the item's); a category with no map rows falls back to <c>Items.CoachingCategoryId</c>.</item>
/// <item>Department fit (design note 4, BR-SIG-009): an item with no DepartmentItemMap rows fits every department;
/// an item with rows fits only those. With no department known, only unrestricted items fit.</item>
/// </list>
/// </summary>
internal sealed class CoachingChecklist
{
	private sealed record Category(int Id, string Code, string Name, int? Order, bool IsActive);

	private sealed record Item(int Id, int? CategoryId, string Code, string Name, int? Order, bool IsActive, bool RequiresExplanation);

	private sealed record Member(Item Item, int? MapOrder);

	private readonly IReadOnlyList<Category> _categories;
	private readonly IReadOnlyDictionary<int, Item> _items;
	private readonly ILookup<int, (int ItemId, int? Order)> _categoryMaps;
	private readonly ILookup<int, int> _departmentsByItem;

	private CoachingChecklist(IReadOnlyList<Category> categories, IReadOnlyDictionary<int, Item> items,
		ILookup<int, (int ItemId, int? Order)> categoryMaps, ILookup<int, int> departmentsByItem)
	{
		_categories = categories;
		_items = items;
		_categoryMaps = categoryMaps;
		_departmentsByItem = departmentsByItem;
	}

	public static async Task<CoachingChecklist> LoadAsync(IUnitOfWork unitOfWork, IQueryExecutor executor, CancellationToken ct)
	{
		var categories = await executor.ToListAsync(unitOfWork.Repository<CoachingCategory>().Query()
			.Select(c => new Category(c.CoachingCategoryId, c.CategoryCode, c.CategoryName, c.DisplayOrder, c.IsActive)), ct);
		var items = await executor.ToListAsync(unitOfWork.Repository<CoachingItem>().Query()
			.Select(i => new Item(i.CoachingItemId, i.CoachingCategoryId, i.ItemCode, i.ItemName, i.DisplayOrder, i.IsActive,
				i.RequiresExplanation)), ct);
		var categoryMaps = await executor.ToListAsync(unitOfWork.Repository<CoachingCategoryItemMap>().Query()
			.Select(m => new { m.CoachingCategoryId, m.CoachingItemId, m.DisplayOrder }), ct);
		var departmentMaps = await executor.ToListAsync(unitOfWork.Repository<CoachingDepartmentItemMap>().Query()
			.Select(m => new { m.CoachingItemId, m.DepartmentId }), ct);

		return new CoachingChecklist(
			categories.OrderBy(c => c.Order ?? int.MaxValue).ThenBy(c => c.Id).ToList(),
			items.ToDictionary(i => i.Id),
			categoryMaps.ToLookup(m => m.CoachingCategoryId, m => (m.CoachingItemId, m.DisplayOrder)),
			departmentMaps.ToLookup(m => m.CoachingItemId, m => m.DepartmentId));
	}

	/// <summary>BR-CCH-005 / ruling R7: what a new log for <paramref name="departmentId"/> offers.</summary>
	public IReadOnlyList<CoachingFormCategoryDto> Form(int? departmentId) =>
		_categories.Where(c => c.IsActive)
			.Select(c => new CoachingFormCategoryDto
			{
				CategoryId = c.Id,
				Code = c.Code,
				Name = c.Name,
				Items = Members(c.Id).Where(m => IsOffered(m.Item, departmentId))
					.Select(m => new CoachingFormItemDto
					{
						ItemId = m.Item.Id,
						Code = m.Item.Code,
						Name = m.Item.Name,
						RequiresExplanation = m.Item.RequiresExplanation
					}).ToList()
			}).ToList();

	/// <summary>
	/// The detail's checklist (BR-CCH-005): what a new log for the department would offer, plus every category and
	/// item the log has a tick in, retired or not. Ticked items keep their saved text.
	/// </summary>
	public IReadOnlyList<CoachingChecklistCategoryDto> ForLog(int? departmentId, IReadOnlyCollection<CoachingTick> ticks)
	{
		var ticked = ticks.ToDictionary(t => (t.CategoryId, t.ItemId));
		var result = new List<CoachingChecklistCategoryDto>();

		foreach (var category in _categories)
		{
			var mine = ticks.Where(t => t.CategoryId == category.Id).ToList();
			if (!category.IsActive && mine.Count == 0) continue;

			var members = Members(category.Id).ToList();
			var shown = members
				.Where(m => (category.IsActive && IsOffered(m.Item, departmentId)) || ticked.ContainsKey((category.Id, m.Item.Id)))
				.ToList();
			// A tick on an item no longer mapped to the category still shows (kept on old logs), last.
			foreach (var tick in mine.Where(t => shown.All(m => m.Item.Id != t.ItemId)))
				if (_items.TryGetValue(tick.ItemId, out var item))
					shown.Add(new Member(item, int.MaxValue));

			result.Add(new CoachingChecklistCategoryDto
			{
				CategoryId = category.Id,
				Code = category.Code,
				Name = category.Name,
				IsActive = category.IsActive,
				Items = shown.Select(m =>
				{
					var tick = ticked.GetValueOrDefault((category.Id, m.Item.Id));
					return new CoachingChecklistItemDto
					{
						ItemId = m.Item.Id,
						Code = m.Item.Code,
						Name = m.Item.Name,
						RequiresExplanation = m.Item.RequiresExplanation,
						IsActive = category.IsActive && IsOffered(m.Item, departmentId),
						IsTicked = tick is not null,
						Specifics = tick?.Specifics
					};
				}).ToList()
			});
		}

		return result;
	}

	/// <summary>
	/// Ruling R8: the ticks to save. A tick in <paramref name="kept"/> (already on the log being edited) may stay
	/// whatever the settings say now; any other tick must be offered for the department (400 "Ticks[i]"). An "Others"
	/// tick needs non-blank text (BR-CCH-002, 400 "Ticks[i].Specifics"); text on any other item is dropped.
	/// </summary>
	public IReadOnlyList<CoachingTick> Resolve(IReadOnlyList<CoachingTickRequest>? requested, int? departmentId,
		IReadOnlySet<(int CategoryId, int ItemId)> kept)
	{
		var errors = new Dictionary<string, string[]>();
		var result = new List<CoachingTick>();

		for (var i = 0; i < (requested?.Count ?? 0); i++)
		{
			var tick = requested![i];
			var key = (tick.CategoryId, tick.ItemId);
			_items.TryGetValue(tick.ItemId, out var item);

			// BR-CCH-005: a new tick must be offered now; a kept one may be retired since.
			if (item is null || (!kept.Contains(key) && !IsOfferedUnder(tick.CategoryId, item, departmentId)))
			{
				errors[$"Ticks[{i}]"] = [CoachingMessages.ItemNotOffered];
				continue;
			}

			// BR-CCH-002: "Others" needs text; the old form trims first.
			if (item.RequiresExplanation)
			{
				if (string.IsNullOrWhiteSpace(tick.Specifics))
				{
					errors[$"Ticks[{i}].Specifics"] = [CoachingMessages.OthersRequired(CategoryCode(tick.CategoryId))];
					continue;
				}

				result.Add(new CoachingTick(tick.CategoryId, tick.ItemId, tick.Specifics.Trim()));
			}
			else
			{
				result.Add(new CoachingTick(tick.CategoryId, tick.ItemId, null)); // ruling R8: not stored
			}
		}

		if (errors.Count > 0) throw new ValidationException(errors);
		return result;
	}

	private string CategoryCode(int categoryId) => _categories.FirstOrDefault(c => c.Id == categoryId)?.Code ?? string.Empty;

	private bool IsOfferedUnder(int categoryId, Item item, int? departmentId) =>
		_categories.Any(c => c.Id == categoryId && c.IsActive)
		&& Members(categoryId).Any(m => m.Item.Id == item.Id)
		&& IsOffered(item, departmentId);

	/// <summary>Active and fitting the department (the category is judged by the caller).</summary>
	private bool IsOffered(Item item, int? departmentId)
	{
		if (!item.IsActive) return false;
		var limits = _departmentsByItem[item.Id].ToList();
		// Design note 4 / BR-SIG-009: no rows = every department.
		return limits.Count == 0 || (departmentId is { } department && limits.Contains(department));
	}

	/// <summary>Ruling R7: the category's items in display order, active or not.</summary>
	private IEnumerable<Member> Members(int categoryId)
	{
		var maps = _categoryMaps[categoryId].ToList();
		var members = maps.Count > 0
			? maps.Where(m => _items.ContainsKey(m.ItemId)).Select(m => new Member(_items[m.ItemId], m.Order))
			: _items.Values.Where(i => i.CategoryId == categoryId).Select(i => new Member(i, null));

		return members
			.OrderBy(m => m.MapOrder ?? int.MaxValue)
			.ThenBy(m => m.Item.Order ?? int.MaxValue)
			.ThenBy(m => m.Item.Id);
	}
}
