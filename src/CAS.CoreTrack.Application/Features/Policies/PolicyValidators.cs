using CAS.CoreTrack.Application.Features.Scorecards;
using FluentValidation;

namespace CAS.CoreTrack.Application.Features.Policies;

/// <summary>The Policies texts; the old portal's where one existed (old-portal-policies.md), so the client shows the same.</summary>
public static class PolicyMessages
{
	// BR-POL-002 / ruling R3
	public const string DocumentNameRequired = "Document name is required.";
	public const string DocumentNameTooLong = "Document name must be 550 characters or fewer.";
	public const string ChooseOneLevel =
		"Choose exactly one assignment level: departments, business units or specific employees.";
	public const string FileRequired = "Upload the policy document (.docx).";
	public const string InvalidId = "Choose a valid entry from the list.";
	public const string DepartmentUnknown = "One or more departments are not valid. Choose them from the list.";
	public const string BusinessUnitUnknown = "One or more business units are not valid. Choose them from the list.";
	public const string EmployeeUnknown = "One or more employees are not valid or not active. Choose them from the list.";
	public const string EmployeeWithoutDepartment = "One or more employees have no department in HRIS, so the document cannot be assigned to them.";

	// Ruling R2: a Department Lead publishes only into their own department.
	public const string DepartmentOutsideOwn = "You can publish only to your own department.";
	public const string BusinessUnitOutsideOwn = "You can publish only to business units of your own department.";
	public const string EmployeeOutsideOwn = "You can publish only to employees of your own department.";

	// BR-POL-006 / ruling R6
	public const string RoleUnknown = "One or more signer roles are not available. Choose them from the list.";
	public const string RoleNotRequired = "This role does not sign this document.";
	public const string RoleRequired = "Choose the role you sign as.";

	// Ruling R9 (old AddEmployeeDialog.jsx:117-128, DPS:440-443)
	public const string SelectEmployees = "Select at least one employee.";
	public static readonly string TooManyEmployees = $"Add at most {PolicyRules.MaxEmployeesPerAdd} employees at a time.";
	public const string EmployeesAdded = "{0} employee(s) added successfully.";
	public const string NoEmployeesAdded = "No new employees were added.";
	public const string EmployeesAddedConcurrently = "Some of these employees were added by someone else at the same time. Reload the summary and try again.";

	// BR-POL-005 / ruling R5
	public const string NotAssigned = "This document is not assigned to you.";
	public const string AlreadyAcknowledged = "You have already acknowledged this document.";
	public const string EmployeeSignatureRequired = "Employee signature is required.";

	// Ruling R6 (old DPS:564-574)
	public const string NotAcknowledgedYet = "This employee has not acknowledged the document yet.";
	public const string SignatureRequired = "A valid signature is required.";
	public const string SignedConcurrently = "This was signed by someone else at the same time. Reload and try again.";

	// Ruling R7 (old DPS:276) / open question (ao)
	public const string NotAcknowledged = "This employee has not acknowledged the document.";
	public const string FileNotAvailable = "This document's file is not available yet (migrated).";

	// Security audit H1 / H2 / M1 / L1 (final fix wave): the package check refused the file.
	public const string FileUnusable = "This Word file cannot be used.";
	public const string CannotDisplay = "This document cannot be displayed.";

	// Final fix wave (security audit M2): a Department Lead's delete / management signature on a document that reaches
	// beyond their department.
	public const string CoversOtherDepartments = "This document also covers other departments. Ask an administrator.";

	// Ruling R1 / R2: a caller holding policy.create without manage reach.
	public const string CannotPublish = "Your access does not allow publishing policy documents.";

	/// <summary>
	/// ADR 0010: a login with no HRIS employee id changes nothing. The same text AuditableEntityInterceptor answers
	/// (403), given before the upload so no file is stored for a save that would be refused.
	/// </summary>
	public const string NotAnEmployee = "Only HRIS employees can change CoreTrack data, and this login is not linked to one.";

	/// <summary>The same text <see cref="Common.Records.RecordLifecycle"/> answers (409) when a non-employee signs.</summary>
	public const string NotAnEmployeeSigner = "Only an employee can sign; this login is not linked to an employee.";

	/// <summary>3a M7 (final fix wave): an HRIS employee whose session has no CoreTrack user id (SignedByUserId is required).</summary>
	public const string NoUserAccountSigner = "Your sign-in has no CoreTrack user account, so it cannot sign. Sign in again or ask an administrator.";

	// Success texts (old DPS:122, 313, 377, 487, 596)
	public const string Submitted = "Document submitted successfully!";
	public const string Acknowledged = "Document acknowledged successfully!";
	public const string Deleted = "Policy document removed successfully!";
	public const string ManagementSigned = "Management signature submitted successfully!";
	public const string CopySigned = "Signature submitted successfully!";
}

/// <summary>Limits of the Policies module.</summary>
public static class PolicyRules
{
	/// <summary>pol.Documents.DocumentName NVARCHAR(550).</summary>
	public const int MaxDocumentNameLength = 550;

	/// <summary>NEW: a bound on one Add Employees request (the old dialog had none); far above a real pick list.</summary>
	public const int MaxEmployeesPerAdd = 500;

	/// <summary>NEW: a bound on each create target list.</summary>
	public const int MaxTargets = 2000;

	/// <summary>NEW: a bound on the signer roles named at create.</summary>
	public const int MaxRoles = 20;

	/// <summary>
	/// BR-POL-004 / ruling R12: acknowledged ÷ required as a whole 0 to 100, MidpointRounding.AwayFromZero (12.5 → 13);
	/// 0 when nobody is required. The table, the summary and the Home tile all use it.
	/// </summary>
	public static int Progress(int acknowledged, int required) =>
		required <= 0 ? 0 : (int)Math.Round(acknowledged * 100m / required, MidpointRounding.AwayFromZero);
}

/// <summary>BR-POL-002 / ruling R3: the name and exactly one non-empty assignment level. Lookups are the service's.</summary>
public sealed class CreatePolicyRequestValidator : AbstractValidator<CreatePolicyRequest>
{
	public CreatePolicyRequestValidator()
	{
		RuleFor(x => x.DocumentName)
			.Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage(PolicyMessages.DocumentNameRequired);
		RuleFor(x => x.DocumentName)
			.Must(n => n is null || n.Trim().Length <= PolicyRules.MaxDocumentNameLength)
			.WithMessage(PolicyMessages.DocumentNameTooLong);

		// BR-POL-002: exactly one level; none or more than one is refused (the old server silently picked one).
		RuleFor(x => x)
			.Must(x => new[] { x.DepartmentIds, x.BusinessUnitIds, x.EmployeeIds }.Count(l => l is { Count: > 0 }) == 1)
			.OverridePropertyName("AssignmentLevel").WithMessage(PolicyMessages.ChooseOneLevel);

		Ids(x => x.DepartmentIds, nameof(CreatePolicyRequest.DepartmentIds), PolicyRules.MaxTargets);
		Ids(x => x.BusinessUnitIds, nameof(CreatePolicyRequest.BusinessUnitIds), PolicyRules.MaxTargets);
		Ids(x => x.EmployeeIds, nameof(CreatePolicyRequest.EmployeeIds), PolicyRules.MaxTargets);
		Ids(x => x.ManagementRoleIds, nameof(CreatePolicyRequest.ManagementRoleIds), PolicyRules.MaxRoles);
	}

	private void Ids(Func<CreatePolicyRequest, IReadOnlyList<int>?> list, string field, int max) =>
		RuleFor(x => list(x))
			.Must(ids => ids is null || (ids.Count <= max && ids.All(id => id > 0)))
			.OverridePropertyName(field).WithMessage(PolicyMessages.InvalidId);
}

/// <summary>Ruling R9: at least one employee, a bounded list of valid ids.</summary>
public sealed class AddPolicyEmployeesRequestValidator : AbstractValidator<AddPolicyEmployeesRequest>
{
	public AddPolicyEmployeesRequestValidator()
	{
		RuleFor(x => x.EmployeeIds).Must(ids => ids is { Count: > 0 }).WithMessage(PolicyMessages.SelectEmployees);
		RuleFor(x => x.EmployeeIds)
			.Must(ids => ids is null || ids.Count <= PolicyRules.MaxEmployeesPerAdd).WithMessage(PolicyMessages.TooManyEmployees);
		RuleFor(x => x.EmployeeIds)
			.Must(ids => ids is null || ids.All(id => id > 0)).WithMessage(PolicyMessages.InvalidId);
	}
}

/// <summary>Ruling R6: a role and a signature validated like the siblings' (D5, SEC H1).</summary>
public sealed class SignPolicyRequestValidator : AbstractValidator<SignPolicyRequest>
{
	public SignPolicyRequestValidator()
	{
		RuleFor(x => x.ManagementRoleId).GreaterThan(0).WithMessage(PolicyMessages.RoleRequired);
		ScorecardRules.Signature(RuleFor(x => x.Signature), PolicyMessages.SignatureRequired);
	}
}

/// <summary>Ruling R6: the copy signature, validated like the siblings'.</summary>
public sealed class SignPolicyCopyRequestValidator : AbstractValidator<SignPolicyCopyRequest>
{
	public SignPolicyCopyRequestValidator() =>
		ScorecardRules.Signature(RuleFor(x => x.Signature), PolicyMessages.SignatureRequired);
}

/// <summary>BR-POL-005 / ruling R5: the employee's signature, validated like the siblings'.</summary>
public sealed class AcknowledgePolicyRequestValidator : AbstractValidator<AcknowledgePolicyRequest>
{
	public AcknowledgePolicyRequestValidator() =>
		ScorecardRules.Signature(RuleFor(x => x.Signature), PolicyMessages.EmployeeSignatureRequired);
}

/// <summary>Ruling R10: the status filter is one of <see cref="PolicySummaryFilters.Values"/> (or omitted).</summary>
public sealed class PolicySummaryRequestValidator : AbstractValidator<PolicySummaryRequest>
{
	public PolicySummaryRequestValidator()
	{
		RuleFor(x => x.Status)
			.Must(s => string.IsNullOrWhiteSpace(s) || PolicySummaryFilters.Values.Contains(s.Trim().ToLowerInvariant()))
			.WithMessage("Status must be all, acknowledged or pending.");
		RuleFor(x => x.Search).MaximumLength(200).WithMessage("Search must be 200 characters or fewer.");
	}
}
