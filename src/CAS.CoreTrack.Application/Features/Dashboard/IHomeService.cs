using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Dashboard;

public interface IHomeService
{
	/// <summary>Greeting, awaiting counts (BR-ACC-007), tiles, module rows and Recent activity (BR-ACC-008).</summary>
	Task<ApiResponse<HomeDto>> GetHomeAsync(CancellationToken ct = default);
}
