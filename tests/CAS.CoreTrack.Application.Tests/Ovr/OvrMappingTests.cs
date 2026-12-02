using CAS.CoreTrack.Domain.Common;
using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Ovr;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Application.Tests.OvrMapping;

/// <summary>
/// The ovr mapping as the model sees it (no database): tables, schemas, explicit column names, Status and Role
/// CHECKs, unique constraints, the alternate key and the foreign keys (including the two composite ones) that
/// references/database/Current/ovr_tables.sql creates.
/// </summary>
public class OvrMappingTests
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
	[InlineData(typeof(OvrViolationType), "ViolationTypes")]
	[InlineData(typeof(OvrOffenseLevel), "OffenseLevels")]
	[InlineData(typeof(OvrViolationOffenseLevelMap), "ViolationOffenseLevelMap")]
	[InlineData(typeof(OvrOffenseItem), "OffenseItems")]
	[InlineData(typeof(OvrSanctionType), "SanctionTypes")]
	[InlineData(typeof(OvrViolationOffenseLevelSanctionMap), "ViolationOffenseLevelSanctionMap")]
	[InlineData(typeof(OvrTemplate), "Templates")]
	[InlineData(typeof(OvrViolationReport), "ViolationReports")]
	[InlineData(typeof(OvrViolationRecord), "ViolationRecords")]
	[InlineData(typeof(OvrOffenseRecord), "OffenseRecords")]
	[InlineData(typeof(OvrSanctionRecord), "SanctionRecords")]
	[InlineData(typeof(OvrSignature), "Signatures")]
	public void Every_table_is_named_with_its_schema(Type entity, string table)
	{
		var type = Model().FindEntityType(entity)!;
		Assert.Equal(table, type.GetTableName());
		Assert.Equal("ovr", type.GetSchema());
	}

	[Theory]
	[InlineData(typeof(OvrViolationType), "ViolationTypeId")]
	[InlineData(typeof(OvrOffenseLevel), "OffenseLevelId")]
	[InlineData(typeof(OvrViolationOffenseLevelMap), "MapId")]
	[InlineData(typeof(OvrOffenseItem), "OffenseItemId")]
	[InlineData(typeof(OvrSanctionType), "SanctionTypeId")]
	[InlineData(typeof(OvrViolationOffenseLevelSanctionMap), "MapId")]
	[InlineData(typeof(OvrTemplate), "TemplateId")]
	[InlineData(typeof(OvrViolationReport), "ReportId")]
	[InlineData(typeof(OvrViolationRecord), "ViolationRecordId")]
	[InlineData(typeof(OvrOffenseRecord), "OffenseRecordId")]
	[InlineData(typeof(OvrSanctionRecord), "SanctionRecordId")]
	[InlineData(typeof(OvrSignature), "SignatureId")]
	public void Keys_are_the_named_identity_columns(Type entity, string key)
	{
		var pk = Model().FindEntityType(entity)!.FindPrimaryKey()!;
		Assert.Equal([key], pk.Properties.Select(p => p.GetColumnName()));
	}

	[Fact]
	public void Every_property_column_name_equals_the_property_name()
	{
		foreach (var type in Model().GetEntityTypes().Where(t => t.GetSchema() == "ovr"))
			foreach (var property in type.GetProperties())
				Assert.Equal(property.Name, property.GetColumnName());
	}

	[Fact]
	public void Report_status_is_required_50_chars_with_the_two_value_check()
	{
		var type = Type<OvrViolationReport>();
		var status = type.FindProperty(nameof(OvrViolationReport.Status))!;
		Assert.False(status.IsNullable);
		Assert.Equal(50, status.GetMaxLength());
		Assert.Equal("[Status] = N'Completed' OR [Status] = N'Pending'",
			type.GetCheckConstraints().Single(c => c.Name == "CK_ViolationReports_Status").Sql);
	}

	[Fact]
	public void Signature_role_check_lists_the_two_roles_and_signed_at_is_never_database_filled()
	{
		var type = Type<OvrSignature>();
		Assert.Equal("[Role] = N'Employee' OR [Role] = N'Supervisor'",
			type.GetCheckConstraints().Single(c => c.Name == "CK_Signatures_Role").Sql);
		Assert.Equal(ValueGenerated.Never, type.FindProperty(nameof(OvrSignature.SignedAt))!.ValueGenerated);
	}

	[Fact]
	public void Report_createdby_is_required_and_createdat_has_no_database_default_applied()
	{
		var type = Type<OvrViolationReport>();
		Assert.False(type.FindProperty(nameof(OvrViolationReport.CreatedBy))!.IsNullable);
		Assert.Equal(ValueGenerated.Never, type.FindProperty(nameof(OvrViolationReport.CreatedAt))!.ValueGenerated);
		Assert.False(Type<OvrViolationRecord>().FindProperty(nameof(OvrViolationRecord.CreatedBy))!.IsNullable);
	}

	[Fact]
	public void Audited_tables_implement_IAuditableRecord_and_the_others_do_not()
	{
		foreach (var entity in new[] { typeof(OvrViolationReport), typeof(OvrViolationType), typeof(OvrOffenseLevel),
			typeof(OvrOffenseItem), typeof(OvrSanctionType) })
			Assert.True(typeof(IAuditableRecord).IsAssignableFrom(entity), entity.Name);
		foreach (var entity in new[] { typeof(OvrViolationRecord), typeof(OvrOffenseRecord), typeof(OvrSanctionRecord),
			typeof(OvrSignature), typeof(OvrTemplate) })
			Assert.False(typeof(IAuditableRecord).IsAssignableFrom(entity), entity.Name);
	}

	[Fact]
	public void Snapshot_columns_exist_on_the_records()
	{
		Assert.Equal(300, Type<OvrViolationRecord>().FindProperty(nameof(OvrViolationRecord.ViolationName))!.GetMaxLength());
		var offense = Type<OvrOffenseRecord>();
		Assert.Equal(300, offense.FindProperty(nameof(OvrOffenseRecord.OffenseName))!.GetMaxLength());
		Assert.True(offense.FindProperty(nameof(OvrOffenseRecord.OffenseLevelId))!.IsNullable);
		Assert.Equal(300, offense.FindProperty(nameof(OvrOffenseRecord.OffenseLevelName))!.GetMaxLength());
		Assert.Equal(300, Type<OvrSanctionRecord>().FindProperty(nameof(OvrSanctionRecord.SanctionName))!.GetMaxLength());
	}

	[Theory]
	[InlineData(typeof(OvrViolationType), "UQ_ViolationTypes_ViolationTypeCode", new[] { "ViolationTypeCode" })]
	[InlineData(typeof(OvrOffenseLevel), "UQ_OffenseLevels_OffenseLevelCode", new[] { "OffenseLevelCode" })]
	[InlineData(typeof(OvrSanctionType), "UQ_SanctionTypes_SanctionCode", new[] { "SanctionCode" })]
	[InlineData(typeof(OvrOffenseItem), "UQ_OffenseItems_Violation_Level_Code", new[] { "ViolationTypeId", "OffenseLevelId", "OffenseCode" })]
	[InlineData(typeof(OvrViolationOffenseLevelSanctionMap), "UQ_ViolationOffenseLevelSanctionMap_Violation_Level_Sanction", new[] { "ViolationTypeId", "OffenseLevelId", "SanctionTypeId" })]
	[InlineData(typeof(OvrViolationRecord), "UQ_ViolationRecords_Report_Violation", new[] { "ReportId", "ViolationTypeId" })]
	[InlineData(typeof(OvrOffenseRecord), "UQ_OffenseRecords_Report_OffenseItem", new[] { "ReportId", "OffenseItemId" })]
	[InlineData(typeof(OvrSanctionRecord), "UQ_SanctionRecords_Report_Sanction", new[] { "ReportId", "SanctionTypeId" })]
	[InlineData(typeof(OvrSignature), "UQ_Signatures_Report_Role", new[] { "ReportId", "Role" })]
	public void Unique_constraints_are_declared_and_not_filtered(Type entity, string indexName, string[] columns)
	{
		var index = Model().FindEntityType(entity)!.GetIndexes().Single(i => i.GetDatabaseName() == indexName);
		Assert.True(index.IsUnique);
		Assert.Null(index.GetFilter());
		Assert.Equal(columns, index.Properties.Select(p => p.Name));
	}

	[Fact]
	public void Violation_and_level_pair_is_an_alternate_key()
	{
		var key = Type<OvrViolationOffenseLevelMap>().GetKeys()
			.Single(k => k.GetName() == "UQ_ViolationOffenseLevelMap_Violation_Level");
		Assert.False(key.IsPrimaryKey());
		Assert.Equal(["ViolationTypeId", "OffenseLevelId"], key.Properties.Select(p => p.Name));
	}

	[Theory]
	[InlineData(typeof(OvrViolationOffenseLevelMap), "FK_ViolationOffenseLevelMap_ViolationTypes", typeof(OvrViolationType), new[] { "ViolationTypeId" })]
	[InlineData(typeof(OvrViolationOffenseLevelMap), "FK_ViolationOffenseLevelMap_OffenseLevels", typeof(OvrOffenseLevel), new[] { "OffenseLevelId" })]
	[InlineData(typeof(OvrOffenseItem), "FK_OffenseItems_ViolationTypes", typeof(OvrViolationType), new[] { "ViolationTypeId" })]
	[InlineData(typeof(OvrOffenseItem), "FK_OffenseItems_OffenseLevels", typeof(OvrOffenseLevel), new[] { "OffenseLevelId" })]
	[InlineData(typeof(OvrViolationOffenseLevelSanctionMap), "FK_ViolationOffenseLevelSanctionMap_SanctionTypes", typeof(OvrSanctionType), new[] { "SanctionTypeId" })]
	[InlineData(typeof(OvrViolationRecord), "FK_ViolationRecords_ViolationReports", typeof(OvrViolationReport), new[] { "ReportId" })]
	[InlineData(typeof(OvrViolationRecord), "FK_ViolationRecords_ViolationTypes", typeof(OvrViolationType), new[] { "ViolationTypeId" })]
	[InlineData(typeof(OvrOffenseRecord), "FK_OffenseRecords_ViolationReports", typeof(OvrViolationReport), new[] { "ReportId" })]
	[InlineData(typeof(OvrOffenseRecord), "FK_OffenseRecords_OffenseItems", typeof(OvrOffenseItem), new[] { "OffenseItemId" })]
	[InlineData(typeof(OvrOffenseRecord), "FK_OffenseRecords_OffenseLevels", typeof(OvrOffenseLevel), new[] { "OffenseLevelId" })]
	[InlineData(typeof(OvrSanctionRecord), "FK_SanctionRecords_ViolationReports", typeof(OvrViolationReport), new[] { "ReportId" })]
	[InlineData(typeof(OvrSanctionRecord), "FK_SanctionRecords_SanctionTypes", typeof(OvrSanctionType), new[] { "SanctionTypeId" })]
	[InlineData(typeof(OvrSignature), "FK_Signatures_ViolationReports", typeof(OvrViolationReport), new[] { "ReportId" })]
	public void Foreign_keys_have_the_script_names_and_targets(Type entity, string name, Type principal, string[] columns)
	{
		var fk = Model().FindEntityType(entity)!.GetForeignKeys().Single(f => f.GetConstraintName() == name);
		Assert.Equal(principal, fk.PrincipalEntityType.ClrType);
		Assert.Equal(columns, fk.Properties.Select(p => p.Name));
	}

	[Theory]
	[InlineData(typeof(OvrOffenseItem), "FK_OffenseItems_ViolationOffenseLevelMap")]
	[InlineData(typeof(OvrViolationOffenseLevelSanctionMap), "FK_ViolationOffenseLevelSanctionMap_ViolationOffenseLevelMap")]
	public void Cascade_composite_foreign_keys_target_the_map_pair(Type entity, string name)
	{
		var fk = Model().FindEntityType(entity)!.GetForeignKeys().Single(f => f.GetConstraintName() == name);
		Assert.Equal(typeof(OvrViolationOffenseLevelMap), fk.PrincipalEntityType.ClrType);
		Assert.Equal(["ViolationTypeId", "OffenseLevelId"], fk.Properties.Select(p => p.Name));
		Assert.Equal(["ViolationTypeId", "OffenseLevelId"], fk.PrincipalKey.Properties.Select(p => p.Name));
		Assert.Equal("UQ_ViolationOffenseLevelMap_Violation_Level", fk.PrincipalKey.GetName());
	}
}
