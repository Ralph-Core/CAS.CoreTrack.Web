using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace CAS.CoreTrack.Application.Tests.Records;

/// <summary>
/// Signature images for tests (D5, SEC H1). <see cref="DataUrl"/> is a real 1x1 PNG; the others are built
/// byte by byte so a test can name exactly what it sends: a header of any size, a decompression bomb, or
/// another format behind the PNG data-URL prefix.
/// </summary>
public static class TestPngs
{
	public const string Prefix = "data:image/png;base64,";

	/// <summary>A real 1x1 PNG (signature, IHDR, IDAT, IEND), the D5 data-URL form.</summary>
	public const string DataUrl =
		Prefix + "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

	private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	public static string ToDataUrl(byte[] bytes) => Prefix + Convert.ToBase64String(bytes);

	/// <summary>A PNG that claims <paramref name="width"/> x <paramref name="height"/> (8-bit RGBA) with no pixel data.</summary>
	public static byte[] Header(int width, int height) =>
		[.. Signature, .. Ihdr(width, height, bitDepth: 8, colorType: 6), .. Chunk("IEND", [])];

	/// <summary>
	/// SEC H1: a VALID 40000 x 40000 1-bit grayscale PNG whose IDAT is 200 MB of zero rows deflated to a few
	/// hundred KB, so it fits the length cap; decoding it would allocate gigabytes. Built once.
	/// </summary>
	public static string Bomb => LazyBomb.Value;

	private static readonly Lazy<string> LazyBomb = new(() =>
	{
		const int size = 40_000;
		var row = new byte[1 + size / 8]; // filter byte 0, then 5,000 bytes of 1-bit pixels
		using var idat = new MemoryStream();
		using (var zlib = new ZLibStream(idat, CompressionLevel.Optimal, leaveOpen: true))
			for (var y = 0; y < size; y++)
				zlib.Write(row);

		return ToDataUrl([.. Signature, .. Ihdr(size, size, bitDepth: 1, colorType: 0), .. Chunk("IDAT", idat.ToArray()), .. Chunk("IEND", [])]);
	});

	/// <summary>
	/// SEC H1 (Plan 05): a VALID <paramref name="width"/> x <paramref name="height"/> 8-bit RGB PNG of one colour. Its
	/// rows deflate to almost nothing, so a 2000 x 4000 image (8,000,000 pixels, the largest a rich field accepts) is a
	/// few tens of KB and fits the 1 MB cap, but decodes to the full size.
	/// </summary>
	public static string SingleColour(int width, int height)
	{
		var row = new byte[1 + 3 * width]; // filter byte 0, then RGB
		for (var x = 0; x < width; x++) (row[1 + 3 * x], row[2 + 3 * x], row[3 + 3 * x]) = (0x3B, 0x82, 0xF6);
		using var idat = new MemoryStream();
		using (var zlib = new ZLibStream(idat, CompressionLevel.Optimal, leaveOpen: true))
			for (var y = 0; y < height; y++)
				zlib.Write(row);

		return ToDataUrl([.. Signature, .. Ihdr(width, height, bitDepth: 8, colorType: 2), .. Chunk("IDAT", idat.ToArray()), .. Chunk("IEND", [])]);
	}

	/// <summary>A JPEG (SOI + JFIF APP0) behind the PNG prefix.</summary>
	public static string JpegBehindPngPrefix =>
		ToDataUrl([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, .. "JFIF"u8, 0x00, 0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00,
			0xFF, 0xD9, .. new byte[16]]);

	/// <summary>A WebP (RIFF ... WEBP VP8) behind the PNG prefix.</summary>
	public static string WebpBehindPngPrefix =>
		ToDataUrl([.. "RIFF"u8, 0x24, 0x00, 0x00, 0x00, .. "WEBPVP8 "u8, 0x18, 0x00, 0x00, 0x00, .. new byte[24]]);

	/// <summary>The PNG signature followed by a chunk other than IHDR.</summary>
	public static string SignatureWithoutIhdr =>
		ToDataUrl([.. Signature, .. Chunk("tEXt", "Comment\0x"u8.ToArray()), .. Ihdr(1, 1, 8, 6)]);

	private static byte[] Ihdr(int width, int height, byte bitDepth, byte colorType)
	{
		var data = new byte[13];
		BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(0, 4), width);
		BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(4, 4), height);
		data[8] = bitDepth;
		data[9] = colorType; // compression, filter and interlace stay 0
		return Chunk("IHDR", data);
	}

	private static byte[] Chunk(string type, byte[] data)
	{
		var typeBytes = Encoding.ASCII.GetBytes(type);
		var chunk = new byte[12 + data.Length];
		BinaryPrimitives.WriteInt32BigEndian(chunk.AsSpan(0, 4), data.Length);
		typeBytes.CopyTo(chunk, 4);
		data.CopyTo(chunk, 8);
		BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(8 + data.Length), Crc32([.. typeBytes, .. data]));
		return chunk;
	}

	private static uint Crc32(byte[] bytes)
	{
		var crc = 0xFFFFFFFFu;
		foreach (var b in bytes)
		{
			crc ^= b;
			for (var k = 0; k < 8; k++)
				crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
		}
		return ~crc;
	}
}
