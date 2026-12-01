using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Features.Policies;
using Microsoft.Extensions.DependencyInjection;
using static CAS.CoreTrack.Application.Tests.Policies.PolicyDb;

namespace CAS.CoreTrack.Application.Tests.Policies;

/// <summary>The Policies tests' shared harness: one request per call, request builders and probes.</summary>
public abstract class PolicyTestBase : IDisposable
{
	protected const string Png = Records.TestPngs.DataUrl;

	protected readonly PolicyDb Pol = new();

	public void Dispose()
	{
		Pol.Dispose();
		GC.SuppressFinalize(this);
	}

	// ---- one request per call ----------------------------------------------------------------

	protected async Task<T> As<T>(int? employeeId, Func<IPolicyService, Task<T>> call, string[]? codes = null,
		IReadOnlyCollection<string>? permissions = null)
	{
		await using var request = Pol.Request(employeeId, codes, permissions);
		return await call(request.ServiceProvider.GetRequiredService<IPolicyService>());
	}

	protected async Task<T> Signing<T>(int? employeeId, Func<IPolicySignatureService, Task<T>> call, string[]? codes = null)
	{
		await using var request = Pol.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IPolicySignatureService>());
	}

	protected async Task<T> Files<T>(int? employeeId, Func<IPolicyDocumentService, Task<T>> call, string[]? codes = null)
	{
		await using var request = Pol.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IPolicyDocumentService>());
	}

	// ---- requests ----------------------------------------------------------------------------

	protected static FileUpload Docx(string name = "Code of Conduct.docx", byte[]? bytes = null) =>
		new(name, () => new MemoryStream(bytes ?? DocxBytes));

	protected static CreatePolicyRequest ToDepartments(params int[] ids) =>
		new() { DocumentName = "Code of Conduct", DepartmentIds = ids };

	protected static CreatePolicyRequest ToBusinessUnits(params int[] ids) =>
		new() { DocumentName = "Code of Conduct", BusinessUnitIds = ids };

	protected static CreatePolicyRequest ToEmployees(params int[] ids) =>
		new() { DocumentName = "Code of Conduct", EmployeeIds = ids };

	// ---- actions -----------------------------------------------------------------------------

	protected Task<ApiResponse<PolicyListItemDto>> CreateAsync(int? caller, CreatePolicyRequest request, FileUpload? file = null) =>
		As(caller, s => s.CreateAsync(request, file ?? Docx()));

	protected async Task<int> CreateIdAsync(CreatePolicyRequest request, int caller = Admin) =>
		(await CreateAsync(caller, request)).Data!.Id;

	protected Task<ApiResponse> AcknowledgeAsync(int? employeeId, int id, string[]? codes = null) =>
		Signing(employeeId, s => s.AcknowledgeAsync(id, new AcknowledgePolicyRequest { Signature = Png }), codes);

	protected Task<ApiResponse> SignAsync(int caller, int id, int roleId = ManagementRole) =>
		Signing(caller, s => s.SignAsync(id, new SignPolicyRequest { ManagementRoleId = roleId, Signature = Png }));

	protected Task<ApiResponse> SignCopyAsync(int caller, int id, int employeeId) =>
		Signing(caller, s => s.SignCopyAsync(id, employeeId, new SignPolicyCopyRequest { Signature = Png }));

	protected Task<PolicySummaryDto> SummaryAsync(int caller, int id, string? status = null, string? search = null) =>
		As(caller, async s => (await s.GetSummaryAsync(id, new PolicySummaryRequest { Status = status, Search = search })).Data!);

	protected Task<DataTableResponse<PolicyListItemDto>> TableAsync(int caller, int? departmentId = null, string[]? codes = null) =>
		As(caller, async s => (await s.GetTableAsync(new PolicyTableRequest { Length = 50, DepartmentId = departmentId })).Data!, codes);

	protected Task<List<PolicyMineItemDto>> MineAsync(int? caller) => As(caller, async s => (await s.GetMineAsync()).Data!);

	protected static string Missing(int id) => NotFoundException.For("PolicyDocument", id).Message;

	protected static IDictionary<string, string[]> Errors(ValidationException exception) => exception.Errors;
}
