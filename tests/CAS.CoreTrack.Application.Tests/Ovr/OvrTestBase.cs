using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Ovr;
using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Ovr.OvrCascadeTests;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.Ovr;

/// <summary>The OVR service tests' shared harness: one request per call, request builders and table probes.</summary>
public abstract class OvrTestBase : IDisposable
{
	protected const string Png = Records.TestPngs.DataUrl;

	protected readonly OvrDb Ovr = new();
	protected readonly ScorecardDb Db;

	protected OvrTestBase() => Db = Ovr.Db;

	public void Dispose()
	{
		Ovr.Dispose();
		GC.SuppressFinalize(this);
	}

	// ---- one request per call ----------------------------------------------------------------

	protected async Task<T> As<T>(int employeeId, Func<IOvrService, Task<T>> call, params string[] codes)
	{
		await using var request = Db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IOvrService>());
	}

	protected async Task<T> Docs<T>(int employeeId, Func<IOvrDocumentService, Task<T>> call, params string[] codes)
	{
		await using var request = Db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IOvrDocumentService>());
	}

	// ---- requests ----------------------------------------------------------------------------

	/// <summary>
	/// A valid report about <paramref name="employeeId"/>: Ops House Rules, Serious, "Sleeping on duty", Written
	/// Warning; the four write-ups; team lead TlA; no supervisor signature.
	/// </summary>
	protected static CreateOvrRequest NewOvr(int employeeId, string? supervisorSignature = null) => new()
	{
		EmployeeId = employeeId,
		TeamLeadIds = [TlA],
		Violations = [new OvrViolationTickRequest { ViolationTypeId = HouseRules }],
		OffenseLevelIds = [Serious],
		OffenseItems = [new OvrOffenseTickRequest { OffenseItemId = Sleeping }],
		SanctionTypeIds = [Written],
		DiscussionSummary = "Discussed the incident.",
		ViolationSummary = "Slept on the floor at 3 AM.",
		SupervisorCommentsCommitments = "Will monitor for two weeks.",
		AdditionalNotes = "Follow-up on December 17.",
		SupervisorSignature = supervisorSignature
	};

	protected static UpdateOvrRequest Edit(CreateOvrRequest? from = null)
	{
		var source = from ?? NewOvr(Agent10);
		return new UpdateOvrRequest
		{
			TeamLeadIds = source.TeamLeadIds,
			Violations = source.Violations,
			OffenseLevelIds = source.OffenseLevelIds,
			OffenseItems = source.OffenseItems,
			SanctionTypeIds = source.SanctionTypeIds,
			DiscussionSummary = "Edited discussion.",
			ViolationSummary = source.ViolationSummary,
			SupervisorCommentsCommitments = source.SupervisorCommentsCommitments,
			AdditionalNotes = source.AdditionalNotes
		};
	}

	// ---- actions -----------------------------------------------------------------------------

	protected Task<ApiResponse<OvrDetailDto>> CreateAsync(int creator, CreateOvrRequest request, params string[] codes) =>
		As(creator, s => s.CreateAsync(request), codes);

	protected async Task<int> CreateIdAsync(int creator, int employeeId, string? supervisorSignature = null, params string[] codes) =>
		(await CreateAsync(creator, NewOvr(employeeId, supervisorSignature), codes)).Data!.Id;

	protected Task<ApiResponse<OvrDetailDto>> UpdateAsync(int caller, int id, UpdateOvrRequest request, params string[] codes) =>
		As(caller, s => s.UpdateAsync(id, request), codes);

	protected Task<ApiResponse> AcknowledgeAsync(int employeeId, int id, string? comments = "I will stay awake.", DateTime? version = null,
		params string[] codes) =>
		As(employeeId, s => s.AcknowledgeAsync(id, new AcknowledgeOvrRequest
		{
			EmployeeCommentsCommitments = comments,
			Signature = Png,
			Version = version ?? Ovr.Version(id)
		}), codes);

	protected Task<ApiResponse> SupervisorSignAsync(int caller, int id, params string[] codes) =>
		As(caller, s => s.SupervisorSignAsync(id, new SupervisorSignOvrRequest { Signature = Png }), codes);

	protected Task<ApiResponse> DeleteAsync(int caller, int id, params string[] codes) =>
		As(caller, s => s.DeleteAsync(id), codes);

	protected Task<OvrDetailDto> DetailAsync(int caller, int id, params string[] codes) =>
		As(caller, async s => (await s.GetByIdAsync(id)).Data!, codes);

	// ---- probes ------------------------------------------------------------------------------

	protected string? Column(int id, string column) =>
		Db.Text($"SELECT CAST({column} AS TEXT) FROM ovr.ViolationReports WHERE ReportId = {id}");

	protected long Count(string table, string where = "1 = 1") => Db.Scalar($"SELECT COUNT(*) FROM ovr.{table} WHERE {where}");

	protected static string Missing(int id) => NotFoundException.For("OvrViolationReport", id).Message;
}
