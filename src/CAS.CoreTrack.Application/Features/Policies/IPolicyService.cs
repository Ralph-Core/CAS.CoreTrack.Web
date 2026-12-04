using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Models;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>
/// pol.Documents (Plan 06): lists, the summary, publish, add employees and delete. Access is
/// <see cref="PolicyAccess"/> on every call (ruling R1, BR-POL-001): a document neither managed nor assigned is 404,
/// a rule broken on a visible document 409. The signatures are <see cref="IPolicySignatureService"/>'s, the files
/// <see cref="IPolicyDocumentService"/>'s.
/// </summary>
public interface IPolicyService
{
	/// <summary>Ruling R10: the documents in the caller's MANAGE reach (assignees use <see cref="GetMineAsync"/>).</summary>
	Task<ApiResponse<DataTableResponse<PolicyListItemDto>>> GetTableAsync(PolicyTableRequest request, CancellationToken ct = default);

	/// <summary>Ruling R10: signers and per-employee status of a managed document.</summary>
	Task<ApiResponse<PolicySummaryDto>> GetSummaryAsync(int id, PolicySummaryRequest request, CancellationToken ct = default);

	/// <summary>Ruling R10 / BR-ACC-002: live documents assigned to me or acknowledged by me, with my status (My Records).</summary>
	Task<ApiResponse<List<PolicyMineItemDto>>> GetMineAsync(CancellationToken ct = default);

	/// <summary>Ruling R10: the employee page header of a visible document.</summary>
	Task<ApiResponse<PolicyDocumentHeaderDto>> GetByIdAsync(int id, CancellationToken ct = default);

	/// <summary>BR-POL-006: the active signer roles for the upload picker.</summary>
	Task<ApiResponse<List<PolicyManagementRoleDto>>> GetManagementRolesAsync(CancellationToken ct = default);

	/// <summary>BR-POL-002 / BR-POL-003 / BR-POL-006, rulings R2, R3: publish a .docx to exactly one audience level.</summary>
	Task<ApiResponse<PolicyListItemDto>> CreateAsync(CreatePolicyRequest request, FileUpload? file, CancellationToken ct = default);

	/// <summary>BR-POL-004 / ruling R9: add employees to a managed document.</summary>
	Task<ApiResponse<AddPolicyEmployeesResultDto>> AddEmployeesAsync(int id, AddPolicyEmployeesRequest request, CancellationToken ct = default);

	/// <summary>BR-POL-001 / ruling R8: soft delete; files, rows, acknowledgements and signatures kept.</summary>
	Task<ApiResponse> DeleteAsync(int id, CancellationToken ct = default);
}
