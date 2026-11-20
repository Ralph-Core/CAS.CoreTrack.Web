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

	private readonly IRecordScope _scope = Substitute.For<IRecordScope>();
	private readonly IFileStore _store = Substitute.For<IFileStore>();

	[Fact]
	public async Task HiddenRecord_Gives404_AndTheStoreIsNeverCalled()
	{
		_scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, null, Arg.Any<CancellationToken>())
			.ThrowsAsync(Ref.NotFound());
		var sut = new RecordFileReader(_scope, _store);

		var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
			sut.OpenForRecordAsync(ScopePolicies.EmployeeRecord, Ref, null, Name, FilePurpose.CoachingAttachment));

		Assert.Equal(Ref.NotFound().Message, ex.Message);
		await _store.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
	}

	[Fact]
	public async Task VisibleRecord_OpensThroughTheStore_AfterTheScopeCheck()
	{
		var record = Substitute.For<IScopedRecord>();
		using var stream = new MemoryStream([1]);
		_store.OpenReadAsync(Name, FilePurpose.CoachingAttachment, Arg.Any<CancellationToken>()).Returns(stream);
		var sut = new RecordFileReader(_scope, _store);

		var result = await sut.OpenForRecordAsync(ScopePolicies.EmployeeRecord, Ref, record, Name, FilePurpose.CoachingAttachment);

		Assert.Same(stream, result);
		Received.InOrder(() =>
		{
			_scope.EnsureCanViewAsync(ScopePolicies.EmployeeRecord, Ref, record, Arg.Any<CancellationToken>());
			_store.OpenReadAsync(Name, FilePurpose.CoachingAttachment, Arg.Any<CancellationToken>());
		});
	}
}
