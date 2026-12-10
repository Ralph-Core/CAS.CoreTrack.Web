using CAS.CoreTrack.Application.Common.Access;
using CAS.CoreTrack.Application.Common.Documents;
using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Models;
using CAS.CoreTrack.Application.Common.Records;
using CAS.CoreTrack.Application.Features.PerformanceEvaluations;
using CAS.CoreTrack.Application.Features.Shared.Roster;
using CAS.CoreTrack.Application.Tests.Scorecard;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static CAS.CoreTrack.Application.Tests.PerformanceEvaluation.EvaluationDb;
using static CAS.CoreTrack.Application.Tests.Scorecard.ScorecardDb;

namespace CAS.CoreTrack.Application.Tests.PerformanceEvaluation;

/// <summary>
/// PerformanceEvaluationService and EvaluationDocumentService on SQLite (see <see cref="EvaluationDb"/>): scoring at
/// save (BR-PEV-001/002/003/004/008), templates (BR-PEV-009), the action plan (BR-PEV-006), the signature-only
/// acknowledgement and its email (BR-PEV-005/007), the frozen Summary Report (BR-PEV-010), HR view-only
/// (BR-PEV-011) and the BR-ACC / BR-SIG set of the Scorecard. Each call is its own request.
/// </summary>
public sealed class EvaluationServiceTests : IDisposable
{
	private const string Png = Records.TestPngs.DataUrl;
	private const string ViewOnly = "Your access is view-only.";
	private static readonly DateOnly Start = new(2026, 11, 1);
	private static readonly DateOnly End = new(2026, 11, 30);

	private readonly RecordingHandler _handler = new();
	private readonly EvaluationDb _pev;
	private readonly ScorecardDb _db;

	public EvaluationServiceTests()
	{
		_pev = new EvaluationDb(services => services.AddScoped<IEvaluationCompletedHandler>(_ => _handler));
		_db = _pev.Db;
		_handler.Db = _db;
	}

	public void Dispose() => _pev.Dispose();

	// ---- helpers: one request per call ------------------------------------------------------

	private async Task<T> As<T>(int employeeId, Func<IPerformanceEvaluationService, Task<T>> call, params string[] codes)
	{
		await using var request = _db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IPerformanceEvaluationService>());
	}

	private async Task<T> Docs<T>(int employeeId, Func<IEvaluationDocumentService, Task<T>> call, params string[] codes)
	{
		await using var request = _db.Request(employeeId, codes);
		return await call(request.ServiceProvider.GetRequiredService<IEvaluationDocumentService>());
	}

	/// <summary>Every criterion of template 1, each section's criteria at one score.</summary>
	private static List<EvaluationScoreRequest> Scores(decimal skills, decimal quantity, decimal approach) =>
	[
		.. SkillsCriteria.Select(id => new EvaluationScoreRequest { CriterionId = id, Score = skills }),
		.. QuantityCriteria.Select(id => new EvaluationScoreRequest { CriterionId = id, Score = quantity }),
		.. ApproachCriteria.Select(id => new EvaluationScoreRequest { CriterionId = id, Score = approach, Comment = "Note" })
	];

	private static CreateEvaluationRequest NewEvaluation(int employeeId) => new()
	{
		DepartmentId = Sfr3Department,
		EmployeeId = employeeId,
		EvaluationDate = new DateOnly(2026, 12, 3),
		PeriodStartDate = Start,
		PeriodEndDate = End,
		Responses = Scores(3, 4, 5), // 0.900 + 1.400 + 1.750 = 4.050 (BR-PEV-002 acceptance case)
		Strengths = "Reliable.",
		AreasForImprovement = "Speed.",
		SupervisorSignature = Png
	};

	private static UpdateEvaluationRequest Edit(List<EvaluationScoreRequest>? scores = null, string strengths = "Edited.") => new()
	{
		EvaluationDate = new DateOnly(2026, 12, 4),
		PeriodStartDate = Start,
		PeriodEndDate = End,
		Responses = scores ?? Scores(3, 4, 5),
		Strengths = strengths,
		AreasForImprovement = "Speed."
	};

	private async Task<int> CreateAsync(int creator, int employeeId) =>
		(await As(creator, s => s.CreateAsync(NewEvaluation(employeeId)))).Data!.Id;

	private Task<ApiResponse> AcknowledgeAsync(int employeeId, int id, params string[] codes) =>
		As(employeeId, s => s.AcknowledgeAsync(id, new AcknowledgeEvaluationRequest { Signature = Png, Version = _db.EvaluationVersion(id) }), codes);

	private Task<EvaluationDetailDto> DetailAsync(int caller, int id, params string[] codes) =>
		As(caller, async s => (await s.GetByIdAsync(id)).Data!, codes);

	private string? Column(int id, string column) => _db.Text($"SELECT CAST({column} AS TEXT) FROM pev.Evaluations WHERE EvaluationId = {id}");

	private static string Missing(int id) => NotFoundException.For("Evaluation", id).Message;

	// ---- BR-PEV-008 / S3: scored at save, weights and label frozen ------------------------------

	[Fact]
	public async Task BR_PEV_008_create_saves_the_weights_the_overall_and_the_label()
	{
		var created = (await As(TlA, s => s.CreateAsync(NewEvaluation(Agent10)))).Data!;

		Assert.Equal(4.050m, created.OverallScore);
		Assert.Equal((2, "Exceeds"), (created.RatingId, created.RatingLabel));
		Assert.Equal(DefaultTemplate, created.TemplateId);
		Assert.Equal([Skills, Quantity, Approach], created.Sections.Select(s => s.SectionId));
		Assert.Equal([30m, 35m, 35m], created.Sections.Select(s => s.Percentage));
		Assert.Equal([0.9m, 1.4m, 1.75m], created.Sections.Select(s => s.Rating));
		Assert.Equal([3, 5, 4], created.Sections.Select(s => s.Items.Count));
		Assert.Equal("Job knowledge", created.Sections[0].Items[0].CriterionName);
		Assert.Equal("Note", created.Sections[2].Items[0].Comment);
		Assert.Null(created.Sections[0].Items[0].Comment); // a blank note is no note
		// Each response row carries its section and weight (pev.Responses.SectionId / SectionPercentage).
		Assert.Equal(12, _db.Scalar($"SELECT COUNT(*) FROM pev.Responses WHERE EvaluationId = {created.Id} AND CreatedAt = '2026-12-03 10:00:00'"));
		Assert.Equal(3, _db.Scalar($"SELECT COUNT(*) FROM pev.Responses WHERE EvaluationId = {created.Id} AND SectionId = {Skills} AND CAST(SectionPercentage AS REAL) = 30"));
		Assert.Equal("Exceeds", Column(created.Id, "RatingLabel"));
	}

	[Fact]
	public async Task BR_PEV_003_an_overall_of_exactly_4000_is_exceeds_end_to_end()
	{
		// Review focus 1: every criterion 4 → 4.000, on the boundary, takes the higher band.
		var created = (await As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with { Responses = Scores(4, 4, 4) }))).Data!;

		Assert.Equal((4.000m, "Exceeds"), (created.OverallScore, created.RatingLabel));
	}

	[Fact]
	public async Task BR_PEV_008_template_change_does_not_alter_saved_result()
	{
		var id = await CreateAsync(TlA, Agent10);

		// The template's weights and a band are edited afterwards. Under the live bands 4.050 would now be Meets.
		_db.Exec($"""
			UPDATE pev.Sections SET Percentage = '50' WHERE SectionId = {Skills};
			UPDATE pev.Sections SET Percentage = '25' WHERE SectionId IN ({Quantity}, {Approach});
			UPDATE pev.RatingScales SET Label = 'EXCEEDS EXPECTATIONS', MinScoreInclusive = '4.1' WHERE RatingId = 2;
			""");

		// Opened and downloaded: the saved weights, overall and label.
		var opened = await DetailAsync(TlA, id);
		await Docs(TlA, d => d.GetPdfAsync(id));
		var pdfModel = Assert.IsType<EvaluationDetailDto>(_db.Pdf.Rendered.Last().Model);
		foreach (var detail in new[] { opened, pdfModel })
		{
			Assert.Equal((4.050m, 2, "Exceeds"), (detail.OverallScore, detail.RatingId, detail.RatingLabel));
			Assert.Equal([30m, 35m, 35m], detail.Sections.Select(s => s.Percentage));
			Assert.Equal([0.9m, 1.4m, 1.75m], detail.Sections.Select(s => s.Rating));
		}

		// Edited without touching the scores: still the saved result.
		var edited = (await As(TlA, s => s.UpdateAsync(id, Edit()))).Data!;
		Assert.Equal((4.050m, 2, "Exceeds"), (edited.OverallScore, edited.RatingId, edited.RatingLabel));
		Assert.Equal(new DateOnly(2026, 12, 4), edited.EvaluationDate);
		Assert.Equal(12, _db.Scalar($"SELECT COUNT(*) FROM pev.Responses WHERE EvaluationId = {id} AND " +
			$"((SectionId = {Skills} AND CAST(SectionPercentage AS REAL) = 30) OR (SectionId <> {Skills} AND CAST(SectionPercentage AS REAL) = 35))"));

		// Re-scored: computed on the SAVED weights (5/3/3 → 1.500 + 1.050 + 1.050 = 3.600; the live 50/25/25 would
		// give 4.000), and a changed overall is banded on the current bands.
		var rescored = (await As(TlA, s => s.UpdateAsync(id, Edit(Scores(5, 3, 3))))).Data!;
		Assert.Equal((3.600m, "Meets"), (rescored.OverallScore, rescored.RatingLabel));
		Assert.Equal([30m, 35m, 35m], rescored.Sections.Select(s => s.Percentage));
		Assert.Equal(3, _db.Scalar($"SELECT COUNT(*) FROM pev.Responses WHERE EvaluationId = {id} AND SectionId = {Skills} " +
			"AND CAST(Score AS REAL) = 5 AND UpdatedAt = '2026-12-03 10:00:00'"));
	}

	// ---- BR-PEV-001 / S3: every criterion scored once, 0 to 5 -----------------------------------

	[Fact]
	public async Task BR_PEV_001_scores_must_cover_exactly_the_form()
	{
		var missingOne = Scores(3, 4, 5).Skip(1).ToList();
		var extra = Scores(3, 4, 5).Append(new EvaluationScoreRequest { CriterionId = OtherCriteria[0], Score = 3 }).ToList();

		foreach (var responses in new[] { missingOne, extra })
		{
			var error = await Assert.ThrowsAsync<ValidationException>(() =>
				As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with { Responses = responses })));
			Assert.Equal([EvaluationMessages.ScoresDoNotMatchForm], error.Errors["Responses"]);
		}

		// An edit must score exactly the saved criteria too.
		var id = await CreateAsync(TlA, Agent10);
		await Assert.ThrowsAsync<ValidationException>(() => As(TlA, s => s.UpdateAsync(id, Edit(missingOne))));
		Assert.Equal(1, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations"));
		Assert.Equal("4.05", Column(id, "CAST(OverallScore AS REAL)"));
	}

	// ---- BR-PEV-006: the Developmental Action Plan --------------------------------------------

	[Fact]
	public async Task BR_PEV_006_strengths_and_areas_need_visible_content_remarks_are_optional()
	{
		var strengths = await Assert.ThrowsAsync<ValidationException>(() =>
			As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with { Strengths = "<p><br></p>" })));
		Assert.Equal([EvaluationMessages.StrengthsRequired], strengths.Errors["Strengths"]);

		var areas = await Assert.ThrowsAsync<ValidationException>(() =>
			As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with { AreasForImprovement = "<p> &nbsp; </p>" })));
		Assert.Equal([EvaluationMessages.AreasForImprovementRequired], areas.Errors["AreasForImprovement"]);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations"));

		// Remarks empty (or empty markup) is accepted and stored as nothing; an image alone is content.
		var created = (await As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with
		{
			AdditionalRemarks = "<p><br></p>",
			Strengths = $"<p><img src=\"{Png}\"></p>"
		}))).Data!;
		Assert.Null(created.AdditionalRemarks);
		Assert.Contains("<img", created.Strengths);
		Assert.Equal("<p>Speed.</p>", created.AreasForImprovement);
	}

	[Fact]
	public async Task BR_PEV_006_action_plan_is_sanitised_and_hostile_markup_refused()
	{
		var created = (await As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with
		{
			AdditionalRemarks = "<p>Keep <span class=\"x\">it</span> up</p>"
		}))).Data!;
		Assert.Equal("<p>Keep it up</p>", created.AdditionalRemarks);

		var error = await Assert.ThrowsAsync<ValidationException>(() =>
			As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with { Strengths = "<p onclick=x>Bad <script>x</script></p>" })));
		Assert.Equal([EvaluationMessages.Strengths.Unsupported], error.Errors["Strengths"]);

		var images = "<p>" + string.Concat(Enumerable.Repeat($"<img src=\"{Png}\">", 7)) + "</p>";
		var tooMany = await Assert.ThrowsAsync<ValidationException>(() =>
			As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with { AdditionalRemarks = images })));
		Assert.Equal(["Additional remarks can hold at most 6 images."], tooMany.Errors["AdditionalRemarks"]);
	}

	// ---- BR-PEV-009: templates per department ---------------------------------------------------

	[Fact]
	public async Task BR_PEV_009_unmapped_department_uses_default_template()
	{
		// Department 12 (and 7, and none) have no mapping: the default form, TemplateId 1 (ruling S2).
		foreach (int? department in new int?[] { 12, OtherDepartment, null })
		{
			var template = (await As(TlA, s => s.GetTemplateAsync(department))).Data!;
			Assert.Equal((DefaultTemplate, true), (template.TemplateId, template.IsDefault));
			Assert.Equal([30m, 35m, 35m], template.Sections.Select(s => s.Percentage));
			Assert.Equal([3, 5, 4], template.Sections.Select(s => s.Criteria.Count));
			Assert.Equal(["Outstanding", "Exceeds", "Meets", "Needs Improvement/Marginal", "Unsatisfactory"],
				template.RatingBands.Select(b => b.Label));
		}

		// An evaluation about a department-7 employee is scored on it.
		var created = (await As(TlB, s => s.CreateAsync(NewEvaluation(Agent20) with { DepartmentId = OtherDepartment }))).Data!;
		Assert.Equal(EvaluationTemplates.DefaultTemplateId, created.TemplateId);
	}

	[Fact]
	public async Task BR_PEV_009_mapped_department_uses_its_template_while_it_is_active()
	{
		_db.Exec($"INSERT INTO pev.DepartmentTemplateMap (MapId, DepartmentId, TemplateId) VALUES (1, {OtherDepartment}, {OtherTemplate})");

		var template = (await As(TlB, s => s.GetTemplateAsync(OtherDepartment))).Data!;
		Assert.Equal((OtherTemplate, false), (template.TemplateId, template.IsDefault));
		Assert.Equal([OtherSection], template.Sections.Select(s => s.SectionId));

		// Template 1's scores do not fit department 7's form; its own do.
		await Assert.ThrowsAsync<ValidationException>(() =>
			As(TlB, s => s.CreateAsync(NewEvaluation(Agent20) with { DepartmentId = OtherDepartment })));
		var created = (await As(TlB, s => s.CreateAsync(NewEvaluation(Agent20) with
		{
			DepartmentId = OtherDepartment,
			Responses = OtherCriteria.Select(id => new EvaluationScoreRequest { CriterionId = id, Score = 5 }).ToList()
		}))).Data!;
		Assert.Equal((OtherTemplate, 5.000m, "Outstanding"), (created.TemplateId, created.OverallScore, created.RatingLabel));

		// An inactive mapped template falls back to the default.
		_db.Exec($"UPDATE pev.Templates SET IsActive = 0 WHERE TemplateId = {OtherTemplate}");
		Assert.Equal(DefaultTemplate, (await As(TlB, s => s.GetTemplateAsync(OtherDepartment))).Data!.TemplateId);
	}

	[Fact]
	public async Task BR_PEV_009_template_follows_the_employees_placement_department()
	{
		// HRIS repeats Agent10 under department 7 (mapped to template 2) besides 19 (unmapped: the default). The
		// placement rule (active first, then the lowest DepartmentId; FR I4) puts them in 7, so create scores
		// against template 2, whichever department the picker listed them under.
		_db.Exec($"INSERT INTO pev.DepartmentTemplateMap (MapId, DepartmentId, TemplateId) VALUES (1, {OtherDepartment}, {OtherTemplate})");
		_db.Exec($"INSERT INTO app.OperationEmployeeView VALUES (1, {Agent10}, 'First10', 'Last10', 'Position10', NULL, " +
			$"{OtherDepartment}, {AlphaTeam}, 2, 'Department{OtherDepartment}', 'TeamA', 'e10@corp.test', 2)");

		// The employee wins over the picker's department; the resolved department and template come back.
		foreach (int? pickerDepartment in new int?[] { Sfr3Department, null })
		{
			var template = (await As(TlA, s => s.GetTemplateAsync(pickerDepartment, Agent10))).Data!;
			Assert.Equal((OtherTemplate, false, (int?)OtherDepartment), (template.TemplateId, template.IsDefault, template.DepartmentId));
			Assert.Equal(OtherCriteria, template.Sections.SelectMany(s => s.Criteria).Select(c => c.CriterionId));
		}

		// The department alone keeps the brief's shape.
		Assert.Equal((DefaultTemplate, (int?)Sfr3Department),
			((await As(TlA, s => s.GetTemplateAsync(Sfr3Department))).Data!.TemplateId,
			 (await As(TlA, s => s.GetTemplateAsync(Sfr3Department))).Data!.DepartmentId));

		// A create scored on the template GET returned succeeds, and stores that department and template.
		var created = (await As(TlA, s => s.CreateAsync(NewEvaluation(Agent10) with
		{
			Responses = OtherCriteria.Select(id => new EvaluationScoreRequest { CriterionId = id, Score = 4 }).ToList()
		}))).Data!;
		Assert.Equal((OtherTemplate, (int?)OtherDepartment, 4.000m, "Exceeds"),
			(created.TemplateId, created.DepartmentId, created.OverallScore, created.RatingLabel));
	}

	[Fact]
	public async Task BR_PEV_009_template_by_employee_uses_the_create_scope()
	{
		// The employee's placement is personal data: the same scope as create (BR-ACC-004 / BR-ACC-005).
		Assert.Equal(NotFoundException.For("Employee", Agent20).Message, (await Assert.ThrowsAsync<NotFoundException>(() =>
			As(TlA, s => s.GetTemplateAsync(null, Agent20)))).Message);
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.GetTemplateAsync(null, TlA)));
	}

	[Fact]
	public async Task BR_PEV_011_SEC_L1_template_by_employee_needs_the_create_permission()
	{
		// HR holds performanceevaluation.view only. The employee branch reads the employee's placement (and, through
		// the template, SFR3 membership), so it needs create: 403, before any scope check or lookup.
		string[] viewOnly = ["performanceevaluation.view"];
		async Task<T> WithView<T>(int caller, Func<IPerformanceEvaluationService, Task<T>> call)
		{
			await using var request = _db.RequestWithPermissions(caller, viewOnly);
			return await call(request.ServiceProvider.GetRequiredService<IPerformanceEvaluationService>());
		}

		var error = await Assert.ThrowsAsync<ForbiddenException>(() => WithView(Hr, s => s.GetTemplateAsync(null, Agent10)));
		Assert.Equal("Missing permission 'performanceevaluation.create'.", error.Message);
		// A hidden employee is also 403, not the scope's 404: the permission is checked first.
		await Assert.ThrowsAsync<ForbiddenException>(() => WithView(TlA, s => s.GetTemplateAsync(Sfr3Department, Agent20)));

		// The department alone keeps .view.
		Assert.Equal(DefaultTemplate, (await WithView(Hr, s => s.GetTemplateAsync(Sfr3Department))).Data!.TemplateId);
	}

	// ---- BR-PEV-011: HR view-only ---------------------------------------------------------------

	[Fact]
	public async Task BR_PEV_011_hr_sees_only_sfr3()
	{
		var sfr3 = await CreateAsync(TlA, Agent10);          // stored department 19 (SFR3)
		var other = await CreateAsync(TlB, Agent20);         // stored department 7
		var signed = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, signed);

		var table = (await As(Hr, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50 })))!.Data!;
		Assert.Equal([sfr3, signed], table.Data.Select(r => r.Id).Order());
		Assert.Equal(2, table.RecordsTotal);
		Assert.DoesNotContain(other, table.Data.Select(r => r.Id));

		// Decision #5: Pending is visible too. The tiles count the same rows.
		var summary = (await As(Hr, s => s.GetDashboardSummaryAsync(new EvaluationDashboardSummaryRequest()))).Data!;
		Assert.Equal(new EvaluationDashboardSummaryDto { Records = 2, Completed = 1, Pending = 1, Sfr3Employees = 1 }, summary);

		// The Pending SFR3 evaluation opens, and its record downloads (S7).
		var detail = await DetailAsync(Hr, sfr3);
		Assert.Equal(RecordStatus.Pending, detail.Status);
		var pdf = await Docs(Hr, d => d.GetPdfAsync(sfr3));
		Assert.Equal("Last10 First10 - Performance Evaluation.pdf", pdf.FileName);

		// Judged on the STORED department: HRIS moving the employee changes nothing (open question (x)).
		_db.Exec($"UPDATE app.OperationEmployeeView SET DepartmentId = {OtherDepartment} WHERE EmployeeId = {Agent10}");
		_db.Exec($"UPDATE app.OperationEmployeeView SET DepartmentId = {Sfr3Department} WHERE EmployeeId = {Agent20}");
		Assert.Equal(sfr3, (await DetailAsync(Hr, sfr3)).Id);
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, other));
	}

	[Fact]
	public async Task BR_PEV_011_hr_non_sfr3_is_404()
	{
		var other = await CreateAsync(TlB, Agent20); // stored department 7

		// Exactly the missing-record 404, on every path (BR-ACC-005).
		var thrown = new List<NotFoundException>
		{
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, other)),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(Hr, d => d.GetPdfAsync(other))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(Hr, d => d.SendEmailAsync(other))),
			await Assert.ThrowsAsync<NotFoundException>(() => As(Hr, s => s.UpdateAsync(other, Edit()))),
			await Assert.ThrowsAsync<NotFoundException>(() => As(Hr, s => s.DeleteAsync(other))),
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, other + 100)), // a truly missing id
		};
		Assert.All(thrown.Take(5), e => Assert.Equal(Missing(other), e.Message));
		Assert.Empty(_db.Pdf.Rendered);

		// A null stored department is in no SFR3 set.
		_db.Exec($"UPDATE pev.Evaluations SET DepartmentId = NULL WHERE EvaluationId = {other}");
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Hr, other));
	}

	[Fact]
	public async Task BR_PEV_011_hr_write_refused()
	{
		var sfr3 = await CreateAsync(TlA, Agent10);
		var ownTeam = await CreateAsync(TlB, Agent20);

		// An HR-only caller holds only performanceevaluation.view, so the endpoints answer 403 before the service
		// (EvaluationEndpointTests pins every write's permission). Should a write reach the service, it is still 409.
		Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(() => As(Hr, s => s.UpdateAsync(sfr3, Edit())))).Message);
		Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(() => As(Hr, s => s.DeleteAsync(sfr3)))).Message);
		Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(() => As(Hr, s => s.CreateAsync(NewEvaluation(Agent11))))).Message);

		// A Team Lead who also holds HR reaches Agent10 only through HR: every write is 409 "view-only".
		string[] tlHr = [AccessTypeCodes.TeamLead, AccessTypeCodes.HrPersonnel];
		Assert.Equal(sfr3, (await DetailAsync(TlB, sfr3, tlHr)).Id); // visible (read)
		var refusals = new List<ConflictException>
		{
			await Assert.ThrowsAsync<ConflictException>(() => As(TlB, s => s.UpdateAsync(sfr3, Edit()), tlHr)),
			await Assert.ThrowsAsync<ConflictException>(() => As(TlB, s => s.DeleteAsync(sfr3), tlHr)),
			await Assert.ThrowsAsync<ConflictException>(() => As(TlB, s => s.CreateAsync(NewEvaluation(Agent11)), tlHr)),
			await Assert.ThrowsAsync<ConflictException>(() => Docs(TlB, d => d.SendEmailAsync(sfr3), tlHr)),
		};
		Assert.All(refusals, e => Assert.Equal(ViewOnly, e.Message));
		// Signing as the employee is the subject's alone.
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(TlB, sfr3, tlHr));

		Assert.Equal("Pending", Column(sfr3, "Status"));
		Assert.Equal("<p>Reliable.</p>", Column(sfr3, "Strengths"));
		Assert.Equal(0, _db.Scalar($"SELECT IsDeleted FROM pev.Evaluations WHERE EvaluationId = {sfr3}"));
		Assert.Equal(2, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations"));
		Assert.Empty(_db.Email.Sent);

		// The same caller's own team stays writable (BR-ACC-001: each type judged on its own).
		var edited = (await As(TlB, s => s.UpdateAsync(ownTeam, Edit()), tlHr)).Data!;
		Assert.Equal("<p>Edited.</p>", edited.Strengths);
	}

	// ---- BR-PEV-005 / BR-PEV-007: acknowledgement --------------------------------------------

	[Fact]
	public async Task BR_PEV_005_signature_alone_completes_the_evaluation()
	{
		var id = await CreateAsync(TlA, Agent10);

		var result = await AcknowledgeAsync(Agent10, id);

		Assert.True(result.IsSuccess);
		var detail = await DetailAsync(Agent10, id);
		Assert.Equal(RecordStatus.Completed, detail.Status);
		Assert.True(detail.IsSignedByEmployee);
		var employee = Assert.Single(detail.Signatures, s => s.Role == EvaluationSigning.Employee);
		// D6: SignedAt from IDateTimeProvider, never the column default.
		Assert.Equal((Agent10, Now), (employee.SignedByEmployeeId, employee.SignedAt));
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM pev.Signatures WHERE EvaluationId = {id} AND Role = 'employee' AND SignedAt = '2026-12-03 10:00:00'"));
		// The signature is the employee's only input: the version is the page's, sent back unseen (SEC M4).
		Assert.Equal([nameof(AcknowledgeEvaluationRequest.Signature), nameof(AcknowledgeEvaluationRequest.Version)],
			typeof(AcknowledgeEvaluationRequest).GetProperties().Select(p => p.Name).Order());
	}

	[Fact]
	public async Task BR_PEV_005_only_the_subject_acknowledges()
	{
		var id = await CreateAsync(TlA, Agent10);

		// TlA sees the evaluation but is not the employee: 409. Agent11 cannot see it: 404.
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(TlA, id));
		await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(Agent11, id));
		Assert.Equal("Pending", Column(id, "Status"));
	}

	private Task<ApiResponse> AcknowledgeSeenAsync(int id, DateTime? seen) =>
		As(Agent10, s => s.AcknowledgeAsync(id, new AcknowledgeEvaluationRequest { Signature = Png, Version = seen }));

	[Fact]
	public async Task BR_SIG_001_SEC_M4_acknowledging_an_evaluation_edited_since_it_was_opened_is_409()
	{
		var id = await CreateAsync(TlA, Agent10);
		var opened = (await DetailAsync(Agent10, id)).Version;
		Assert.Equal(Now, opened); // never edited: CreatedAt

		// The supervisor edits after the employee opened the page.
		_db.SetNow(Now.AddMinutes(5));
		await As(TlA, s => s.UpdateAsync(id, Edit(Scores(1, 1, 1), "Changed after you read it.")));

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeSeenAsync(id, opened));
		Assert.Equal("This record changed after you opened it. Reload and review it before signing.", error.Message);
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeSeenAsync(id, null));
		Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM pev.Signatures WHERE EvaluationId = {id} AND Role = 'employee'"));
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Empty(_handler.Calls);
		Assert.Empty(_db.Email.Sent);

		// Reloaded: the new version (UpdatedAt) signs what the employee now sees.
		var reloaded = await DetailAsync(Agent10, id);
		Assert.Equal(Now.AddMinutes(5), reloaded.Version);
		Assert.True((await AcknowledgeSeenAsync(id, reloaded.Version)).IsSuccess);
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task BR_SIG_001_SEC_M4_a_hidden_or_completed_evaluation_keeps_its_own_answer_whatever_the_version()
	{
		var id = await CreateAsync(TlA, Agent10);
		var stale = Now.AddDays(-1);

		// Out of scope stays 404 (ADR 0006), not the version's 409.
		await Assert.ThrowsAsync<NotFoundException>(() =>
			As(Agent11, s => s.AcknowledgeAsync(id, new AcknowledgeEvaluationRequest { Signature = Png, Version = stale })));

		await AcknowledgeAsync(Agent10, id);
		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeSeenAsync(id, stale));
		Assert.Equal("This record is completed and can no longer be signed.", error.Message);
	}

	[Fact]
	public async Task BR_PEV_007_signed_email_goes_to_evaluator_cc_employee_with_pdf()
	{
		var id = await CreateAsync(TlA, Agent10);

		await AcknowledgeAsync(Agent10, id);

		var message = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e2@corp.test"], message.To);       // the evaluator
		Assert.Equal(["e10@corp.test"], message.Cc!);     // the employee
		Assert.Equal("Performance Evaluation Acknowledgement | First10 Last10", message.Subject); // ruling P2
		Assert.Contains("Hi First2,", message.HtmlBody);
		Assert.Contains("First10 Last10 has acknowledged the performance evaluation.", message.HtmlBody);
		Assert.DoesNotContain("Scorecard", message.HtmlBody);
		var attachment = Assert.Single(message.Attachments!);
		Assert.Equal(("Last10 First10 - 12032026" + id + ".pdf", "application/pdf"), (attachment.FileName, attachment.ContentType));
		Assert.Equal(FakePdfRenderer.Bytes, attachment.Content);
		var rendered = Assert.Single(_db.Pdf.Rendered);
		Assert.Equal(EvaluationDocumentService.PdfTemplate, rendered.Template);
		Assert.Equal(RecordStatus.Completed, Assert.IsType<EvaluationDetailDto>(rendered.Model).Status);
	}

	[Fact]
	public async Task BR_PEV_007_a_failed_pdf_or_email_never_undoes_the_signature_and_logs_no_server_text()
	{
		var first = await CreateAsync(TlA, Agent10);
		var second = await CreateAsync(TlA, Agent11);

		_db.Pdf.Fail = new InvalidOperationException("renderer down");
		Assert.True((await AcknowledgeAsync(Agent10, first)).IsSuccess);
		_db.Pdf.Fail = null;
		_db.Email.Fail = new EmailDeliveryException(550, new InvalidOperationException("550 <e2@corp.test> unknown user"));
		Assert.True((await AcknowledgeAsync(Agent11, second)).IsSuccess);

		Assert.Equal(("Completed", "Completed"), (Column(first, "Status"), Column(second, "Status")));
		Assert.Equal(2, _db.Scalar("SELECT COUNT(*) FROM pev.Signatures WHERE Role = 'employee'"));
		Assert.Empty(_db.Email.Sent);
		var errors = _db.Logs.Entries.Where(e => e.Level == LogLevel.Error).ToList();
		Assert.Equal(2, errors.Count);
		Assert.All(errors, e =>
		{
			Assert.Null(e.Exception);
			Assert.DoesNotContain("@", e.Message);
			Assert.DoesNotContain("unknown user", e.Message);
		});
		Assert.Contains($"evaluation {first}", errors[0].Message);
		Assert.Contains(nameof(EmailDeliveryException), errors[1].Message);
		Assert.Contains("550", errors[1].Message);
	}

	// ---- S6: the evaluation-completed hook ------------------------------------------------------

	[Fact]
	public async Task Completed_handlers_run_after_the_commit_with_the_stored_department()
	{
		var id = await CreateAsync(TlA, Agent10);
		Assert.Empty(_handler.Calls); // create completes nothing

		await AcknowledgeAsync(Agent10, id);

		var call = Assert.Single(_handler.Calls);
		Assert.Equal(new EvaluationCompleted(id, Agent10, TlA, Sfr3Department, Now), call.Event);
		Assert.Equal("Completed", call.StatusSeen); // committed before the handler ran
		Assert.False(call.Token.CanBeCanceled);      // CancellationToken.None
		Assert.Single(_db.Email.Sent);               // and the signed email still follows
	}

	[Fact]
	public async Task Completed_handler_failure_is_logged_and_never_undoes_the_signature_or_the_email()
	{
		var id = await CreateAsync(TlA, Agent10);
		_handler.Fail = new InvalidOperationException("queue down for <hr@corp.test>");

		Assert.True((await AcknowledgeAsync(Agent10, id)).IsSuccess);

		Assert.Equal("Completed", Column(id, "Status"));
		Assert.Single(_db.Email.Sent);
		var error = Assert.Single(_db.Logs.Entries, e => e.Level == LogLevel.Error);
		Assert.Null(error.Exception);
		Assert.DoesNotContain("@", error.Message);
		Assert.Contains(nameof(RecordingHandler), error.Message);

		// A refused acknowledgement reaches no handler.
		_handler.Calls.Clear();
		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));
		Assert.Empty(_handler.Calls);
	}

	// ---- BR-PEV-010: the Summary Report snapshot ------------------------------------------------

	[Fact]
	public async Task BR_PEV_010_snapshot_frozen_after_acknowledge()
	{
		_db.Staffing(Agent10, "2026-11-03", "ABSENT");
		_db.Staffing(Agent10, "2026-11-04", "ABSENT");
		_db.Metric(1, Agent10, "2026-11-02", 91.5m);
		_db.Aggregate(1, Agent10, "2026-11-01", 88m);
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);
		var signed = await DetailAsync(TlA, id);

		// Later: more absences, the SFR3 files re-uploaded, and department 19 dropped from the SFR3 setting.
		_db.Staffing(Agent10, "2026-11-05", "ABSENT");
		_db.Exec("UPDATE sfr3.PerformanceMetrics SET IsCurrent = 0; UPDATE sfr3.ScorecardAggregates SET IsCurrent = 0;");
		_db.Metric(2, Agent10, "2026-11-02", 40m);
		_db.Exec($"INSERT INTO scr.DepartmentScoreSourceMap (MapId, DepartmentId, ScoreSourceId) VALUES (1, {OtherDepartment}, 1), (2, {OtherDepartment}, 2)");

		var reopened = await DetailAsync(TlA, id);
		await Docs(TlA, d => d.GetPdfAsync(id));
		var pdfModel = Assert.IsType<EvaluationDetailDto>(_db.Pdf.Rendered.Last().Model);

		foreach (var report in new[] { reopened.SummaryReport, pdfModel.SummaryReport })
		{
			Assert.Equal([new DateOnly(2026, 11, 3), new DateOnly(2026, 11, 4)], report.Attendance.Select(a => a.ShiftDate));
			Assert.Equal(2, report.AbsenceCount);
			Assert.True(report.ShowSfr3Metrics);
			Assert.True(report.ShowSfr3Aggregates);
			Assert.Equal([91.5m], report.Sfr3Metrics.Select(m => m.PerformanceScore));
			Assert.Equal([88m], report.Sfr3Aggregates.Select(m => m.PerformanceScore));
		}
		Assert.Equal(signed.SnapshotAt, reopened.SnapshotAt);
	}

	[Fact]
	public async Task BR_PEV_010_edit_before_signing_refreshes_snapshot_and_card_decision()
	{
		var id = await CreateAsync(TlB, Agent20); // department 7: no cards
		Assert.False((await DetailAsync(TlB, id)).SummaryReport.ShowSfr3Metrics);
		_db.Staffing(Agent20, "2026-11-05", "ABSENT");
		_db.Exec($"INSERT INTO scr.DepartmentScoreSourceMap (MapId, DepartmentId, ScoreSourceId) VALUES (1, {OtherDepartment}, 1), (2, {OtherDepartment}, 2)");

		var edited = (await As(TlB, s => s.UpdateAsync(id, Edit()))).Data!;

		Assert.Equal(1, edited.SummaryReport.AbsenceCount);
		Assert.True(edited.SummaryReport.ShowSfr3Metrics);
		Assert.True(edited.SummaryReport.ShowSfr3Aggregates);
		Assert.Equal(1, _db.Scalar($"SELECT HasSfr3MetricsCard FROM pev.Evaluations WHERE EvaluationId = {id}"));
		Assert.Equal(TlB, edited.CreatedBy); // kept on update
	}

	// ---- BR-SIG / BR-ACC (the Scorecard set) ------------------------------------------------------

	[Fact]
	public async Task BR_SIG_001_create_is_pending_with_supervisor_signature_and_snapshot()
	{
		_db.Staffing(Agent10, "2026-11-01", "ABSENT");
		_db.Staffing(Agent10, "2026-12-01", "ABSENT"); // after the period: out
		_db.Metric(1, Agent10, "2026-11-02", 91.5m);

		var created = (await As(TlA, s => s.CreateAsync(NewEvaluation(Agent10)))).Data!;

		Assert.Equal(RecordStatus.Pending, created.Status);
		Assert.False(created.IsSignedByEmployee);
		Assert.Equal((TlA, TlA, Now, Now), (created.EvaluatorId, created.CreatedBy, created.CreatedAt, created.SnapshotAt));
		Assert.Equal(("Position10", Sfr3Department, "Department19"), (created.EmployeePosition, created.DepartmentId, created.DepartmentName));
		Assert.Equal(("First10 Last10", "First2 Last2"), (created.EmployeeName, created.EvaluatorName));
		var signature = Assert.Single(created.Signatures);
		Assert.Equal((EvaluationSigning.Supervisor, TlA, Now, Png), (signature.Role, signature.SignedByEmployeeId, signature.SignedAt, signature.Signature));
		Assert.Equal([new DateOnly(2026, 11, 1)], created.SummaryReport.Attendance.Select(a => a.ShiftDate));
		Assert.True(created.SummaryReport.ShowSfr3Metrics);
		Assert.True(created.SummaryReport.ShowSfr3Aggregates);
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM pev.ScoreRecords WHERE EvaluationId = {created.Id} AND CreatedAt = '2026-12-03 10:00:00'"));
	}

	[Fact]
	public async Task BR_SIG_002_edit_after_employee_signs_is_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		// The creator and an Admin alike, even with an invalid body: 409.
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit())));
		await Assert.ThrowsAsync<ConflictException>(() => As(Admin, s => s.UpdateAsync(id, Edit(Scores(3, 4, 5).Skip(2).ToList()))));

		Assert.Equal("<p>Reliable.</p>", Column(id, "Strengths"));
	}

	[Fact]
	public async Task BR_SIG_002_edit_after_signing_is_409_even_with_bad_action_plan()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		// The signed check wins over the action plan's 400 (seven images in Strengths, BR-PEV-006 / BR-SCR-007 limits).
		var img = $"<img src=\"{Png}\">";
		await Assert.ThrowsAsync<ConflictException>(() =>
			As(TlA, s => s.UpdateAsync(id, Edit(strengths: "<p>" + string.Concat(Enumerable.Repeat(img, 7)) + "</p>"))));
	}

	[Fact]
	public async Task BR_SIG_002_tl_cannot_delete_signed_admin_can()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));
		Assert.Equal(0, _db.Scalar($"SELECT IsDeleted FROM pev.Evaluations WHERE EvaluationId = {id}"));

		await As(Admin, s => s.DeleteAsync(id));
		Assert.Equal(1, _db.Scalar($"SELECT IsDeleted FROM pev.Evaluations WHERE EvaluationId = {id}")); // BR-SIG-007
		await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Admin, id));               // ADR 0002
	}

	[Fact]
	public async Task BR_SIG_002_tl_cannot_edit_or_delete_another_creators_record_admin_can_edit_unsigned()
	{
		var id = await CreateAsync(Admin, Agent10); // in TlA's team, created by Admin

		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit())));
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.DeleteAsync(id)));

		var edited = (await As(Admin, s => s.UpdateAsync(id, Edit(strengths: "By admin.")))).Data!;
		Assert.Equal("<p>By admin.</p>", edited.Strengths);
	}

	[Fact]
	public async Task BR_SIG_002_tl_deletes_own_unsigned()
	{
		var id = await CreateAsync(TlA, Agent10);

		await As(TlA, s => s.DeleteAsync(id));

		Assert.Equal(1, _db.Scalar($"SELECT IsDeleted FROM pev.Evaluations WHERE EvaluationId = {id}"));
	}

	[Fact]
	public async Task BR_ACC_004_cannot_create_about_self()
	{
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.CreateAsync(NewEvaluation(TlA))));
		await Assert.ThrowsAsync<ConflictException>(() => As(Admin, s => s.CreateAsync(NewEvaluation(Admin))));

		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations"));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Signatures"));
	}

	[Fact]
	public async Task BR_ACC_001_hr_cannot_create()
	{
		// BR-PEV-011: HR reaches an SFR3 employee view-only (409 "view-only"); a non-SFR3 employee not at all
		// (the BR-ACC-005 404 for an employee). Either way nothing is written.
		Assert.Equal(ViewOnly, (await Assert.ThrowsAsync<ConflictException>(() =>
			As(Hr, s => s.CreateAsync(NewEvaluation(Agent10))))).Message);
		Assert.Equal(NotFoundException.For("Employee", Agent20).Message, (await Assert.ThrowsAsync<NotFoundException>(() =>
			As(Hr, s => s.CreateAsync(NewEvaluation(Agent20) with { DepartmentId = OtherDepartment })))).Message);

		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations"));
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Signatures"));
	}

	[Fact]
	public async Task BR_ACC_005_other_team_returns_404()
	{
		var id = await CreateAsync(TlA, Agent10);

		var thrown = new List<NotFoundException>
		{
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.UpdateAsync(id, Edit()))),
			await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.DeleteAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.GetPdfAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => Docs(TlB, d => d.SendEmailAsync(id))),
			await Assert.ThrowsAsync<NotFoundException>(() => AcknowledgeAsync(TlB, id)),
			await Assert.ThrowsAsync<NotFoundException>(() => DetailAsync(Agent20, id)),
		};
		Assert.All(thrown, e => Assert.Equal(Missing(id), e.Message));

		var table = await As(TlB, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50 }));
		Assert.Empty(table.Data!.Data);
		Assert.Equal(0, table.Data.RecordsTotal);
		Assert.Empty(_db.Pdf.Rendered);
		Assert.Empty(_db.Email.Sent);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations WHERE IsDeleted = 1 OR UpdatedAt IS NOT NULL"));
	}

	[Fact]
	public async Task BR_SIG_006_second_employee_signature_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		await AcknowledgeAsync(Agent10, id);

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM pev.Signatures WHERE EvaluationId = {id} AND Role = 'employee'"));
	}

	[Fact]
	public async Task BR_SIG_006_migrated_employee_signature_on_a_pending_row_blocks_another()
	{
		var id = await CreateAsync(TlA, Agent10);
		// A migrated row: Pending, yet already signed by the employee (role spelled differently).
		_db.Exec($"INSERT INTO pev.Signatures (EvaluationId, Role, SignedByEmployeeId, Signature, SignedAt) " +
			$"VALUES ({id}, 'Employee', {Agent10}, '{Png}', '2025-01-01 00:00:00')");

		await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));
		// Signed means locked for edit too (BR-SIG-002).
		await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit())));

		Assert.Equal(2, _db.Scalar($"SELECT COUNT(*) FROM pev.Signatures WHERE EvaluationId = {id}"));
	}

	[Fact]
	public async Task BR_SIG_006_double_acknowledgement_race_stores_one_signature_and_sends_one_email()
	{
		var id = await CreateAsync(TlA, Agent10);
		// Request B acknowledges between request A's read (Pending, unsigned) and A's write.
		_db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(1, _db.Scalar($"SELECT COUNT(*) FROM pev.Signatures WHERE EvaluationId = {id} AND Role = 'employee'"));
		Assert.Equal("Completed", Column(id, "Status"));
		Assert.Single(_db.Email.Sent);
		Assert.Single(_handler.Calls);
	}

	[Fact]
	public async Task BR_SIG_002_edit_loaded_before_signing_and_saved_after_is_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		// The employee signs between the supervisor's read and the supervisor's write.
		_db.BeforeNextSave = () => AcknowledgeAsync(Agent10, id);

		var error = await Assert.ThrowsAsync<ConflictException>(() => As(TlA, s => s.UpdateAsync(id, Edit(Scores(1, 1, 1), "Too late."))));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal("<p>Reliable.</p>", Column(id, "Strengths"));
		Assert.Equal("4.05", Column(id, "CAST(OverallScore AS REAL)"));
		Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM pev.Responses WHERE EvaluationId = {id} AND CAST(Score AS REAL) = 1"));
		Assert.Equal("Completed", Column(id, "Status"));
	}

	[Fact]
	public async Task BR_SIG_007_acknowledgement_loaded_before_a_delete_and_saved_after_is_refused()
	{
		var id = await CreateAsync(TlA, Agent10);
		_db.BeforeNextSave = () => As(Admin, s => s.DeleteAsync(id));

		var error = await Assert.ThrowsAsync<ConflictException>(() => AcknowledgeAsync(Agent10, id));

		Assert.Equal(Infrastructure.Persistence.UnitOfWork.UnitOfWork.ConcurrencyMessage, error.Message);
		Assert.Equal(1, _db.Scalar($"SELECT IsDeleted FROM pev.Evaluations WHERE EvaluationId = {id}"));
		Assert.Equal("Pending", Column(id, "Status"));
		Assert.Equal(0, _db.Scalar($"SELECT COUNT(*) FROM pev.Signatures WHERE EvaluationId = {id} AND Role = 'employee'"));
		Assert.Empty(_db.Email.Sent);
		Assert.Empty(_handler.Calls);
	}

	[Fact]
	public void Signed_email_is_not_reachable_through_a_public_contract()
	{
		var publicMethods = typeof(IPerformanceEvaluationService).Assembly.GetExportedTypes()
			.Where(t => t.Namespace == typeof(IPerformanceEvaluationService).Namespace)
			.SelectMany(t => t.GetMethods())
			.Select(m => m.Name);
		Assert.DoesNotContain("SendSignedAsync", publicMethods);
	}

	// ---- POST /{id}/email (ruling P3) -------------------------------------------------------------

	[Fact]
	public async Task Email_pending_sends_the_to_sign_email_and_completed_resends_the_signed_one()
	{
		var id = await CreateAsync(TlA, Agent10);

		var pending = await Docs(Admin, d => d.SendEmailAsync(id));

		Assert.Equal("Performance evaluation sent to the employee for acknowledgement.", pending.Message);
		var toSign = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e10@corp.test"], toSign.To);  // the employee
		Assert.Equal(["e1@corp.test"], toSign.Cc!);  // Cc the sender
		Assert.Equal("Performance Evaluation Acknowledgement | First10 Last10", toSign.Subject);
		Assert.Contains("<a href=\"https://coretrack.example.test/cas/coretrack/\">", toSign.HtmlBody);
		Assert.Null(toSign.Attachments);

		await AcknowledgeAsync(Agent10, id);
		_db.Email.Sent.Clear();
		var signed = await Docs(TlA, d => d.SendEmailAsync(id));

		Assert.Equal("The signed performance evaluation was emailed.", signed.Message);
		var resend = Assert.Single(_db.Email.Sent);
		Assert.Equal(["e2@corp.test"], resend.To);
		Assert.Equal(["e10@corp.test"], resend.Cc!);
		Assert.Single(resend.Attachments!);
	}

	[Fact]
	public async Task Email_failures_surface_generically_and_the_no_company_email_refusal_keeps_its_message()
	{
		var id = await CreateAsync(TlA, Agent10);

		_db.Email.Fail = new InvalidOperationException("5.7.1 <e10@corp.test>: Relay access denied");
		var failed = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(id)));
		Assert.Equal(EvaluationDocumentService.EmailFailedMessage, failed.Message);
		Assert.Null(failed.InnerException);
		var logged = Assert.Single(_db.Logs.Entries, e => e.Level == LogLevel.Error);
		Assert.Null(logged.Exception);
		Assert.DoesNotContain("@", logged.Message);
		Assert.DoesNotContain("Relay", logged.Message);

		_db.Email.Fail = null;
		_db.Exec($"UPDATE app.OperationEmployeeView SET CompanyEmail = NULL WHERE EmployeeId = {Agent10}");
		var noEmail = await Assert.ThrowsAsync<ConflictException>(() => Docs(TlA, d => d.SendEmailAsync(id)));
		Assert.Equal($"Cannot send the performance evaluation for acknowledgement: employee (ID {Agent10}) has no company email on record.", noEmail.Message);
	}

	// ---- lists, preview, dropdowns -----------------------------------------------------------

	[Fact]
	public async Task BR_ACC_001_table_is_scoped_filtered_and_carries_the_saved_result()
	{
		var a = await CreateAsync(TlA, Agent10);
		var b = await CreateAsync(TlA, Agent11);
		var c = await CreateAsync(TlB, Agent20);
		await As(Admin, s => s.DeleteAsync(b));

		var mine = (await As(TlA, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50 }))).Data!;
		Assert.Equal([a], mine.Data.Select(r => r.Id));
		Assert.Equal((4.050m, "Exceeds"), (mine.Data[0].OverallScore, mine.Data[0].RatingLabel));
		Assert.Equal((1, 1), (mine.RecordsTotal, mine.RecordsFiltered)); // scope applies before paging and counting

		var all = (await As(Admin, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50, SortColumn = "EmployeeName", SortDirection = "desc" }))).Data!;
		Assert.Equal([c, a], all.Data.Select(r => r.Id));

		var search = (await As(Admin, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50, Search = "First20" }))).Data!;
		Assert.Equal([c], search.Data.Select(r => r.Id));
		Assert.Equal((2, 1), (search.RecordsTotal, search.RecordsFiltered));

		var department = (await As(Admin, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50, DepartmentId = Sfr3Department }))).Data!;
		Assert.Equal([a], department.Data.Select(r => r.Id));
		var team = (await As(Admin, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50, BusinessUnitId = RosterBravo }))).Data!;
		Assert.Equal([c], team.Data.Select(r => r.Id));
	}

	[Fact]
	public async Task Mine_lists_only_records_about_me_in_every_status()
	{
		var a = await CreateAsync(TlA, Agent10);
		var b = await CreateAsync(Admin, Agent10);
		await CreateAsync(TlA, Agent11);
		await AcknowledgeAsync(Agent10, a);

		var mine = (await As(Agent10, s => s.GetMineAsync())).Data!;

		Assert.Equal([a, b], mine.Select(r => r.Id).Order());
		Assert.Contains(mine, r => r.Status == RecordStatus.Completed);
		Assert.Empty((await As(TlA, s => s.GetMineAsync())).Data!);
	}

	[Fact]
	public async Task GetSummaryReport_previews_without_saving_and_uses_the_create_scope()
	{
		_db.Staffing(Agent10, "2026-11-03", "ABSENT");

		var preview = (await As(TlA, s => s.GetSummaryReportAsync(
			new EvaluationSummaryReportRequest { EmployeeId = Agent10, PeriodStartDate = Start, PeriodEndDate = End }))).Data!;

		Assert.Equal(1, preview.AbsenceCount);
		Assert.True(preview.ShowSfr3Metrics);
		Assert.Equal(0, _db.Scalar("SELECT COUNT(*) FROM pev.Evaluations"));
		await Assert.ThrowsAsync<NotFoundException>(() => As(TlB, s => s.GetSummaryReportAsync(
			new EvaluationSummaryReportRequest { EmployeeId = Agent10, PeriodStartDate = Start, PeriodEndDate = End })));
	}

	[Fact]
	public async Task Dropdowns_give_hr_the_sfr3_departments_and_never_offer_a_view_only_employee()
	{
		await using (var hr = _db.Request(Hr))
		{
			var pickers = hr.ServiceProvider.GetRequiredService<IRosterPickerService>();
			// The SFR3 department only. The pickers list roster teams (ADR 0011) and HR is on no roster team, so their
			// self-reach (BR-ACC-002, their own My Records) no longer adds department 7 to the filters as the HRIS view did.
			Assert.Equal([Sfr3Department], (await pickers.GetDepartmentsAsync(ScopePolicies.PerformanceEvaluation)).Data!.Select(d => d.Id));
			Assert.Equal([RosterAlpha], (await pickers.GetBusinessUnitsAsync(ScopePolicies.PerformanceEvaluation, Sfr3Department)).Data!.Select(u => u.Id));
			Assert.Empty((await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, Sfr3Department, RosterAlpha)).Data!); // HR creates about no one
		}

		await using var tlHr = _db.Request(TlB, AccessTypeCodes.TeamLead, AccessTypeCodes.HrPersonnel);
		var picker = tlHr.ServiceProvider.GetRequiredService<IRosterPickerService>();
		// TL B + HR: filters show both departments, but only TL B's own team can be evaluated.
		Assert.Equal([Sfr3Department, OtherDepartment], (await picker.GetDepartmentsAsync(ScopePolicies.PerformanceEvaluation)).Data!.Select(d => d.Id));
		Assert.Empty((await picker.GetEmployeesAsync(ScopePolicies.EmployeeRecord, Sfr3Department, RosterAlpha)).Data!);
		Assert.Equal([Agent20], (await picker.GetEmployeesAsync(ScopePolicies.EmployeeRecord, OtherDepartment, RosterBravo)).Data!.Select(e => e.Id));
	}

	[Fact]
	public async Task Hr_filters_offer_the_sfr3_roster_departments()
	{
		await using var hr = _db.Request(Hr);
		var pickers = hr.ServiceProvider.GetRequiredService<IRosterPickerService>();

		Assert.Contains(Sfr3Department, (await pickers.GetDepartmentsAsync(ScopePolicies.PerformanceEvaluation)).Data!.Select(d => d.Id));
		Assert.Empty((await pickers.GetEmployeesAsync(ScopePolicies.EmployeeRecord, Sfr3Department, RosterAlpha)).Data!);
	}

	[Fact]
	public async Task Pdf_is_named_after_the_employee()
	{
		var id = await CreateAsync(TlA, Agent10);

		var pdf = await Docs(TlA, d => d.GetPdfAsync(id));

		Assert.Equal("Last10 First10 - Performance Evaluation.pdf", pdf.FileName);
		Assert.Equal(FakePdfRenderer.Bytes, pdf.Content);
		Assert.Equal(EvaluationDocumentService.PdfTemplate, _db.Pdf.Rendered.Single().Template);
	}

	/// <summary>Records each call and what the database said at that moment; fails on demand.</summary>
	private sealed class RecordingHandler : IEvaluationCompletedHandler
	{
		public ScorecardDb Db { get; set; } = null!;
		public List<(EvaluationCompleted Event, string? StatusSeen, CancellationToken Token)> Calls { get; } = [];
		public Exception? Fail { get; set; }

		public Task HandleAsync(EvaluationCompleted evaluation, CancellationToken ct)
		{
			Calls.Add((evaluation, Db.Text($"SELECT Status FROM pev.Evaluations WHERE EvaluationId = {evaluation.EvaluationId}"), ct));
			if (Fail is not null) throw Fail;
			return Task.CompletedTask;
		}
	}

	[Fact]
	public async Task PerformanceEvaluation_dashboard_business_unit_filter_uses_the_roster_team()
	{
		// ISS-001 / ADR 0011 section 6: Business Unit = the Team Roster team (500 holds Agent10), not the HRIS team (100).
		var a = await CreateAsync(TlA, Agent10);
		await CreateAsync(TlB, Agent20);

		var byRoster = (await As(Admin, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50, BusinessUnitId = RosterAlpha }))).Data!;
		Assert.Equal([a], byRoster.Data.Select(r => r.Id));
		Assert.Empty((await As(Admin, s => s.GetTableAsync(new EvaluationTableRequest { Length = 50, BusinessUnitId = AlphaTeam }))).Data!.Data);
	}

	[Fact]
	public async Task PerformanceEvaluation_detail_business_unit_is_the_roster_team_name()
	{
		var id = await CreateAsync(TlA, Agent10);

		var detail = await DetailAsync(Admin, id);

		Assert.Equal("RosterAlpha", detail.BusinessUnit); // not the HRIS team name "Team100"
	}
}
