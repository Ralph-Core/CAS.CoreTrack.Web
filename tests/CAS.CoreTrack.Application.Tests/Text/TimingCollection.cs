namespace CAS.CoreTrack.Application.Tests.Text;

/// <summary>
/// The wall-clock (linear-time) tests run one at a time, after the parallel tests, so they do not compete with the
/// SQLite and PDF tests for CPU.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class TimingCollection
{
	public const string Name = "Timing";
}
