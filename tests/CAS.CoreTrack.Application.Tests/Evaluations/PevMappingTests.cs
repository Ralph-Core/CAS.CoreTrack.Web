using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.App;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pev;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Application.Tests.Evaluations;

/// <summary>
/// The pev and app.HrAccessEmails mapping as the model sees it (no database): tables, schemas, the
/// concurrency tokens, the frozen card flags and the unique indexes the SQL scripts create.
/// </summary>
public class PevMappingTests
{
	private static IModel Model()
	{
		var options = new DbContextOptionsBuilder<CurrentApplicationDbContext>()
			.UseSqlite("DataSource=:memory:").Options;
		using var context = new CurrentApplicationDbContext(options);
		return context.GetService<IDesignTimeModel>().Model;
	}

	[Theory]
	[InlineData(typeof(EvaluationTemplate), "Templates", "pev")]
	[InlineData(typeof(EvaluationSection), "Sections", "pev")]
	[InlineData(typeof(EvaluationCriterion), "Criteria", "pev")]
	[InlineData(typeof(EvaluationRatingScale), "RatingScales", "pev")]
	[InlineData(typeof(DepartmentTemplateMap), "DepartmentTemplateMap", "pev")]
	[InlineData(typeof(Evaluation), "Evaluations", "pev")]
	[InlineData(typeof(EvaluationResponse), "Responses", "pev")]
	[InlineData(typeof(EvaluationSignature), "Signatures", "pev")]
	[InlineData(typeof(EvaluationAttendanceRecord), "AttendanceRecords", "pev")]
	[InlineData(typeof(EvaluationScoreRecord), "ScoreRecords", "pev")]
	[InlineData(typeof(HrAccessEmail), "HrAccessEmails", "app")]
	public void Every_table_is_named_with_its_schema(Type entity, string table, string schema)
	{
		var type = Model().FindEntityType(entity)!;
		Assert.Equal(table, type.GetTableName());
		Assert.Equal(schema, type.GetSchema());
	}

	[Fact]
	public void Evaluation_status_and_isdeleted_are_concurrency_tokens()
	{
		var type = Model().FindEntityType(typeof(Evaluation))!;
		Assert.True(type.FindProperty(nameof(Evaluation.Status))!.IsConcurrencyToken);
		Assert.True(type.FindProperty(nameof(Evaluation.IsDeleted))!.IsConcurrencyToken);
	}

	[Fact]
	public void Evaluation_card_flags_are_mapped_without_a_default()
	{
		var type = Model().FindEntityType(typeof(Evaluation))!;
		foreach (var name in new[] { nameof(Evaluation.HasSfr3MetricsCard), nameof(Evaluation.HasSfr3AggregateCard) })
		{
			var property = type.FindProperty(name)!;
			Assert.Equal(name, property.GetColumnName());
			Assert.Null(property.GetDefaultValueSql());
			Assert.Equal(Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never, property.ValueGenerated);
		}
	}

	[Fact]
	public void BR_SIG_006_Signatures_are_unique_per_evaluation_and_role()
	{
		var index = Model().FindEntityType(typeof(EvaluationSignature))!.GetIndexes()
			.Single(i => i.GetDatabaseName() == "UX_Signatures_EvaluationId_Role");
		Assert.True(index.IsUnique);
		Assert.Null(index.GetFilter());
		Assert.Equal(["EvaluationId", "Role"], index.Properties.Select(p => p.Name));
	}

	[Fact]
	public void HrAccessEmail_is_unique_among_live_rows_and_has_no_time_default()
	{
		var type = Model().FindEntityType(typeof(HrAccessEmail))!;
		var index = type.GetIndexes().Single(i => i.GetDatabaseName() == "UX_HrAccessEmails_Email_Live");
		Assert.True(index.IsUnique);
		Assert.Equal("[IsDeleted] = 0", index.GetFilter());
		Assert.Equal("Latin1_General_CI_AS", type.FindProperty(nameof(HrAccessEmail.Email))!.GetCollation());
		Assert.Null(type.FindProperty(nameof(HrAccessEmail.CreatedAt))!.GetDefaultValueSql());
	}

	[Fact]
	public void Responses_are_unique_per_evaluation_and_criterion()
	{
		var index = Model().FindEntityType(typeof(EvaluationResponse))!.GetIndexes()
			.Single(i => i.GetDatabaseName() == "UQ_Responses_Evaluation_Criterion");
		Assert.True(index.IsUnique);
	}
}
