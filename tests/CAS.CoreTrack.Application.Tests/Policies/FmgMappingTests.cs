using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Fmg;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Application.Tests.FmgMapping;

/// <summary>
/// The fmg mapping as the model sees it (no database): tables, schemas, column names, CHAR(64) checksum, the
/// BIGINT activity key, computed ScopeLevel, check constraints, unique indexes with their filters and the foreign
/// keys, including the self-referencing parent folder.
/// </summary>
public class FmgMappingTests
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
	[InlineData(typeof(FileManagerAllowedFileType), "AllowedFileTypes")]
	[InlineData(typeof(FileManagerFolder), "Folders")]
	[InlineData(typeof(FileManagerFile), "Files")]
	[InlineData(typeof(FileManagerFolderPermission), "FolderPermissions")]
	[InlineData(typeof(FileManagerActivity), "ActivityLog")]
	public void Every_table_is_named_with_its_schema(Type entity, string table)
	{
		var type = Model().FindEntityType(entity)!;
		Assert.Equal(table, type.GetTableName());
		Assert.Equal("fmg", type.GetSchema());
	}

	[Fact]
	public void Every_property_names_its_column()
	{
		foreach (var type in Model().GetEntityTypes().Where(t => t.GetSchema() == "fmg"))
			foreach (var property in type.GetProperties())
				Assert.Equal(property.Name, property.GetColumnName());
	}

	[Fact]
	public void Checksum_is_char_64_not_unicode_and_stored_name_is_required()
	{
		var type = Type<FileManagerFile>();
		var checksum = type.FindProperty(nameof(FileManagerFile.Checksum))!;
		Assert.Equal("char(64)", checksum.GetColumnType());
		Assert.False(checksum.IsUnicode());
		Assert.True(checksum.IsNullable);
		var stored = type.FindProperty(nameof(FileManagerFile.StoredFileName))!;
		Assert.False(stored.IsNullable);
		Assert.Equal(100, stored.GetMaxLength());
		Assert.Equal(255, type.FindProperty(nameof(FileManagerFile.FileName))!.GetMaxLength());
		Assert.Equal(500, type.FindProperty(nameof(FileManagerFile.StoragePath))!.GetMaxLength());
		Assert.Equal(typeof(long), type.FindProperty(nameof(FileManagerFile.SizeBytes))!.ClrType);
	}

	[Fact]
	public void Activity_key_is_bigint()
	{
		var key = Type<FileManagerActivity>().FindPrimaryKey()!;
		Assert.Equal("PK_ActivityLog", key.GetName());
		var property = Assert.Single(key.Properties);
		Assert.Equal(typeof(long), property.ClrType);
		Assert.Equal("bigint", property.GetColumnType());
	}

	[Fact]
	public void Activity_action_check_lists_the_actions_and_one_target_check_is_declared()
	{
		var checks = Type<FileManagerActivity>().GetCheckConstraints().ToDictionary(c => c.Name!, c => c.Sql);
		foreach (var action in new[] { "CREATE", "UPLOAD", "RENAME", "MOVE", "EDIT", "DELETE", "RESTORE", "PURGE", "VIEW", "DOWNLOAD", "PERMISSION_CHANGE" })
			Assert.Contains($"N'{action}'", checks["CK_ActivityLog_Action"]);
		Assert.Contains("CK_ActivityLog_OneTarget", checks.Keys);
	}

	[Fact]
	public void Other_check_constraints_are_declared()
	{
		Assert.Equal("[SizeBytes] >= (0)", Type<FileManagerFile>().GetCheckConstraints().Single(c => c.Name == "CK_Files_SizeBytes").Sql);
		Assert.Equal("[ParentFolderId] IS NULL OR [ParentFolderId] <> [FolderId]",
			Type<FileManagerFolder>().GetCheckConstraints().Single(c => c.Name == "CK_Folders_NotOwnParent").Sql);
		var types = Type<FileManagerAllowedFileType>().GetCheckConstraints().Select(c => c.Name).ToList();
		Assert.Contains("CK_AllowedFileTypes_Extension", types);
		Assert.Contains("CK_AllowedFileTypes_MaxSizeMb", types);
	}

	[Fact]
	public void Scope_level_is_a_persisted_computed_column_never_written()
	{
		var property = Type<FileManagerFolderPermission>().FindProperty(nameof(FileManagerFolderPermission.ScopeLevel))!;
		Assert.True(property.GetIsStored());
		Assert.Equal(ValueGenerated.OnAddOrUpdate, property.ValueGenerated);
		Assert.Equal(PropertySaveBehavior.Ignore, property.GetAfterSaveBehavior());
		Assert.Equal(PropertySaveBehavior.Ignore, property.GetBeforeSaveBehavior());
	}

	[Theory]
	[InlineData(typeof(FileManagerAllowedFileType), "UQ_AllowedFileTypes_Extension", new[] { "Extension" }, null)]
	[InlineData(typeof(FileManagerFile), "UQ_Files_StoredFileName", new[] { "StoredFileName" }, null)]
	[InlineData(typeof(FileManagerFile), "UX_Files_Folder_Name_Active", new[] { "FolderId", "FileName" }, "[IsDeleted] = 0")]
	[InlineData(typeof(FileManagerFolder), "UX_Folders_Parent_Name_Active", new[] { "ParentFolderId", "FolderName" }, "[IsDeleted] = 0")]
	[InlineData(typeof(FileManagerFolderPermission), "UQ_FolderPermissions_Folder_Scope", new[] { "FolderId", "DepartmentId", "TeamId", "EmployeeId" }, null)]
	public void Unique_indexes_are_declared_with_the_sql_filters(Type entity, string indexName, string[] columns, string? filter)
	{
		var index = Model().FindEntityType(entity)!.GetIndexes().Single(i => i.GetDatabaseName() == indexName);
		Assert.True(index.IsUnique);
		Assert.Equal(filter, index.GetFilter());
		Assert.Equal(columns, index.Properties.Select(p => p.Name));
	}

	[Theory]
	[InlineData(typeof(FileManagerFolder), "FK_Folders_ParentFolder", typeof(FileManagerFolder), "ParentFolderId")]
	[InlineData(typeof(FileManagerFile), "FK_Files_Folders", typeof(FileManagerFolder), "FolderId")]
	[InlineData(typeof(FileManagerFile), "FK_Files_AllowedFileTypes", typeof(FileManagerAllowedFileType), "FileTypeId")]
	[InlineData(typeof(FileManagerFolderPermission), "FK_FolderPermissions_Folders", typeof(FileManagerFolder), "FolderId")]
	[InlineData(typeof(FileManagerActivity), "FK_ActivityLog_Files", typeof(FileManagerFile), "FileId")]
	[InlineData(typeof(FileManagerActivity), "FK_ActivityLog_Folders", typeof(FileManagerFolder), "FolderId")]
	public void Foreign_keys_have_the_script_names_and_targets(Type entity, string name, Type principal, string column)
	{
		var fk = Model().FindEntityType(entity)!.GetForeignKeys().Single(f => f.GetConstraintName() == name);
		Assert.Equal(principal, fk.PrincipalEntityType.ClrType);
		Assert.Equal([column], fk.Properties.Select(p => p.Name));
	}

	[Fact]
	public void No_concurrency_tokens_in_fmg()
	{
		foreach (var type in Model().GetEntityTypes().Where(t => t.GetSchema() == "fmg"))
			Assert.DoesNotContain(type.GetProperties(), p => p.IsConcurrencyToken);
	}

	[Fact]
	public void Stamps_are_never_filled_by_the_database()
	{
		Assert.Equal(ValueGenerated.Never, Type<FileManagerFile>().FindProperty(nameof(FileManagerFile.UploadedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never, Type<FileManagerActivity>().FindProperty(nameof(FileManagerActivity.PerformedAt))!.ValueGenerated);
		Assert.Equal(ValueGenerated.Never, Type<FileManagerFolder>().FindProperty(nameof(FileManagerFolder.CreatedAt))!.ValueGenerated);
	}
}
