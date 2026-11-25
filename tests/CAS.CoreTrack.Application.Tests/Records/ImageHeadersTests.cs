using CAS.CoreTrack.Application.Common.Images;

namespace CAS.CoreTrack.Application.Tests.Records;

public class ImageHeadersTests
{
	/// <summary>SOI, an APP0 segment, then a SOF marker with the given size (no scan data).</summary>
	private static byte[] Jpeg(byte sof, int width, int height) =>
	[
		0xFF, 0xD8,
		0xFF, 0xE0, 0x00, 0x10, .. "JFIF"u8, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
		0xFF, sof, 0x00, 0x11, 0x08,
		(byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
		0x03, 0x01, 0x22, 0x00, 0x02, 0x11, 0x01, 0x03, 0x11, 0x01,
	];

	[Fact]
	public void Png_size_is_read()
	{
		Assert.True(ImageHeaders.TryReadPngSize(TestPngs.Header(640, 480), out var w, out var h));
		Assert.Equal((640, 480), (w, h));
	}

	[Fact]
	public void Jpeg_baseline_size_is_read()
	{
		Assert.True(ImageHeaders.TryReadJpegSize(Jpeg(0xC0, 1200, 300), out var w, out var h));
		Assert.Equal((1200, 300), (w, h));
	}

	[Fact]
	public void Jpeg_progressive_size_is_read()
	{
		Assert.True(ImageHeaders.TryReadJpegSize(Jpeg(0xC2, 1200, 300), out var w, out var h));
		Assert.Equal((1200, 300), (w, h));
	}

	[Fact]
	public void Jpeg_bomb_header_is_read_without_decoding()
	{
		Assert.True(ImageHeaders.TryReadJpegSize(Jpeg(0xC0, 40000, 40000), out var w, out var h));
		Assert.Equal((40000, 40000), (w, h));
	}

	[Fact]
	public void Truncated_or_foreign_bytes_are_refused()
	{
		Assert.False(ImageHeaders.TryReadJpegSize([], out _, out _));
		Assert.False(ImageHeaders.TryReadJpegSize([0xFF, 0xD8], out _, out _));
		Assert.False(ImageHeaders.TryReadJpegSize(TestPngs.Header(10, 10), out _, out _));
		// APP0 declares 0x0100 bytes but the data ends right after.
		Assert.False(ImageHeaders.TryReadJpegSize([0xFF, 0xD8, 0xFF, 0xE0, 0x01, 0x00, 0x00, 0x00], out _, out _));
	}

	[Fact]
	public void Data_url_png_and_jpeg_are_parsed()
	{
		Assert.True(ImageHeaders.TryParseDataUrl(TestPngs.DataUrl, out var mime, out var bytes));
		Assert.Equal("image/png", mime);
		Assert.True(ImageHeaders.TryReadPngSize(bytes, out var w, out _));
		Assert.Equal(1, w);

		var jpeg = Jpeg(0xC0, 20, 10);
		Assert.True(ImageHeaders.TryParseDataUrl("data:image/jpeg;base64," + Convert.ToBase64String(jpeg), out mime, out bytes));
		Assert.Equal("image/jpeg", mime);
		Assert.Equal(jpeg, bytes);
	}

	[Theory]
	[InlineData("data:image/gif;base64,R0lG")]
	[InlineData("data:image/svg+xml;base64,PHN2Zz4=")]
	[InlineData("data:image/webp;base64,UklG")]
	[InlineData("data:image/png;base64,***")]
	[InlineData("DATA:image/png;base64,iVBORw0=")]
	[InlineData(null)]
	public void Data_url_gif_svg_webp_and_bad_base64_are_refused(string? value)
	{
		Assert.False(ImageHeaders.TryParseDataUrl(value, out _, out var bytes));
		Assert.Empty(bytes);
	}
}
