using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.SavedSignatures;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using NSubstitute;

namespace CAS.CoreTrack.Application.Tests.Records;

public class SavedSignatureServiceTests
{
	private const string Png = Records.TestPngs.DataUrl;
	private static readonly DateTime Now = new(2026, 11, 20, 9, 30, 0);

	private sealed class ListExecutor : IQueryExecutor
	{
		public Task<List<T>> ToListAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.ToList());
		public Task<int> CountAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.Count());
		public Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query, CancellationToken ct = default) => Task.FromResult(query.FirstOrDefault());
	}

	private readonly List<EmployeeSavedSignature> _rows = [];
	private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
	private readonly IGenericRepository<EmployeeSavedSignature> _repo = Substitute.For<IGenericRepository<EmployeeSavedSignature>>();
	private readonly IEmployeeDirectory _directory = Substitute.For<IEmployeeDirectory>();
	private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

	private SavedSignatureService CreateSut(int? employeeId = 10)
	{
		_clock.Now.Returns(Now);
		_directory.CurrentEmployeeIdAsync(Arg.Any<CancellationToken>()).Returns(employeeId);
		_directory.IsRosteredAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(true); // BR-ACC-010
		_uow.Repository<EmployeeSavedSignature>().Returns(_repo);
		_repo.Query().Returns(_ => _rows.AsQueryable());
		_repo.GetByIdAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
			.Returns(c => _rows.FirstOrDefault(r => r.SavedSignatureId == c.Arg<int>()));
		_repo.When(r => r.AddAsync(Arg.Any<EmployeeSavedSignature>(), Arg.Any<CancellationToken>()))
			.Do(c => { var e = c.Arg<EmployeeSavedSignature>(); e.SavedSignatureId = _rows.Count + 100; _rows.Add(e); });
		return new SavedSignatureService(_uow, new ListExecutor(), _directory, _clock);
	}

	private void Seed(int id, int employeeId, bool deleted = false, int minutesAgo = 0) =>
		_rows.Add(new EmployeeSavedSignature
		{
			SavedSignatureId = id, EmployeeId = employeeId, Signature = Png,
			IsDeleted = deleted, CreatedAt = Now.AddMinutes(-minutesAgo)
		});

	[Fact]
	public async Task BR_SIG_003_FourthActiveSignature_Is409()
	{
		var sut = CreateSut();
		Seed(1, 10); Seed(2, 10); Seed(3, 10);

		await Assert.ThrowsAsync<ConflictException>(() => sut.CreateAsync(new CreateSavedSignatureRequest(Png)));
		await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task BR_SIG_003_ThreeActivePlusOneDeleted_StillAllowsOneMore()
	{
		var sut = CreateSut();
		Seed(1, 10); Seed(2, 10); Seed(3, 10, deleted: true);

		var result = await sut.CreateAsync(new CreateSavedSignatureRequest(Png));

		Assert.Equal(Now, result.Data!.CreatedAt);
		Assert.Equal(3, _rows.Count(r => r.EmployeeId == 10 && !r.IsDeleted));
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task BR_SIG_003_OtherEmployeesSignatures_DoNotCount()
	{
		var sut = CreateSut();
		Seed(1, 99); Seed(2, 99); Seed(3, 99);

		await sut.CreateAsync(new CreateSavedSignatureRequest(Png));

		Assert.Equal(4, _rows.Count);
	}

	[Fact]
	public async Task GetMine_ReturnsOnlyMyActiveSignaturesNewestFirst()
	{
		var sut = CreateSut();
		Seed(1, 10, minutesAgo: 30); Seed(2, 10, minutesAgo: 5); Seed(3, 10, deleted: true); Seed(4, 99);

		var result = await sut.GetMineAsync();

		Assert.Equal([2, 1], result.Data!.Select(s => s.Id));
	}

	[Fact]
	public async Task BR_SIG_007_Delete_SoftDeletesWithTheClockTime()
	{
		var sut = CreateSut();
		Seed(1, 10);

		await sut.DeleteAsync(1);

		Assert.True(_rows[0].IsDeleted);
		Assert.Equal(Now, _rows[0].DeletedAt);
		_repo.DidNotReceive().Remove(Arg.Any<EmployeeSavedSignature>());
		await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
	}

	[Fact]
	public async Task BR_SIG_007_DeletingSomeoneElsesOrMissingSignature_Is404()
	{
		var sut = CreateSut();
		Seed(1, 99);

		var other = await Assert.ThrowsAsync<NotFoundException>(() => sut.DeleteAsync(1));
		var missing = await Assert.ThrowsAsync<NotFoundException>(() => sut.DeleteAsync(42));

		Assert.False(_rows[0].IsDeleted);
		Assert.Equal(NotFoundException.For(nameof(EmployeeSavedSignature), 1).Message, other.Message);
		Assert.Equal(NotFoundException.For(nameof(EmployeeSavedSignature), 42).Message, missing.Message);
	}

	[Fact]
	public async Task BR_SIG_007_DeletingAnAlreadyDeletedSignature_Is404()
	{
		var sut = CreateSut();
		Seed(1, 10, deleted: true);

		await Assert.ThrowsAsync<NotFoundException>(() => sut.DeleteAsync(1));
	}

	[Fact]
	public async Task NonEmployeeLogin_Is409OnEveryOperation()
	{
		var sut = CreateSut(employeeId: null);

		await Assert.ThrowsAsync<ConflictException>(() => sut.GetMineAsync());
		await Assert.ThrowsAsync<ConflictException>(() => sut.CreateAsync(new CreateSavedSignatureRequest(Png)));
		await Assert.ThrowsAsync<ConflictException>(() => sut.DeleteAsync(1));
	}

	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("iVBORw0KGgo=")]
	[InlineData("data:image/jpeg;base64,AAAA")]
	[InlineData("data:image/png;base64,")]
	public void D5_InvalidImage_FailsValidation(string image)
	{
		var result = new CreateSavedSignatureRequestValidator().Validate(new CreateSavedSignatureRequest(image));

		Assert.False(result.IsValid);
	}

	[Fact]
	public void D5_ImageOverTheCap_FailsValidation()
	{
		var tooLong = SignatureImage.PngDataUrlPrefix + new string('A', SignatureImage.MaxLength);

		Assert.False(new CreateSavedSignatureRequestValidator().Validate(new CreateSavedSignatureRequest(tooLong)).IsValid);
		Assert.True(new CreateSavedSignatureRequestValidator().Validate(new CreateSavedSignatureRequest(Png)).IsValid);
	}
}
