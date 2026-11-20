using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Records;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CAS.CoreTrack.Application.Tests.Files;

public class RecordFileReaderTests
{
	private static readonly RecordRef Ref = new("Session", 7);
	private const string Name = "00000000000000000000000000000000.pdf";

	public interface IFileRecord : IScopedRecord
	{
		string? StoredFile { get; }
	}

	private readonly IRecordScope _scope = Substitute.For<IRecordScope>();
	private readonly IFileReader _reader = Substitute.For<IFileReader>();

	private RecordFileReader CreateSut() => new(_scope, _reader);

	[Fact]
	public async Task HiddenRecord_Gives404_AndTheReaderIsNeverCalled()
	{
		var hidden = Substitute.For<IFileRecord>();
		hidden.StoredFile.Returns(Name);
		_scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, hidden, Arg.Any<CancellationToken>())
			.ThrowsAsync(Ref.NotFound());

		var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
			CreateSut().OpenForRecordAsync(ScopePolicies.EmployeeRecord, Ref, hidden, r => r.StoredFile,
				FilePurpose.CoachingAttachment));

		Assert.Equal(Ref.NotFound().Message, ex.Message);
		await _reader.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
	}

	[Fact]
	public async Task MissingRecord_Gives404_AndTheReaderIsNeverCalled()
	{
		_scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, null, Arg.Any<CancellationToken>())
			.ThrowsAsync(Ref.NotFound());

		var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
			CreateSut().OpenForRecordAsync<IFileRecord>(ScopePolicies.EmployeeRecord, Ref, null, r => r.StoredFile,
				FilePurpose.CoachingAttachment));

		Assert.Equal(Ref.NotFound().Message, ex.Message);
		await _reader.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("  ")]
	public async Task VisibleRecordWithoutAFile_GivesTheSame404_AndTheReaderIsNeverCalled(string? stored)
	{
		var record = Substitute.For<IFileRecord>();
		record.StoredFile.Returns(stored);

		var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
			CreateSut().OpenForRecordAsync(ScopePolicies.EmployeeRecord, Ref, record, r => r.StoredFile,
				FilePurpose.CoachingAttachment));

		Assert.Equal(Ref.NotFound().Message, ex.Message);
		await _reader.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
	}

	[Fact]
	public async Task VisibleRecord_OpensTheFileNamedByTheRecord_AfterTheScopeCheck()
	{
		var record = Substitute.For<IFileRecord>();
		record.StoredFile.Returns(Name);
		using var stream = new MemoryStream([1]);
		_reader.OpenReadAsync(Name, FilePurpose.CoachingAttachment, Arg.Any<CancellationToken>()).Returns(stream);

		var result = await CreateSut().OpenForRecordAsync(ScopePolicies.EmployeeRecord, Ref, record,
			r => r.StoredFile, FilePurpose.CoachingAttachment);

		Assert.Same(stream, result);
		Received.InOrder(() =>
		{
			_scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, record, Arg.Any<CancellationToken>());
			_reader.OpenReadAsync(Name, FilePurpose.CoachingAttachment, Arg.Any<CancellationToken>());
		});
	}

	[Fact]
	public void OnlyRecordFileReader_TakesAnIFileReaderInAConstructor()
	{
		var offenders = typeof(IRecordFileReader).Assembly.GetTypes()
			.Where(t => t.GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
				| System.Reflection.BindingFlags.NonPublic)
				.Any(c => c.GetParameters().Any(p => p.ParameterType == typeof(IFileReader))))
			.Select(t => t.Name)
			.ToList();

		Assert.Equal([nameof(RecordFileReader)], offenders);
	}

	[Fact]
	public void IFileStore_NoLongerExposesReading()
	{
		Assert.DoesNotContain(typeof(IFileStore).GetMethods(), m => m.Name == "OpenReadAsync");
	}
}
