using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Pol;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Application.Tests.PolMapping;

/// <summary>
/// The pol mapping as the model sees it (no database): tables, schemas, column names, lengths, the computed
/// ScopeLevel, the unique indexes (with their filters), the foreign keys and the explicit-SignedAt rule.
/// </summary>
public class PolMappingTests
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
	[InlineData(typeof(PolicyManagementRole), "ManagementRoles")]
	[InlineData(typeof(PolicyDocument), "Documents")]
	[InlineData(typeof(PolicyDocumentRoleMap), "DocumentManagementRoleMap")]
	[InlineData(typeof(PolicyDocumentPermission), "DocumentPermissions")]
	[InlineData(typeof(PolicyAcknowledgment), "Acknowledgments")]
	[InlineData(typeof(PolicyManagementSignature), "ManagementSignatures")]
	[InlineData(typeof(PolicyEmployeeAdminSignature), "EmployeeAdminSignatures")]
	public void Every_table_is_named_with_its_schema(Type entity, string table)
	{
		var type = Model().FindEntityType(entity)!;
		Assert.Equal(table, type.GetTableName());
		Assert.Equal("pol", type.GetSchema());
	}

	[Fact]
	public void Every_property_names_its_column()
	{
		foreach (var type in Model().GetEntityTypes().Where(t => t.GetSchema() == "pol"))
			foreach (var property in type.GetProperties())
				Assert.Equal(property.Name, property.GetColumnName());
	}

	[Fact]
	public void Document_columns_lengths_and_stored_file_name()
	{
		var type = Type<PolicyDocument>();
		Assert.Equal(550, type.FindProperty(nameof(PolicyDocument.DocumentName))!.GetMaxLength());
		Assert.False(type.FindProperty(nameof(PolicyDocument.DocumentName))!.IsNullable);
		Assert.Equal(500, type.FindProperty(nameof(PolicyDocument.FileName))!.GetMaxLength());
		var stored = type.FindProperty(nameof(PolicyDocument.StoredFileName))!;
		Assert.Equal(100, stored.GetMaxLength());
		Assert.True(stored.IsNullable);
		Assert.False(type.FindProperty(nameof(PolicyDocument.CreatedBy))!.IsNullable);
	}

	[Fact]
	public void Document_has_no_concurrency_token()
	{
		Assert.DoesNotContain(Type<PolicyDocument>().GetProperties(), p => p.IsConcurrencyToken);
	}

	[Fact]
	public void Document_stored_file_name_is_unique_where_not_null()
	{
		var index = Type<PolicyDocument>().GetIndexes().Single(i => i.GetDatabaseName() == "UX_Documents_StoredFileName");
		Assert.True(index.IsUnique);
		Assert.Equal("[StoredFileName] IS NOT NULL", index.GetFilter());
		Assert.Equal(["StoredFileName"], index.Properties.Select(p => p.Name));
	}

	[Fact]
	public void Management_role_lengths()
	{
		var type = Type<PolicyManagementRole>();
		Assert.Equal(100, type.FindProperty(nameof(PolicyManagementRole.RoleCode))!.GetMaxLength());
		Assert.Equal(300, type.FindProperty(nameof(PolicyManagementRole.RoleLabel))!.GetMaxLength());
		Assert.Equal(150, type.FindProperty(nameof(PolicyManagementRole.TemplatePlaceholder))!.GetMaxLength());
	}

	[Fact]
	public void Scope_level_is_a_persisted_computed_column_never_written()
	{
		var property = Type<PolicyDocumentPermission>().FindProperty(nameof(PolicyDocumentPermission.ScopeLevel))!;
		Assert.True(property.GetIsStored());
		Assert.Contains("N'EMPLOYEE'", property.GetComputedColumnSql());
		Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
		Assert.Equal(PropertySaveBehavior.Ignore, property.GetAfterSaveBehavior());
		Assert.Equal(PropertySaveBehavior.Ignore, property.GetBeforeSaveBehavior());
	}

	[Theory]
	[InlineData(typeof(PolicyAcknowledgment), "UQ_Acknowledgments_Document_Employee", new[] { "DocumentId", "EmployeeId" }, null)]
	[InlineData(typeof(PolicyDocumentRoleMap), "UQ_DocumentManagementRoleMap_Document_Role", new[] { "DocumentId", "ManagementRoleId" }, null)]
	[InlineData(typeof(PolicyDocumentPermission), "UQ_DocumentPermissions_Document_Scope", new[] { "DocumentId", "DepartmentId", "TeamId", "EmployeeId" }, null)]
	[InlineData(typeof(PolicyManagementRole), "UQ_ManagementRoles_RoleCode", new[] { "RoleCode" }, null)]
	[InlineData(typeof(PolicyManagementRole), "UQ_ManagementRoles_TemplatePlaceholder", new[] { "TemplatePlaceholder" }, null)]
	[InlineData(typeof(PolicyManagementSignature), "UX_ManagementSignatures_Document_Role_Active", new[] { "DocumentId", "ManagementRoleId" }, "[IsDeleted] = 0")]
	[InlineData(typeof(PolicyEmployeeAdminSignature), "UX_EmployeeAdminSignatures_Document_Employee_Active", new[] { "DocumentId", "EmployeeId" }, "[IsDeleted] = 0")]
	public void BR_POL_005_Unique_indexes_are_declared_with_the_sql_filters(
		Type entity, string indexName, string[] columns, string? filter)
	{
		var index = Model().FindEntityType(entity)!.GetIndexes().Single(i => i.GetDatabaseName() == indexName);
		Assert.True(index.IsUnique);
		Assert.Equal(filter, index.GetFilter());
		Assert.Equal(columns, index.Properties.Select(p => p.Name));
	}

	[Theory]
	[InlineData(typeof(PolicyDocumentRoleMap), "FK_DocumentManagementRoleMap_Documents", typeof(PolicyDocument), "DocumentId")]
	[InlineData(typeof(PolicyDocumentRoleMap), "FK_DocumentManagementRoleMap_ManagementRoles", typeof(PolicyManagementRole), "ManagementRoleId")]
	[InlineData(typeof(PolicyDocumentPermission), "FK_DocumentPermissions_Documents", typeof(PolicyDocument), "DocumentId")]
	[InlineData(typeof(PolicyAcknowledgment), "FK_Acknowledgments_Documents", typeof(PolicyDocument), "DocumentId")]
	[InlineData(typeof(PolicyManagementSignature), "FK_ManagementSignatures_Documents", typeof(PolicyDocument), "DocumentId")]
	[InlineData(typeof(PolicyManagementSignature), "FK_ManagementSignatures_ManagementRoles", typeof(PolicyManagementRole), "ManagementRoleId")]
	[InlineData(typeof(PolicyEmployeeAdminSignature), "FK_EmployeeAdminSignatures_Documents", typeof(PolicyDocument), "DocumentId")]
	public void Foreign_keys_have_the_script_names_and_targets(Type entity, string name, Type principal, string column)
	{
		var fk = Model().FindEntityType(entity)!.GetForeignKeys().Single(f => f.GetConstraintName() == name);
		Assert.Equal(principal, fk.PrincipalEntityType.ClrType);
		Assert.Equal([column], fk.Properties.Select(p => p.Name));
	}

	[Fact]
	public void No_foreign_key_to_employee_data()
	{
		// Employee, department and team ids are HRIS ids: no FK until the cross-schema pass.
		foreach (var type in Model().GetEntityTypes().Where(t => t.GetSchema() == "pol"))
			Assert.All(type.GetForeignKeys(), fk => Assert.Equal("pol", fk.PrincipalEntityType.GetSchema()));
	}

	[Fact]
	public void Signed_at_and_created_at_are_never_filled_by_the_database()
	{
		Assert.Equal(ValueGenerated.Never, Type<PolicyAcknowledgment>().FindProperty(nameof(PolicyAcknowledgment.SignedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never, Type<PolicyManagementSignature>().FindProperty(nameof(PolicyManagementSignature.SignedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never, Type<PolicyEmployeeAdminSignature>().FindProperty(nameof(PolicyEmployeeAdminSignature.SignedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never, Type<PolicyDocument>().FindProperty(nameof(PolicyDocument.CreatedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never, Type<PolicyDocumentPermission>().FindProperty(nameof(PolicyDocumentPermission.CreatedAt))!.ValueGenerated);
	}

	[Fact]
	public void Signature_columns_are_required_nvarchar_max()
	{
		foreach (var (type, name) in new[]
		{
			(Type<PolicyAcknowledgment>(), nameof(PolicyAcknowledgment.EmployeeSignature)),
			(Type<PolicyManagementSignature>(), nameof(PolicyManagementSignature.Signature)),
			(Type<PolicyEmployeeAdminSignature>(), nameof(PolicyEmployeeAdminSignature.Signature)),
		})
		{
			var property = type.FindProperty(name)!;
			Assert.False(property.IsNullable);
			Assert.Equal("nvarchar(max)", property.GetColumnType());
		}
	}

	[Fact]
	public void Signer_name_is_a_300_char_snapshot()
	{
		Assert.Equal(300, Type<PolicyManagementSignature>().FindProperty(nameof(PolicyManagementSignature.SignedByName))!.GetMaxLength());
		Assert.False(Type<PolicyManagementSignature>().FindProperty(nameof(PolicyManagementSignature.SignedByUserId))!.IsNullable);
		Assert.True(Type<PolicyManagementSignature>().FindProperty(nameof(PolicyManagementSignature.SignedByEmployeeId))!.IsNullable);
	}
}
