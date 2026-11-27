using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Pips;
using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Pips.PipDb;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Pips;

/// <summary>The PIP service tests' shared harness: one request per call, request builders and table probes.</summary>
public abstract class PipTestBase : IDisposable
{
	protected const string Png = Records.TestPngs.DataUrl;

	/// <summary>A TL of Alpha team who is not in the org chart (the "other TL" who wrote a PIP).</summary>
	protected const int OtherTl = 4;

	protected static readonly DateOnly PeriodStart = new(2026, 12, 1);
	protected static readonly DateOnly PeriodEnd = new(2026, 12, 11); // 11 days: 1.57 weeks

	protected readonly PipDb Pip = new();
	protected readonly ScorecardDb Db;

	protected PipTestBase() => Db = Pip.Db;

	public void Dispose()
	{
		Pip.Dispose();
		GC.SuppressFinalize(this);
	}

	// ---- one request per call ----------------------------------------------------------------

	protected async Task<T> As<T>(int employeeId, Func<IPipService, Task<T>> call, params string[] codes)
	{
		await using var request = Db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IPipService>());
	}

	protected async Task<T> CheckIns<T>(int employeeId, Func<IPipCheckInService, Task<T>> call, params string[] codes)
	{
		await using var request = Db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IPipCheckInService>());
	}

	protected async Task<T> Docs<T>(int employeeId, Func<IPipDocumentService, Task<T>> call, params string[] codes)
	{
		await using var request = Db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IPipDocumentService>());
	}

	// ---- requests ----------------------------------------------------------------------------

	protected static PipIssueRequest Issue(string issue = "Late logins", string? details = "Five late logins in November.") =>
		new() { Issue = issue, IssueDetails = details };

	protected static CreatePipRequest NewPip(int employeeId, params PipIssueRequest[] issues) => new()
	{
		EmployeeId = employeeId,
		L1ManagerId = TlA,
		L2ManagerId = Admin,
		PeriodStart = PeriodStart,
		PeriodEnd = PeriodEnd,
		DurationStart = new DateOnly(2026, 12, 1),
		DurationEnd = new DateOnly(2027, 2, 28),
		FirstMonthEndReview = new DateOnly(2026, 12, 31),
		Issues = issues.Length > 0 ? issues : [Issue()],
		SupervisorSignature = Png
	};

	protected static UpdatePipRequest Edit(DateOnly? periodEnd = null, params PipIssueRequest[] issues) => new()
	{
		L1ManagerId = TlA,
		L2ManagerId = Admin,
		PeriodStart = PeriodStart,
		PeriodEnd = periodEnd ?? PeriodEnd,
		DurationStart = new DateOnly(2026, 12, 1),
		DurationEnd = new DateOnly(2027, 2, 28),
		FirstMonthEndReview = new DateOnly(2026, 12, 31),
		SecondMonthEndReview = new DateOnly(2027, 1, 31),
		Issues = issues.Length > 0 ? issues : [Issue("Edited issue", "Edited details")]
	};

	protected static PipCheckInNoteRequest Note(int objectiveId, string? notes = null) =>
		new() { ObjectiveId = objectiveId, Notes = notes ?? $"Note on objective {objectiveId}" };

	protected static PipCheckInNoteRequest[] AllNotes(string prefix = "Note on objective") =>
		ActiveObjectives.Select(o => Note(o, $"{prefix} {o}")).ToArray();

	protected static CreatePipCheckInRequest NewCheckIn(params PipCheckInNoteRequest[] notes) => new()
	{
		CheckInDate = new DateOnly(2026, 12, 8),
		WeeklyCheckoutDate = new DateOnly(2026, 12, 9),
		EvaluationStart = new DateOnly(2026, 12, 1),
		EvaluationEnd = new DateOnly(2026, 12, 7),
		Notes = notes.Length > 0 ? notes : AllNotes(),
		ManagerSignature = Png
	};

	protected static UpdatePipCheckInRequest EditCheckIn(params PipCheckInNoteRequest[] notes) => new()
	{
		CheckInDate = new DateOnly(2026, 12, 15),
		WeeklyCheckoutDate = new DateOnly(2026, 12, 16),
		EvaluationStart = new DateOnly(2026, 12, 8),
		EvaluationEnd = new DateOnly(2026, 12, 14),
		Notes = notes.Length > 0 ? notes : AllNotes("Edited note")
	};

	// ---- actions -----------------------------------------------------------------------------

	protected Task<ApiResponse<PipDetailDto>> CreateAsync(int creator, CreatePipRequest request, params string[] codes) =>
		As(creator, s => s.CreateAsync(request), codes);

	protected async Task<int> CreateIdAsync(int creator, int employeeId, params string[] codes) =>
		(await CreateAsync(creator, NewPip(employeeId), codes)).Data!.Id;

	protected Task<ApiResponse<PipDetailDto>> UpdateAsync(int caller, int id, UpdatePipRequest request, params string[] codes) =>
		As(caller, s => s.UpdateAsync(id, request), codes);

	protected Task<ApiResponse> AcknowledgeAsync(int employeeId, int id, DateTime? version = null) =>
		As(employeeId, s => s.AcknowledgeAsync(id, new AcknowledgePipRequest { Signature = Png, Version = version ?? Pip.Version(id) }));

	protected Task<PipDetailDto> DetailAsync(int caller, int id, params string[] codes) =>
		As(caller, async s => (await s.GetByIdAsync(id)).Data!, codes);

	protected Task<ApiResponse<PipDetailDto>> AddCheckInAsync(int caller, int id, CreatePipCheckInRequest? request = null, params string[] codes) =>
		CheckIns(caller, s => s.AddAsync(id, request ?? NewCheckIn()), codes);

	/// <summary>Adds a check-in and returns its id (the newest of the PIP's check-ins).</summary>
	protected async Task<int> AddCheckInIdAsync(int caller, int id, params string[] codes) =>
		(await AddCheckInAsync(caller, id, null, codes)).Data!.CheckIns[^1].CheckInId;

	protected Task<ApiResponse<PipDetailDto>> UpdateCheckInAsync(int caller, int id, int checkInId, UpdatePipCheckInRequest? request = null,
		params string[] codes) =>
		CheckIns(caller, s => s.UpdateAsync(id, checkInId, request ?? EditCheckIn()), codes);

	protected Task<ApiResponse> AcknowledgeCheckInAsync(int employeeId, int id, int checkInId, DateTime? version = null) =>
		CheckIns(employeeId, s => s.AcknowledgeAsync(id, checkInId,
			new AcknowledgePipCheckInRequest { Signature = Png, Version = version ?? Pip.CheckInVersion(checkInId) }));

	protected Task<ApiResponse> DeleteCheckInAsync(int caller, int id, int checkInId, params string[] codes) =>
		CheckIns(caller, s => s.DeleteAsync(id, checkInId), codes);

	// ---- probes ------------------------------------------------------------------------------

	protected string? Column(int id, string column) =>
		Db.Text($"SELECT CAST({column} AS TEXT) FROM pip.Sessions WHERE SessionId = {id}");

	protected string? CheckInColumn(int checkInId, string column) =>
		Db.Text($"SELECT CAST({column} AS TEXT) FROM pip.WeeklyCheckInLogs WHERE WeeklyCheckInId = {checkInId}");

	protected long Count(string table, string where = "1 = 1") => Db.Scalar($"SELECT COUNT(*) FROM pip.{table} WHERE {where}");

	protected static string Missing(int id) => NotFoundException.For("PipSession", id).Message;

	protected static string MissingCheckIn(int checkInId) => NotFoundException.For("PipWeeklyCheckIn", checkInId).Message;
}
