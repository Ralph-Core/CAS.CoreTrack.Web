using CAS.CoreTrack.Application.Common.Exceptions;
using CAS.CoreTrack.Application.Common.Interfaces;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;

namespace CAS.CoreTrack.Application.Features.PerformanceEvaluations;

/// <summary>Which evaluation form a department uses (BR-PEV-009).</summary>
public static class EvaluationTemplates
{
	/// <summary>
	/// BR-PEV-009 / open question (w), controller ruling S2: the template a department with no active mapping
	/// uses. TemplateId 1 is the old portal's hard-code (PerformanceEvaluationTemplateRepository.cs:13,
	/// <c>.Where(t =&gt; t.TemplateId == 1)</c>; Performance_Evaluation_Schema.sql DESIGN NOTES item 1). As in the
	/// old portal it applies whether or not its IsActive flag is set; change this one constant (or replace it with
	/// a setting) when (w) is answered.
	/// </summary>
	public const int DefaultTemplateId = 1;

	public const string NoTemplateMessage =
		"No evaluation form is available for this department. Ask an administrator to set up the evaluation template.";

	public const string NoBandMessage =
		"No rating band covers this overall score. Ask an administrator to check the evaluation rating scale.";
}

/// <summary>One section of a form as the service scores it: the LIVE weight and the active criteria.</summary>
internal sealed record EvaluationFormSection(
	int SectionId, string Title, string? Description, decimal Percentage, IReadOnlyList<EvaluationTemplateCriterionDto> Criteria);

/// <summary>A template's scorable form: active sections that hold at least one active criterion, in display order.</summary>
internal sealed record EvaluationForm(int TemplateId, string TemplateName, string? Description, bool IsDefault,
	IReadOnlyList<EvaluationFormSection> Sections)
{
	public IEnumerable<int> CriterionIds => Sections.SelectMany(s => s.Criteria).Select(c => c.CriterionId);
}

/// <summary>
/// Reads pev.Templates / Sections / Criteria / RatingScales / DepartmentTemplateMap. Template data is not
/// personal and has no record scope.
/// </summary>
internal sealed class EvaluationTemplateReader(IUnitOfWork unitOfWork, IQueryExecutor executor)
{
	/// <summary>
	/// BR-PEV-009 / ruling S2: the department's mapped template when that template is active (the lowest MapId
	/// among active mapped templates if the map repeats a department), else
	/// <see cref="EvaluationTemplates.DefaultTemplateId"/>. 409 when the chosen template does not exist.
	/// </summary>
	public async Task<EvaluationForm> ForDepartmentAsync(int? departmentId, CancellationToken ct)
	{
		int? mapped = null;
		if (departmentId is { } department)
		{
			mapped = await executor.FirstOrDefaultAsync(
				unitOfWork.Repository<DepartmentTemplateMap>().Query()
					.Where(m => m.DepartmentId == department && m.Template.IsActive)
					.OrderBy(m => m.MapId)
					.Select(m => (int?)m.TemplateId), ct);
		}

		return await FormAsync(mapped ?? EvaluationTemplates.DefaultTemplateId, isDefault: mapped is null, ct);
	}

	private async Task<EvaluationForm> FormAsync(int templateId, bool isDefault, CancellationToken ct)
	{
		var template = await executor.FirstOrDefaultAsync(
			unitOfWork.Repository<EvaluationTemplate>().Query()
				.Where(t => t.TemplateId == templateId)
				.Select(t => new { t.TemplateId, t.TemplateName, t.Description }), ct)
			?? throw new ConflictException(EvaluationTemplates.NoTemplateMessage);

		var sections = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationSection>().Query()
				.Where(s => s.TemplateId == templateId && s.IsActive)
				.Select(s => new { s.SectionId, s.Title, s.Description, s.Percentage, s.DisplayOrder }), ct);
		var criteria = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationCriterion>().Query()
				.Where(c => c.IsActive && c.Section.TemplateId == templateId && c.Section.IsActive)
				.Select(c => new { c.CriterionId, c.SectionId, c.CriterionName, c.Description, c.DisplayOrder }), ct);

		var form = sections
			.OrderBy(s => s.DisplayOrder ?? int.MaxValue).ThenBy(s => s.SectionId)
			.Select(s => new EvaluationFormSection(s.SectionId, s.Title, s.Description, s.Percentage,
				criteria.Where(c => c.SectionId == s.SectionId)
					.OrderBy(c => c.DisplayOrder).ThenBy(c => c.CriterionId)
					.Select(c => new EvaluationTemplateCriterionDto
					{
						CriterionId = c.CriterionId,
						CriterionName = c.CriterionName,
						Description = c.Description
					}).ToList()))
			.Where(s => s.Criteria.Count > 0)
			.ToList();

		// S3: an evaluation is never banded without scores, so a form with nothing to score is refused.
		if (form.Count == 0) throw new ConflictException(EvaluationTemplates.NoTemplateMessage);

		return new EvaluationForm(template.TemplateId, template.TemplateName, template.Description, isDefault, form);
	}

	/// <summary>
	/// BR-PEV-004: the active bands of a template. pev.RatingScales.TemplateId is optional: bands written for the
	/// template replace the shared ones (TemplateId NULL); with none, the shared bands apply. Decimals are compared
	/// in memory (a handful of rows).
	/// </summary>
	public async Task<IReadOnlyList<EvaluationRatingBandDto>> BandsAsync(int templateId, CancellationToken ct)
	{
		var rows = await executor.ToListAsync(
			unitOfWork.Repository<EvaluationRatingScale>().Query()
				.Where(b => b.IsActive && (b.TemplateId == templateId || b.TemplateId == null))
				.Select(b => new { b.RatingId, b.TemplateId, b.Label, b.MinScoreInclusive, b.MaxScoreInclusive, b.DisplayOrder }), ct);

		var own = rows.Where(b => b.TemplateId == templateId).ToList();
		return (own.Count > 0 ? own : rows)
			.OrderByDescending(b => b.MinScoreInclusive).ThenBy(b => b.RatingId)
			.Select(b => new EvaluationRatingBandDto
			{
				RatingId = b.RatingId,
				Label = b.Label,
				MinScore = b.MinScoreInclusive,
				MaxScore = b.MaxScoreInclusive
			}).ToList();
	}

	public static EvaluationTemplateDto ToDto(EvaluationForm form, IReadOnlyList<EvaluationRatingBandDto> bands, int? departmentId) => new()
	{
		TemplateId = form.TemplateId,
		TemplateName = form.TemplateName,
		Description = form.Description,
		IsDefault = form.IsDefault,
		DepartmentId = departmentId,
		Sections = form.Sections.Select(s => new EvaluationTemplateSectionDto
		{
			SectionId = s.SectionId,
			Title = s.Title,
			Description = s.Description,
			Percentage = s.Percentage,
			Criteria = s.Criteria
		}).ToList(),
		RatingBands = bands
	};
}
