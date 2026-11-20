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

	private RecordLifecycle CreateSut()
	{
		_clock.Now.Returns(Now);
		return new RecordLifecycle(_scope, _clock);
	}

	private static Task<Sig> Sign(RecordLifecycle sut, Rec? rec, string role, int by = 10) =>
		sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, role, "Employee", by, "data:image/png;base64,AAAA");

	[Fact]
	public void RecordStatus_matches_the_check_constraints()
	{
		Assert.Equal("Pending", RecordStatus.Pending);
		Assert.Equal("Completed", RecordStatus.Completed);
	}

	[Fact]
	public async Task BR_SIG_006_SecondSignatureBySameRole_Is409()
	{
		var sut = CreateSut();
		var rec = new Rec();
		await Sign(sut, rec, "Supervisor", by: 3);

		await Assert.ThrowsAsync<ConflictException>(() => Sign(sut, rec, "Supervisor", by: 4));
		Assert.Single(rec.Signatures);
	}

	[Fact]
	public async Task BR_SIG_006_DifferentRoles_AreBothAccepted()
	{
		var sut = CreateSut();
		var rec = new Rec();

		await Sign(sut, rec, "Supervisor", by: 3);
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

		await sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, "Trainee", "Trainee", 10, "x");
		await sut.AddSignatureAsync(ScopePolicies.EmployeeRecord, Ref, rec, "Head", "Trainee", 3, "x");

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
		await Sign(sut, rec, "Supervisor", by: 3);

		Assert.False(sut.Complete(rec, rule));
		Assert.Equal(RecordStatus.Pending, rec.Status);

		await Sign(sut, rec, "Employee");
		Assert.True(sut.Complete(rec, rule));
		Assert.Equal(RecordStatus.Completed, rec.Status);
	}
}
