using CAS.CoreTrack.Domain.Entities.CurrentApplication.Tables.Cch;
using CAS.CoreTrack.Infrastructure.Persistence.DbContexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CAS.CoreTrack.Application.Tests.Coaching;

/// <summary>
/// The cch mapping as the model sees it (no database): tables, schemas, the concurrency tokens, required
/// CreatedBy, the Status CHECK text and the unique indexes the SQL scripts create.
/// </summary>
public class CchMappingTests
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
	[InlineData(typeof(CoachingCategory), "Categories")]
	[InlineData(typeof(CoachingItem), "Items")]
	[InlineData(typeof(CoachingCategoryItemMap), "CategoryItemMap")]
	[InlineData(typeof(CoachingDepartmentItemMap), "DepartmentItemMap")]
	[InlineData(typeof(CoachingSession), "Sessions")]
	[InlineData(typeof(CoachingItemRecord), "ItemRecords")]
	[InlineData(typeof(CoachingSignature), "Signatures")]
	[InlineData(typeof(CoachingAttachment), "Attachments")]
	[InlineData(typeof(CoachingTemplate), "Templates")]
	public void Every_table_is_named_with_its_schema(Type entity, string table)
	{
		var type = Model().FindEntityType(entity)!;
		Assert.Equal(table, type.GetTableName());
		Assert.Equal("cch", type.GetSchema());
	}

	[Fact]
	public void Session_status_and_isdeleted_are_concurrency_tokens()
	{
		var type = Type<CoachingSession>();
		Assert.True(type.FindProperty(nameof(CoachingSession.Status))!.IsConcurrencyToken);
		Assert.True(type.FindProperty(nameof(CoachingSession.IsDeleted))!.IsConcurrencyToken);
		Assert.True(type.FindProperty(nameof(CoachingSession.UpdatedAt))!.IsConcurrencyToken); // SEC L1 / M4
	}

	[Fact]
	public void Session_status_check_lists_the_two_record_statuses()
	{
		var check = Type<CoachingSession>().GetCheckConstraints().Single(c => c.Name == "CK_Sessions_Status");
		Assert.Equal("[Status] = N'Completed' OR [Status] = N'Pending'", check.Sql);
	}

	[Fact]
	public void Session_and_attachment_createdby_are_required()
	{
		Assert.False(Type<CoachingSession>().FindProperty(nameof(CoachingSession.CreatedBy))!.IsNullable);
		Assert.False(Type<CoachingAttachment>().FindProperty(nameof(CoachingAttachment.CreatedBy))!.IsNullable);
	}

	[Fact]
	public void Session_createdat_has_no_time_default_applied_by_the_database()
	{
		var property = Type<CoachingSession>().FindProperty(nameof(CoachingSession.CreatedAt))!;
		Assert.Equal(ValueGenerated.Never, property.ValueGenerated);
	}

	[Fact]
	public void Session_columns_are_named_explicitly()
	{
		var type = Type<CoachingSession>();
		foreach (var name in new[] { "CoachingId", "EmployeeId", "DepartmentId", "DepartmentName", "PerfConcerns",
			"SupervisorNotes", "EmployeeResponse", "EmployeeCommitment", "AttachmentFileName", "Status", "IsDeleted",
			"CreatedBy", "CreatedAt", "UpdatedBy", "UpdatedAt" })
			Assert.Equal(name, type.FindProperty(name)!.GetColumnName());
	}

	[Fact]
	public void BR_SIG_006_Signatures_are_unique_per_log_and_role()
	{
		var index = Type<CoachingSignature>().GetIndexes()
			.Single(i => i.GetDatabaseName() == "UX_Signatures_CoachingId_Role");
		Assert.True(index.IsUnique);
		Assert.Null(index.GetFilter());
		Assert.Equal(["CoachingId", "Role"], index.Properties.Select(p => p.Name));
	}

	[Fact]
	public void Item_records_are_unique_per_log_category_and_item()
	{
		var index = Type<CoachingItemRecord>().GetIndexes()
			.Single(i => i.GetDatabaseName() == "UQ_ItemRecords_Session_Category_Item");
		Assert.True(index.IsUnique);
		Assert.Equal(["CoachingId", "CoachingCategoryId", "CoachingItemId"], index.Properties.Select(p => p.Name));
	}

	[Fact]
	public void Attachment_stored_file_name_is_unique_and_size_is_checked()
	{
		var type = Type<CoachingAttachment>();
		var index = type.GetIndexes().Single(i => i.GetDatabaseName() == "UQ_Attachments_StoredFileName");
		Assert.True(index.IsUnique);
		Assert.Equal("[SizeBytes] >= 0", type.GetCheckConstraints().Single(c => c.Name == "CK_Attachments_SizeBytes").Sql);
		Assert.Equal(255, type.FindProperty(nameof(CoachingAttachment.FileName))!.GetMaxLength());
		Assert.Equal(100, type.FindProperty(nameof(CoachingAttachment.StoredFileName))!.GetMaxLength());
	}

	[Theory]
	[InlineData(typeof(CoachingCategory), "UQ_Categories_CategoryCode")]
	[InlineData(typeof(CoachingItem), "UQ_Items_ItemCode")]
	[InlineData(typeof(CoachingCategoryItemMap), "UQ_CategoryItemMap_Category_Item")]
	[InlineData(typeof(CoachingDepartmentItemMap), "UQ_DepartmentItemMap_Department_Item")]
	public void Lookup_and_map_uniqueness_is_declared(Type entity, string indexName)
	{
		var index = Model().FindEntityType(entity)!.GetIndexes().Single(i => i.GetDatabaseName() == indexName);
		Assert.True(index.IsUnique);
		Assert.Null(index.GetFilter());
	}
}
