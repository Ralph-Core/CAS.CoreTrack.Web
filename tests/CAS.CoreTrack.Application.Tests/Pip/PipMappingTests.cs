using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pip;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Application.Tests.PipMapping;

/// <summary>
/// The pip mapping as the model sees it (no database): tables, schemas, column names, the concurrency tokens,
/// Status (required, max length, CHECK), decimal precision, the unique indexes, the alternate key and the
/// foreign keys (including the composite one) that the SQL scripts create.
/// </summary>
public class PipMappingTests
{
	private static IModel Model()
	{
		var options = new DbContextOptionsBuilder<CurrentApplicationDbContext>()
			.UseSqlite("DataSource=:memory:").Options;
		using var context = new CurrentApplicationDbContext(options);
		return context.GetService<IDesignTimeModel>().Model;
	}

	private static IEntityType Type<T>() => Model().FindEntityType(typeof(T))!;

	[Theory]
	[InlineData(typeof(PipStatus), "Statuses")]
	[InlineData(typeof(PipReviewObjective), "ReviewObjectives")]
	[InlineData(typeof(PipTemplate), "Templates")]
	[InlineData(typeof(PipSession), "Sessions")]
	[InlineData(typeof(PipIssue), "Issues")]
	[InlineData(typeof(PipSignature), "Signatures")]
	[InlineData(typeof(PipWeeklyCheckIn), "WeeklyCheckInLogs")]
	[InlineData(typeof(PipCheckInSignature), "WeeklyCheckInSignatures")]
	[InlineData(typeof(PipObjectiveRecord), "ReviewObjectiveRecords")]
	public void Every_table_is_named_with_its_schema(Type entity, string table)
	{
		var type = Model().FindEntityType(entity)!;
		Assert.Equal(table, type.GetTableName());
		Assert.Equal("pip", type.GetSchema());
	}

	[Fact]
	public void Session_columns_are_named_explicitly()
	{
		var type = Type<PipSession>();
		foreach (var name in new[] { "SessionId", "EmployeeId", "PositionTitle", "DepartmentId", "DepartmentName",
			"L1ManagerId", "L1PositionTitle", "L2ManagerId", "L2PositionTitle", "StatusId", "Status", "PeriodStart",
			"PeriodEnd", "ReviewLength", "DurationStart", "DurationEnd", "FirstMonthEndReview", "SecondMonthEndReview",
			"AttachmentFileName", "IsDeleted", "CreatedBy", "CreatedAt", "UpdatedBy", "UpdatedAt" })
			Assert.Equal(name, type.FindProperty(name)!.GetColumnName());
	}

	[Fact]
	public void Session_status_is_required_50_chars_with_the_two_value_check()
	{
		var type = Type<PipSession>();
		var status = type.FindProperty(nameof(PipSession.Status))!;
		Assert.False(status.IsNullable);
		Assert.Equal(50, status.GetMaxLength());
		Assert.Equal("[Status] = N'Completed' OR [Status] = N'Pending'",
			type.GetCheckConstraints().Single(c => c.Name == "CK_Sessions_Status").Sql);
	}

	[Fact]
	public void Session_period_duration_and_review_length_checks_are_declared()
	{
		var checks = Type<PipSession>().GetCheckConstraints().Select(c => c.Name).ToList();
		Assert.Contains("CK_Sessions_Period", checks);
		Assert.Contains("CK_Sessions_Duration", checks);
		Assert.Contains("CK_Sessions_ReviewLength", checks);
	}

	[Fact]
	public void BR_PIP_001_Review_length_is_decimal_5_2()
	{
		var property = Type<PipSession>().FindProperty(nameof(PipSession.ReviewLength))!;
		Assert.Equal(5, property.GetPrecision());
		Assert.Equal(2, property.GetScale());
		Assert.Equal(typeof(decimal), Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType);
	}

	[Fact]
	public void Session_dates_are_date_columns()
	{
		var type = Type<PipSession>();
		foreach (var name in new[] { "PeriodStart", "PeriodEnd", "DurationStart", "DurationEnd", "FirstMonthEndReview",
			"SecondMonthEndReview" })
			Assert.Equal("date", type.FindProperty(name)!.GetColumnType());
	}

	[Fact]
	public void Session_and_check_in_updatedat_are_the_concurrency_tokens()
	{
		Assert.True(Type<PipSession>().FindProperty(nameof(PipSession.UpdatedAt))!.IsConcurrencyToken);
		Assert.True(Type<PipWeeklyCheckIn>().FindProperty(nameof(PipWeeklyCheckIn.UpdatedAt))!.IsConcurrencyToken);
		Assert.False(Type<PipSession>().FindProperty(nameof(PipSession.Status))!.IsConcurrencyToken);
	}

	[Fact]
	public void Session_createdby_is_required_and_createdat_has_no_database_default_applied()
	{
		var type = Type<PipSession>();
		Assert.False(type.FindProperty(nameof(PipSession.CreatedBy))!.IsNullable);
		Assert.Equal(ValueGenerated.Never, type.FindProperty(nameof(PipSession.CreatedAt))!.ValueGenerated);
	}

	[Fact]
	public void Signed_at_is_never_filled_by_the_database()
	{
		Assert.Equal(ValueGenerated.Never, Type<PipSignature>().FindProperty(nameof(PipSignature.SignedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never,
			Type<PipCheckInSignature>().FindProperty(nameof(PipCheckInSignature.SignedAt))!.ValueGenerated);
	}

	[Fact]
	public void Role_checks_list_the_code_constants()
	{
		Assert.Equal("[Role] = N'Employee' OR [Role] = N'Supervisor'",
			Type<PipSignature>().GetCheckConstraints().Single(c => c.Name == "CK_Signatures_Role").Sql);
		Assert.Equal("[Role] = N'Manager' OR [Role] = N'Employee'",
			Type<PipCheckInSignature>().GetCheckConstraints().Single(c => c.Name == "CK_WeeklyCheckInSignatures_Role").Sql);
		Assert.Equal(300, Type<PipSignature>().FindProperty(nameof(PipSignature.Role))!.GetMaxLength());
		Assert.Equal(50, Type<PipCheckInSignature>().FindProperty(nameof(PipCheckInSignature.Role))!.GetMaxLength());
	}

	[Fact]
	public void Check_in_evaluation_check_is_declared()
	{
		Assert.Equal("[EvaluationEnd] IS NULL OR [EvaluationStart] IS NULL OR [EvaluationEnd] >= [EvaluationStart]",
			Type<PipWeeklyCheckIn>().GetCheckConstraints().Single(c => c.Name == "CK_WeeklyCheckInLogs_Evaluation").Sql);
	}

	[Fact]
	public void Objective_record_keeps_the_objective_name_snapshot()
	{
		var property = Type<PipObjectiveRecord>().FindProperty(nameof(PipObjectiveRecord.ObjectiveName))!;
		Assert.Equal("ObjectiveName", property.GetColumnName());
		Assert.Equal(500, property.GetMaxLength());
		Assert.True(property.IsNullable);
	}

	[Theory]
	[InlineData(typeof(PipStatus), "UQ_Statuses_StatusCode", new[] { "StatusCode" })]
	[InlineData(typeof(PipSignature), "UQ_Signatures_Session_Role", new[] { "SessionId", "Role" })]
	[InlineData(typeof(PipCheckInSignature), "UQ_WeeklyCheckInSignatures_CheckIn_Role", new[] { "WeeklyCheckInId", "Role" })]
	[InlineData(typeof(PipObjectiveRecord), "UQ_ReviewObjectiveRecords_CheckIn_Objective", new[] { "WeeklyCheckInId", "ObjectiveId" })]
	public void BR_SIG_006_Unique_indexes_are_declared_and_not_filtered(Type entity, string indexName, string[] columns)
	{
		var index = Model().FindEntityType(entity)!.GetIndexes().Single(i => i.GetDatabaseName() == indexName);
		Assert.True(index.IsUnique);
		Assert.Null(index.GetFilter());
		Assert.Equal(columns, index.Properties.Select(p => p.Name));
	}

	[Fact]
	public void Check_in_and_session_pair_is_an_alternate_key()
	{
		var key = Type<PipWeeklyCheckIn>().GetKeys().Single(k => k.GetName() == "UQ_WeeklyCheckInLogs_CheckIn_Session");
		Assert.False(key.IsPrimaryKey());
		Assert.Equal(["WeeklyCheckInId", "SessionId"], key.Properties.Select(p => p.Name));
	}

	[Theory]
	[InlineData(typeof(PipSession), "FK_Sessions_Statuses", typeof(PipStatus), new[] { "StatusId" })]
	[InlineData(typeof(PipIssue), "FK_Issues_Sessions", typeof(PipSession), new[] { "SessionId" })]
	[InlineData(typeof(PipSignature), "FK_Signatures_Sessions", typeof(PipSession), new[] { "SessionId" })]
	[InlineData(typeof(PipWeeklyCheckIn), "FK_WeeklyCheckInLogs_Sessions", typeof(PipSession), new[] { "SessionId" })]
	[InlineData(typeof(PipCheckInSignature), "FK_WeeklyCheckInSignatures_WeeklyCheckInLogs", typeof(PipWeeklyCheckIn), new[] { "WeeklyCheckInId" })]
	[InlineData(typeof(PipObjectiveRecord), "FK_ReviewObjectiveRecords_Sessions", typeof(PipSession), new[] { "SessionId" })]
	[InlineData(typeof(PipObjectiveRecord), "FK_ReviewObjectiveRecords_ReviewObjectives", typeof(PipReviewObjective), new[] { "ObjectiveId" })]
	public void Foreign_keys_have_the_script_names_and_targets(Type entity, string name, Type principal, string[] columns)
	{
		var fk = Model().FindEntityType(entity)!.GetForeignKeys().Single(f => f.GetConstraintName() == name);
		Assert.Equal(principal, fk.PrincipalEntityType.ClrType);
		Assert.Equal(columns, fk.Properties.Select(p => p.Name));
	}

	[Fact]
	public void Objective_record_composite_foreign_key_targets_check_in_and_session_together()
	{
		var fk = Type<PipObjectiveRecord>().GetForeignKeys()
			.Single(f => f.GetConstraintName() == "FK_ReviewObjectiveRecords_WeeklyCheckInLogs");
		Assert.Equal(typeof(PipWeeklyCheckIn), fk.PrincipalEntityType.ClrType);
		Assert.Equal(["WeeklyCheckInId", "SessionId"], fk.Properties.Select(p => p.Name));
		Assert.Equal(["WeeklyCheckInId", "SessionId"], fk.PrincipalKey.Properties.Select(p => p.Name));
		Assert.Equal("UQ_WeeklyCheckInLogs_CheckIn_Session", fk.PrincipalKey.GetName());
	}
}
