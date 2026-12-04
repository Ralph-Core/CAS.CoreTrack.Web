using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Views.Hris;

namespace CAS.CoreTrack.Application.Features.FileManager;

/// <summary>One fmg.Folders row as the tree logic needs it.</summary>
internal sealed record FolderNode(int FolderId, int? ParentFolderId, string FolderName, bool IsDeleted, DateTime? DeletedAt,
	int? DeletedBy, DateTime CreatedAt, bool Purged);

/// <summary>
/// Ruling R16's recursive questions (descendants, breadcrumb, move-into-descendant) over the WHOLE folder table, loaded
/// once per request: the File Manager is Admin only and holds organisation folders, so the table is small, and one
/// plain query is portable (SQL Server and the SQLite test database) where a recursive CTE would need raw SQL outside
/// Application. Live and trashed folders are both loaded; purged folders are flagged.
/// </summary>
internal sealed class FolderMap
{
	private readonly Dictionary<int, FolderNode> _byId;
	private readonly ILookup<int?, FolderNode> _children;

	public FolderMap(IReadOnlyCollection<FolderNode> folders)
	{
		_byId = folders.ToDictionary(f => f.FolderId);
		_children = folders.ToLookup(f => f.ParentFolderId);
	}

	public FolderNode? Find(int id) => _byId.GetValueOrDefault(id);

	public IEnumerable<FolderNode> All => _byId.Values;

	public IEnumerable<FolderNode> Live => _byId.Values.Where(f => !f.IsDeleted);

	public IEnumerable<FolderNode> ChildrenOf(int? folderId) => _children[folderId];

	/// <summary>Top level first, ending with <paramref name="folderId"/>; empty for the top level.</summary>
	public List<FolderNode> PathTo(int? folderId)
	{
		var path = new List<FolderNode>();
		var seen = new HashSet<int>();
		for (var id = folderId; id is { } current && seen.Add(current) && Find(current) is { } node; id = node.ParentFolderId)
			path.Add(node);
		path.Reverse();
		return path;
	}

	/// <summary>"Forms / 2026" for the folder; empty for the top level.</summary>
	public string Location(int? folderId) => string.Join(" / ", PathTo(folderId).Select(f => f.FolderName));

	/// <summary>True when <paramref name="candidate"/> is <paramref name="folderId"/> or below it (R16: a move there is 409).</summary>
	public bool IsSelfOrDescendant(int candidate, int folderId) => PathTo(candidate).Any(f => f.FolderId == folderId);

	/// <summary>BR-FMG-003: <paramref name="root"/> and every LIVE folder below it (what a folder delete trashes).</summary>
	public List<int> LiveSubtree(int root) => Subtree(root, f => !f.IsDeleted);

	/// <summary>
	/// BR-FMG-003: <paramref name="root"/> and the trashed, unpurged folders below it that carry ITS stamp, reached
	/// through folders carrying it (what a folder restore or purge covers; an earlier separately-trashed sub-folder has
	/// another stamp and stays).
	/// </summary>
	public List<int> StampedSubtree(FolderNode root) =>
		Subtree(root.FolderId, f => f.IsDeleted && !f.Purged && f.DeletedAt == root.DeletedAt);

	/// <summary>
	/// BR-FMG-003 / final review I1 ruling (a): <paramref name="root"/> and EVERY trashed, unpurged folder below it,
	/// whatever its stamp (what a folder purge covers).
	/// </summary>
	public List<int> TrashedSubtree(FolderNode root) => Subtree(root.FolderId, f => f.IsDeleted && !f.Purged);

	/// <summary>Live sub-folders below each folder, summed with <paramref name="filesPerFolder"/> (the recursive size).</summary>
	public long LiveSize(int folderId, IReadOnlyDictionary<int, (int Count, long Bytes)> filesPerFolder) =>
		LiveSubtree(folderId).Sum(id => filesPerFolder.TryGetValue(id, out var files) ? files.Bytes : 0L);

	private List<int> Subtree(int root, Func<FolderNode, bool> follow)
	{
		var result = new List<int> { root };
		var seen = new HashSet<int> { root };
		for (var i = 0; i < result.Count; i++)
			foreach (var child in ChildrenOf(result[i]))
				if (follow(child) && seen.Add(child.FolderId))
					result.Add(child.FolderId);
		return result;
	}
}

/// <summary>
/// The queries and writes the File Manager services share: the folder map, live lookups (trashed = 404), the
/// case-insensitive unique-name checks (BR-FMG-002) and the activity log (R16).
/// </summary>
internal sealed class FileManagerData(IUnitOfWork unitOfWork, IQueryExecutor executor)
{
	/// <summary>The filtered unique indexes behind the name checks (the race after the service check, R16).</summary>
	public const string FileNameIndex = "UX_Files_Folder_Name_Active";
	public const string FolderNameIndex = "UX_Folders_Parent_Name_Active";

	public IQueryable<FileManagerFolder> Folders => unitOfWork.Repository<FileManagerFolder>().Query();

	public IQueryable<FileManagerFile> Files => unitOfWork.Repository<FileManagerFile>().Query();

	public IQueryable<FileManagerActivity> Activities => unitOfWork.Repository<FileManagerActivity>().Query();

	/// <summary>Files with a PURGE row: the disk file is gone; the row stays (BR-SIG-007) and it never comes back.</summary>
	public IQueryable<FileManagerFile> Unpurged(IQueryable<FileManagerFile> files) =>
		files.Where(f => !f.Activities.Any(a => a.Action == FileManagerActions.Purge));

	public async Task<FolderMap> FolderMapAsync(CancellationToken ct)
	{
		var purged = (await executor.ToListAsync(Activities
			.Where(a => a.FolderId != null && a.Action == FileManagerActions.Purge)
			.Select(a => a.FolderId!.Value).Distinct(), ct)).ToHashSet();
		var rows = await executor.ToListAsync(Folders.Select(f => new
		{
			f.FolderId, f.ParentFolderId, f.FolderName, f.IsDeleted, f.DeletedAt, f.DeletedBy, f.CreatedAt
		}), ct);
		return new FolderMap(rows.Select(f => new FolderNode(f.FolderId, f.ParentFolderId, f.FolderName, f.IsDeleted, f.DeletedAt,
			f.DeletedBy, f.CreatedAt, purged.Contains(f.FolderId))).ToList());
	}

	/// <summary>A live folder of the map, or the 404 of a missing one (trashed counts as missing, R16).</summary>
	public static FolderNode LiveFolder(FolderMap map, int id) =>
		map.Find(id) is { IsDeleted: false } folder ? folder : throw FolderNotFound(id);

	public static NotFoundException FolderNotFound(int id) => NotFoundException.For("Folder", id);

	public static NotFoundException FileNotFound(int id) => NotFoundException.For("File", id);

	/// <summary>BR-FMG-002: a live sibling folder already has this name (case-insensitive), <paramref name="exceptId"/> aside.</summary>
	public static bool FolderNameTaken(FolderMap map, int? parentId, string name, int? exceptId = null) =>
		map.ChildrenOf(parentId).Any(f => !f.IsDeleted && f.FolderId != exceptId
			&& string.Equals(f.FolderName, name, StringComparison.OrdinalIgnoreCase));

	/// <summary>BR-FMG-002: a live file in the folder already has one of these names (case-insensitive), <paramref name="exceptId"/> aside.</summary>
	public async Task<bool> FileNameTakenAsync(int? folderId, IReadOnlyCollection<string> names, int? exceptId, CancellationToken ct)
	{
		var live = await executor.ToListAsync(Files
			.Where(f => f.FolderId == folderId && !f.IsDeleted && f.FileId != exceptId)
			.Select(f => f.FileName), ct);
		var taken = live.ToHashSet(StringComparer.OrdinalIgnoreCase);
		return names.Any(taken.Contains);
	}

	/// <summary>R16: one fmg.ActivityLog row. PerformedAt explicit (ADR 0009: the GETDATE() default never fills it).</summary>
	public Task LogAsync(string action, int performedBy, DateTime at, int? fileId = null, int? folderId = null,
		string? oldValue = null, string? newValue = null, FileManagerFile? newFile = null, FileManagerFolder? newFolder = null,
		CancellationToken ct = default) =>
		unitOfWork.Repository<FileManagerActivity>().AddAsync(new FileManagerActivity
		{
			Action = action,
			FileId = fileId,
			File = newFile,
			FolderId = folderId,
			Folder = newFolder,
			OldValue = oldValue,
			NewValue = newValue,
			PerformedBy = performedBy,
			PerformedAt = at
		}, ct);

	/// <summary>
	/// HRIS names ("First Last") of the given employee ids in ONE query over app.OperationEmployeeView, as the sibling
	/// readers resolve people (an active row wins when the view repeats an employee); an id the view does not know is
	/// "Employee #id". Never logged.
	/// </summary>
	public async Task<Dictionary<int, string>> NamesAsync(IEnumerable<int> employeeIds, CancellationToken ct)
	{
		var wanted = employeeIds.Distinct().ToList();
		if (wanted.Count == 0) return [];
		var rows = await executor.ToListAsync(unitOfWork.Repository<VwOperationEmployee>().Query()
			.Where(e => wanted.Contains(e.EmployeeId))
			.Select(e => new { e.EmployeeId, e.FirstName, e.LastName, e.IsActive }), ct);
		var known = rows.GroupBy(r => r.EmployeeId)
			.ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.IsActive).Select(r => $"{r.FirstName} {r.LastName}").First());
		return wanted.ToDictionary(id => id, id => known.GetValueOrDefault(id) ?? $"Employee #{id}");
	}

	/// <summary>A folder id as the activity log's Old/NewValue of a MOVE (null = the top level).</summary>
	public static string? FolderValue(int? folderId) => folderId?.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
