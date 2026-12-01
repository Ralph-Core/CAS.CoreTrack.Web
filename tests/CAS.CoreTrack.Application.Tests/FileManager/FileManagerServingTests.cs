using CAS.CoreTrack.Application.Features.FileManager;
using static CAS.CoreTrack.Application.Tests.FileManager.FileManagerDb;

namespace CAS.CoreTrack.Application.Tests.FileManager;

/// <summary>BR-FMG-004 / ruling R15 (review focus 3): the inline decision, as a pure function and through the view service.</summary>
public sealed class FileManagerServingTests : IDisposable
{
	private readonly FileManagerDb _fmg = new();

	public void Dispose() => _fmg.Dispose();

	/// <summary>A file row the upload would never accept (svg, html, ...): inserted directly, as an import might, with its disk file.</summary>
	private int SeedFile(string extension, bool allowInline, byte[] content)
	{
		_fmg.Db.Exec($"INSERT OR IGNORE INTO fmg.AllowedFileTypes (Extension, ContentType, Category, AllowInlineView) VALUES " +
			$"('.{extension}', 'text/html', 'Web', {(allowInline ? 1 : 0)})");
		_fmg.Db.Exec($"UPDATE fmg.AllowedFileTypes SET AllowInlineView = {(allowInline ? 1 : 0)} WHERE Extension = '.{extension}'");
		var stored = $"{Guid.NewGuid():N}.{extension}";
		Directory.CreateDirectory(_fmg.PurposeFolder);
		File.WriteAllBytes(Path.Combine(_fmg.PurposeFolder, stored), content);
		_fmg.Db.Exec("INSERT INTO fmg.Files (FileName, FileTypeId, Extension, ContentType, SizeBytes, StoragePath, StoredFileName, " +
			$"UploadedBy, UploadedAt) SELECT 'item.{extension}', FileTypeId, '.{extension}', ContentType, {content.Length}, " +
			$"'file-manager', '{stored}', {Admin}, '2026-12-03 10:00:00' FROM fmg.AllowedFileTypes WHERE Extension = '.{extension}'");
		return (int)_fmg.Db.Scalar("SELECT MAX(FileId) FROM fmg.Files");
	}

	[Theory]
	[InlineData("svg")]
	[InlineData(".svg")]
	[InlineData("SVG")]
	public async Task BR_FMG_004_svg_never_inline(string extension)
	{
		Assert.False(FileManagerServing.IsInline(extension, allowInlineView: true));

		// Even a row that says inline: the view route answers an attachment.
		var file = SeedFile("svg", allowInline: true, "<svg onload=\"alert(1)\"/>"u8.ToArray());
		var view = await _fmg.Files(f => f.ViewAsync(file));
		await view.Content.DisposeAsync();
		Assert.False(view.Inline);
		Assert.Equal("item.svg", view.FileName);
	}

	[Theory]
	[InlineData("html")]
	[InlineData("htm")]
	[InlineData("js")]
	[InlineData("mjs")]
	[InlineData("css")]
	[InlineData("xml")]
	[InlineData("xhtml")]
	public async Task BR_FMG_004_WebContent_IsAlwaysAnAttachment_EvenIfTheRowSaysInline(string extension)
	{
		Assert.False(FileManagerServing.IsInline(extension, allowInlineView: true));
		var file = SeedFile(extension, allowInline: true, "<html></html>"u8.ToArray());
		var view = await _fmg.Files(f => f.ViewAsync(file));
		await view.Content.DisposeAsync();
		Assert.False(view.Inline);
	}

	[Theory]
	[InlineData("pdf", true, true)]
	[InlineData("pdf", false, false)]
	[InlineData("png", false, false)]
	[InlineData("png", true, true)]
	[InlineData("txt", true, true)]
	[InlineData("docx", true, false)] // not in the code allow-list
	[InlineData("csv", true, false)]
	public void BR_FMG_004_Inline_OnlyWhenTheRowAllows_AndTheCodeListHasIt(string extension, bool row, bool inline) =>
		Assert.Equal(inline, FileManagerServing.IsInline(extension, row));

	[Fact]
	public async Task BR_FMG_004_PdfInline_OnlyWhenItsRowAllows_AndDownloadIsAlwaysAnAttachment()
	{
		var file = await _fmg.UploadAsync("report.pdf");

		var view = await _fmg.Files(f => f.ViewAsync(file));
		await view.Content.DisposeAsync();
		Assert.True(view.Inline);
		Assert.Equal("application/pdf", view.ContentType);

		var download = await _fmg.Files(f => f.DownloadAsync(file));
		await download.Content.DisposeAsync();
		Assert.False(download.Inline);
		Assert.Equal("report.pdf", download.FileName);

		_fmg.Db.Exec("UPDATE fmg.AllowedFileTypes SET AllowInlineView = 0 WHERE Extension = '.pdf'");
		var after = await _fmg.Files(f => f.ViewAsync(file));
		await after.Content.DisposeAsync();
		Assert.False(after.Inline);
	}

	[Fact]
	public async Task BR_FMG_004_ContentType_IsTheStoredRows_AndTheNameIsCleaned()
	{
		var file = SeedFile("txt", allowInline: true, "hello"u8.ToArray());
		_fmg.Db.Exec($"UPDATE fmg.Files SET ContentType = 'text/plain', FileName = 'a‮txt.exe\".txt' WHERE FileId = {file}");

		var view = await _fmg.Files(f => f.ViewAsync(file));
		await view.Content.DisposeAsync();
		Assert.Equal("text/plain", view.ContentType);
		Assert.Equal("atxt.exe.txt", view.FileName);
	}
}
