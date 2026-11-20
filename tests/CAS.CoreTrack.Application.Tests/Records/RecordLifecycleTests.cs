using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CAS.CoreTrack.Application.Tests.Records;

public class RecordLifecycleTests
{
	private static readonly DateTime Now = new(2026, 11, 20, 9, 30, 0);
	private static readonly RecordRef Ref = new("Ovr", 5);

	private sealed class Sig : ISignature
	{
		public string Role { get; set; } = "";
		public int EmployeeId { get; set; }
		public string SignatureImage { get; set; } = "";
		public bool IsDeleted { get; set; }
		public DateTime SignedAt { get; set; }
	}

	private sealed class Rec : ISignedRecord<Sig>
	{
		public int SubjectEmployeeId => 10;
		public int? CreatedBy => 1;
		public int? DepartmentId => 2;
		public bool IsSignedByEmployee => Signatures.Any(s => s.Role == "Employee");
		public string Status { get; set; } = RecordStatus.Pending;
		public ICollection<Sig> Signatures { get; } = [];
	}

	private readonly IRecordScope _scope = Substitute.For<IRecordScope>();
	private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
	private readonly IEmployeeDirectory _directory = Substitute.For<IEmployeeDirectory>();
	private const string Png = "data:image/png;base64,AAAA";

	private RecordLifecycle CreateSut(int? employeeId = 10)
	{
		_clock.Now.Returns(Now);
		_directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(employeeId);
		return new RecordLifecycle(_scope, _directory, _clock);
	}

	private static Task<Sig> Sign(RecordLifecycle sut, Rec? rec, string role) =>
		sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, role, "Employee", Png);

	[Fact]
	public async Task BR_SIG_006_SecondSignatureBySameRole_Is409()
	{
		var sut = CreateSut();
		var rec = new Rec();
		await Sign(sut, rec, "Supervisor");

		await Assert.ThrowsAsync<ConflictException>(() => Sign(sut, rec, "Supervisor"));
		Assert.Single(rec.Signatures);
	}

	[Fact]
	public async Task BR_SIG_006_DifferentRoles_AreBothAccepted()
	{
		var sut = CreateSut();
		var rec = new Rec();

		await Sign(sut, rec, "Supervisor");
		await Sign(sut, rec, "Employee");

		Assert.Equal(2, rec.Signatures.Count);
	}

	[Fact]
	public async Task BR_SIG_006_SigningTimeAndSignerComeFromTheServer()
	{
		var sut = CreateSut();
		var rec = new Rec();

		var sig = await Sign(sut, rec, "Employee");

		Assert.Equal(Now, sig.SignedAt);
		Assert.Equal(10, sig.EmployeeId);
		Assert.Equal("Employee", sig.Role);
	}

	[Fact]
	public async Task BR_SIG_006_EmployeeRole_IsCheckedAsTheEmployeeAndOthersAsSupervisor()
	{
		var sut = CreateSut();
		var rec = new Rec();

		await sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, "Trainee", "Trainee", Png);
		await sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, "Head", "Trainee", Png);

		await _scope.Received(1).EnsureCanSignAsync(ScopePolicies.EmployeeRecord, Ref, rec, SignerRole.Employee, Arg.Any<CancellationToken>());
		await _scope.Received(1).EnsureCanSignAsync(ScopePolicies.EmployeeRecord, Ref, rec, SignerRole.Supervisor, Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task BR_SIG_006_OutOfScopeSigner_Is404AndNothingIsAdded()
	{
		var sut = CreateSut();
		var rec = new Rec();
		_scope.EnsureCanSignAsync(Arg.Any<ScopePolicy>(), Arg.Any<RecordRef>(), Arg.Any<IScopedRecord?>(),
				Arg.Any<SignerRole>(), Arg.Any<CancellationToken>())
			.Throws(Ref.NotFound());

		await Assert.ThrowsAsync<NotFoundException>(() => Sign(sut, rec, "Employee"));
		Assert.Empty(rec.Signatures);
	}

	[Fact]
	public async Task BR_SIG_005_Complete_SetsCompletedWhenTheEmployeeHasSigned()
	{
		var sut = CreateSut();
		var rec = new Rec();
		await Sign(sut, rec, "Employee");

		var completed = sut.Complete(rec, CompletionRule.EmployeeOnly("Employee"));

		Assert.True(completed);
		Assert.Equal(RecordStatus.Completed, rec.Status);
		Assert.Equal(Now, rec.Signatures.Single().SignedAt);
	}

	[Fact]
	public async Task BR_SIG_005_Complete_StaysPendingUntilEveryRequiredRoleSigned()
	{
		var sut = CreateSut();
		var rec = new Rec();
		var rule = CompletionRule.AllOf("Supervisor", "Employee");
		await Sign(sut, rec, "Supervisor");

		Assert.False(sut.Complete(rec, rule));
		Assert.Equal(RecordStatus.Pending, rec.Status);

		await Sign(sut, rec, "Employee");
		Assert.True(sut.Complete(rec, rule));
		Assert.Equal(RecordStatus.Completed, rec.Status);
	}

	[Fact]
	public async Task BR_SIG_001_SignatureOnCompletedRecord_Is409()
	{
		var sut = CreateSut();
		var rec = new Rec();
		await Sign(sut, rec, "Employee");
		sut.Complete(rec, CompletionRule.EmployeeOnly("Employee"));

		await Assert.ThrowsAsync<ConflictException>(() => Sign(sut, rec, "Supervisor"));
		Assert.Single(rec.Signatures);
	}

	[Fact]
	public async Task BR_SIG_001_EmployeeThenSupervisor_WorksWhileStillPending()
	{
		var sut = CreateSut();
		var rec = new Rec();
		await Sign(sut, rec, "Employee");

		await Sign(sut, rec, "Supervisor");

		Assert.Equal(2, rec.Signatures.Count);
	}

	[Fact]
	public async Task BR_SIG_001_HiddenCompletedRecord_Is404NotConflict()
	{
		var sut = CreateSut();
		var rec = new Rec { Status = RecordStatus.Completed };
		_scope.EnsureCanSignAsync(Arg.Any<ScopePolicy>(), Arg.Any<RecordRef>(), Arg.Any<IScopedRecord?>(),
				Arg.Any<SignerRole>(), Arg.Any<CancellationToken>())
			.Throws(Ref.NotFound());

		await Assert.ThrowsAsync<NotFoundException>(() => Sign(sut, rec, "Supervisor"));
	}

	[Fact]
	public async Task BR_SIG_006_DeletedSignatureOfSameRole_DoesNotBlockReSigning()
	{
		var sut = CreateSut();
		var rec = new Rec();
		rec.Signatures.Add(new Sig { Role = "Supervisor", IsDeleted = true });

		await Sign(sut, rec, "Supervisor");

		Assert.Equal(2, rec.Signatures.Count);
	}

	[Fact]
	public void BR_SIG_005_DeletedEmployeeSignature_DoesNotComplete()
	{
		var sut = CreateSut();
		var rec = new Rec();
		rec.Signatures.Add(new Sig { Role = "Employee", IsDeleted = true });

		Assert.False(sut.Complete(rec, CompletionRule.EmployeeOnly("Employee")));
		Assert.Equal(RecordStatus.Pending, rec.Status);
	}

	[Fact]
	public async Task BR_SIG_006_SignerIsTheSessionEmployee_NotACallerValue()
	{
		var sut = CreateSut(employeeId: 77);
		var rec = new Rec();

		var sig = await Sign(sut, rec, "Supervisor");

		Assert.Equal(77, sig.EmployeeId);
	}

	[Fact]
	public async Task BR_SIG_006_NonEmployeeLogin_Is409()
	{
		var sut = CreateSut(employeeId: null);
		var rec = new Rec();

		await Assert.ThrowsAsync<ConflictException>(() => Sign(sut, rec, "Supervisor"));
		Assert.Empty(rec.Signatures);
	}

	[Theory]
	[InlineData("")]
	[InlineData("not-an-image")]
	[InlineData("data:image/png;base64,")]
	public async Task D5_InvalidImage_IsAValidationError(string image)
	{
		var sut = CreateSut();
		var rec = new Rec();

		await Assert.ThrowsAsync<ValidationException>(() =>
			sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, "Employee", "Employee", image));
		Assert.Empty(rec.Signatures);
	}

	[Fact]
	public void BR_SIG_005_RuleWithNoRequiredRoles_IsRefused()
	{
		Assert.Throws<ArgumentException>(() => new CompletionRule([]));
	}
}
