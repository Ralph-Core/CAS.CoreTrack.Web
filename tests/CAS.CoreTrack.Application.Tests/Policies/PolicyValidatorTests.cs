using CAS.CoreTrack.Application.Features.Policies;

namespace CAS.CoreTrack.Application.Tests.Policies;

/// <summary>The Policies request validators (run by the API's ValidationFilter before the services).</summary>
public sealed class PolicyValidatorTests
{
	private const string Png = Records.TestPngs.DataUrl;

	private static IEnumerable<string> Errors(CreatePolicyRequest request) =>
		new CreatePolicyRequestValidator().Validate(request).Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}");

	[Fact]
	public void BR_POL_002_exactly_one_assignment_level()
	{
		var none = new CreatePolicyRequest { DocumentName = "Code" };
		var two = new CreatePolicyRequest { DocumentName = "Code", DepartmentIds = [5], EmployeeIds = [101] };
		var emptyLists = new CreatePolicyRequest { DocumentName = "Code", DepartmentIds = [], BusinessUnitIds = [] };

		foreach (var request in new[] { none, two, emptyLists })
			Assert.Contains($"AssignmentLevel: {PolicyMessages.ChooseOneLevel}", Errors(request));

		Assert.Empty(Errors(new CreatePolicyRequest { DocumentName = "Code", DepartmentIds = [5] }));
		Assert.Empty(Errors(new CreatePolicyRequest { DocumentName = "Code", BusinessUnitIds = [12], EmployeeIds = [] }));
		Assert.Empty(Errors(new CreatePolicyRequest { DocumentName = "Code", EmployeeIds = [101], ManagementRoleIds = [1] }));
	}

	[Fact]
	public void BR_POL_002_document_name_required_and_at_most_550_after_trimming()
	{
		Assert.Contains($"DocumentName: {PolicyMessages.DocumentNameRequired}", Errors(new CreatePolicyRequest { DocumentName = "  ", DepartmentIds = [5] }));
		Assert.Contains($"DocumentName: {PolicyMessages.DocumentNameTooLong}",
			Errors(new CreatePolicyRequest { DocumentName = new string('a', 551), DepartmentIds = [5] }));
		Assert.Empty(Errors(new CreatePolicyRequest { DocumentName = $"  {new string('a', 550)}  ", DepartmentIds = [5] }));
	}

	[Fact]
	public void BR_POL_002_ids_must_be_positive()
	{
		Assert.Contains($"DepartmentIds: {PolicyMessages.InvalidId}", Errors(new CreatePolicyRequest { DocumentName = "C", DepartmentIds = [0] }));
		Assert.Contains($"ManagementRoleIds: {PolicyMessages.InvalidId}",
			Errors(new CreatePolicyRequest { DocumentName = "C", DepartmentIds = [5], ManagementRoleIds = [-1] }));
	}

	[Fact]
	public void BR_POL_005_signatures_are_validated_like_the_siblings()
	{
		Assert.Equal(PolicyMessages.EmployeeSignatureRequired,
			Assert.Single(new AcknowledgePolicyRequestValidator().Validate(new AcknowledgePolicyRequest()).Errors).ErrorMessage);
		Assert.False(new AcknowledgePolicyRequestValidator().Validate(new AcknowledgePolicyRequest { Signature = "data:image/svg+xml;base64,PHN2Zz4=" }).IsValid);
		Assert.True(new AcknowledgePolicyRequestValidator().Validate(new AcknowledgePolicyRequest { Signature = Png }).IsValid);
		Assert.False(new SignPolicyRequestValidator().Validate(new SignPolicyRequest { Signature = Png }).IsValid); // no role
		Assert.True(new SignPolicyRequestValidator().Validate(new SignPolicyRequest { ManagementRoleId = 1, Signature = Png }).IsValid);
		Assert.False(new SignPolicyCopyRequestValidator().Validate(new SignPolicyCopyRequest { Signature = "x" }).IsValid);
	}

	[Theory]
	[InlineData(null, true)]
	[InlineData("All", true)]
	[InlineData("pending", true)]
	[InlineData("ACKNOWLEDGED", true)]
	[InlineData("signed", false)]
	public void BR_POL_004_summary_status_filter_values(string? status, bool valid) =>
		Assert.Equal(valid, new PolicySummaryRequestValidator().Validate(new PolicySummaryRequest { Status = status }).IsValid);
}
