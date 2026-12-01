using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Files;
using CAS.CoreTrack.Application.Common.Records;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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

	/// <summary>Application, Infrastructure and Web.Server: every assembly a module's code can live in.</summary>
	private static readonly System.Reflection.Assembly[] ProductionAssemblies =
	[
		typeof(IRecordFileReader).Assembly,
		typeof(CAS.CoreTrack.Infrastructure.DependencyInjection).Assembly,
		typeof(CAS.CoreTrack.Web.Server.Controllers.ApiControllerBase).Assembly
	];

	private static bool TakesFileReader(System.Reflection.MethodBase method) =>
		method.GetParameters().Any(p => p.ParameterType == typeof(IFileReader));

	[Fact]
	public void L4_OnlyRecordFileReader_TakesAnIFileReader_InAnyProductionAssembly()
	{
		const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static
			| System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly;

		// Constructors, and methods too (controller actions and middleware InvokeAsync take services as parameters).
		var offenders = ProductionAssemblies.SelectMany(a => a.GetTypes())
			.Where(t => t.GetConstructors(all).Any(TakesFileReader) || t.GetMethods(all).Any(TakesFileReader))
			.Select(t => t.FullName)
			.ToList();

		// Plan 06 R7: a policy document is not an IScopedRecord, so PolicyDocumentService checks its own access
		// (PolicyAccess: 404 out of reach) before it opens the file named on the document. Plan 06 R15: a File Manager file is
		// not one either, so FileManagerFileService runs the Admin guard and the live-row lookup (trashed = 404) first. The
		// only other consumers. Plan 06 final fix wave (security audit H1/H2): PolicyService reads back ONLY the file its
		// own IFileStore.SaveAsync call just returned (never a name from a request or a row), to run the package inspector
		// before the document row is saved; it serves nothing.
		Assert.Equal(
			new[]
			{
				typeof(RecordFileReader).FullName,
				typeof(CAS.CoreTrack.Application.Features.Policies.PolicyDocumentService).FullName,
				typeof(CAS.CoreTrack.Application.Features.Policies.PolicyService).FullName,
				typeof(CAS.CoreTrack.Application.Features.FileManager.FileManagerFileService).FullName
			}.Order(),
			offenders.Order());
	}

	[Fact]
	public void L4_NoTypeIsBothTheStoreAndTheReader()
	{
		// Otherwise any IFileStore holder can cast it to IFileReader and skip the scope check.
		var both = ProductionAssemblies.SelectMany(a => a.GetTypes())
			.Where(t => typeof(IFileStore).IsAssignableFrom(t) && typeof(IFileReader).IsAssignableFrom(t))
			.Select(t => t.FullName)
			.ToList();

		Assert.Empty(both);
	}

	[Fact]
	public void L4_AddInfrastructure_RegistersNoConcreteStore_AndTheStoreIsNotAReader()
	{
		var root = Path.Combine(Path.GetTempPath(), "ct-l4-" + Guid.NewGuid().ToString("N"));
		var configuration = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["ConnectionStrings:DefaultConnection"] = "Server=unused;Database=unused",
				["ConnectionStrings:CoreTrack"] = "Server=unused;Database=unused",
				["Files:Root"] = root
			}).Build();
		var environment = Substitute.For<Microsoft.Extensions.Hosting.IHostEnvironment>();
		environment.EnvironmentName.Returns("Development");
		environment.ContentRootPath.Returns(Path.GetTempPath());

		var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
		services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(configuration);
		services.AddSingleton(environment);
		// Plan 06 R14: the store's IFileTypePolicySource reads fmg.AllowedFileTypes through the unit of work, which logs;
		// the host always registers logging.
		services.AddLogging();
		CAS.CoreTrack.Infrastructure.DependencyInjection.AddInfrastructure(services, configuration, environment);

		// Only the interfaces are registered: no concrete file class can be injected and cast.
		Assert.DoesNotContain(services, d => d.ServiceType.Namespace == typeof(CAS.CoreTrack.Infrastructure.Files.LocalFileStore).Namespace);

		using var provider = services.BuildServiceProvider();
		using var scope = provider.CreateScope();
		var store = scope.ServiceProvider.GetRequiredService<IFileStore>();
		var reader = scope.ServiceProvider.GetRequiredService<IFileReader>();
		Assert.False(store is IFileReader);
		Assert.False(reader is IFileStore);
	}

	[Fact]
	public void IFileStore_NoLongerExposesReading()
	{
		Assert.DoesNotContain(typeof(IFileStore).GetMethods(), m => m.Name == "OpenReadAsync");
	}
}
