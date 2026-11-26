namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>
/// An evaluation the employee has just signed (BR-PEV-005: Completed). Ids only: a handler loads what it needs
/// itself (Plan 12 renders the PDF through the document seam).
/// </summary>
/// <param name="EvaluationId">The completed evaluation.</param>
/// <param name="EmployeeId">The employee it is about.</param>
/// <param name="EvaluatorId">Who wrote it.</param>
/// <param name="DepartmentId">The department STORED on the evaluation (BR-PEV-011 / BR-NTF-001 judge this one).</param>
/// <param name="CompletedAt">The employee signature's SignedAt (Manila, IDateTimeProvider).</param>
public sealed record EvaluationCompleted(int EvaluationId, int EmployeeId, int EvaluatorId, int? DepartmentId, DateTime CompletedAt);

/// <summary>
/// The evaluation-completed hook (Plan 03 "Produces"; Plan 12's <c>EvaluationCompletedNotifier</c> implements it).
/// <para>When: <c>POST /{id}/acknowledge</c> calls every registered handler AFTER the signature and the Completed
/// status are committed, before the signed email. So a signature that fails or rolls back reaches no handler.</para>
/// <para>Best-effort: each handler runs on its own; an exception is logged (type only, SEC L6) and never undoes or
/// masks the signature, and the next handler and the signed email still run. Handlers get
/// <see cref="CancellationToken.None"/>: the client disconnecting must not cancel them.</para>
/// <para>Register handlers in DI (<c>services.AddScoped&lt;IEvaluationCompletedHandler, X&gt;()</c>); none is
/// registered yet, so the call is a no-op until Plan 12.</para>
/// </summary>
public interface IEvaluationCompletedHandler
{
	Task HandleAsync(EvaluationCompleted evaluation, CancellationToken ct);
}
