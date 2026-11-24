using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Scorecards;

/// <summary>
/// The entry form's and the table filters' pickers, as the old dialog loads them
/// (useScorecardSetup.js: departments, then the department's business units, then its employees).
/// Every list is limited to employees the caller's record scope reaches.
/// </summary>
public interface IScorecardDropdownService
{
	Task<ApiResponse<List<DropDownDto>>> GetDepartmentsAsync(CancellationToken ct = default);

	Task<ApiResponse<List<DropDownDto>>> GetBusinessUnitsAsync(int departmentId, CancellationToken ct = default);

	/// <summary>Employees a scorecard may be written about: never the caller (BR-ACC-004).</summary>
	Task<ApiResponse<List<DropDownDto>>> GetEmployeesAsync(int departmentId, int? businessUnitId, CancellationToken ct = default);
}
