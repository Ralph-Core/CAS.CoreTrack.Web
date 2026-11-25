using System.Buffers.Binary;

namespace CAS.CoreTrack.Application.Common.Images;

/// <summary>
/// Header-only readers for PNG and JPEG, plus the data-URL parser. Nothing here decodes pixels: a declared
/// size is read from the header so a caller can cap it BEFORE any decoder sees the image (SEC H1).
/// </summary>
public static class ImageHeaders
{
	public const string PngMime = "image/png";
	public const string JpegMime = "image/jpeg";

	private const string PngPrefix = "data:image/png;base64,";
	private const string JpegPrefix = "data:image/jpeg;base64,";

	private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	/// <summary>
	/// The size a PNG declares: the 8-byte PNG signature, then the IHDR chunk, which the PNG format requires
	/// first (data length 13, type "IHDR", then width and height as big-endian 32-bit values, each 1 to
	/// 2^31-1). False for anything else.
	/// </summary>
	public static bool TryReadPngSize(ReadOnlySpan<byte> bytes, out int width, out int height)
	{
		width = height = 0;
		if (bytes.Length < 24
			|| !bytes[..8].SequenceEqual(PngSignature)
			|| BinaryPrimitives.ReadUInt32BigEndian(bytes[8..12]) != 13
			|| !bytes[12..16].SequenceEqual("IHDR"u8))
			return false;

		var w = BinaryPrimitives.ReadUInt32BigEndian(bytes[16..20]);
		var h = BinaryPrimitives.ReadUInt32BigEndian(bytes[20..24]);
		if (w is 0 or > int.MaxValue || h is 0 or > int.MaxValue)
			return false;

		(width, height) = ((int)w, (int)h);
		return true;
	}

	/// <summary>
	/// The size a JPEG declares: walks the markers from SOI (FF D8) to the first SOF marker (C0-CF except
	/// C4 DHT, C8 JPG and CC DAC) and reads its height and width. False on a missing SOI, truncation, a
	/// marker length that runs past the end, or a zero dimension. Never decodes the scan.
	/// </summary>
	public static bool TryReadJpegSize(ReadOnlySpan<byte> bytes, out int width, out int height)
	{
		width = height = 0;
		if (bytes.Length < 4 || bytes[0] != 0xFF || bytes[1] != 0xD8)
			return false;

		var i = 2;
		while (i + 1 < bytes.Length)
		{
			if (bytes[i] != 0xFF) return false;

			// Skip fill bytes (any number of FF before the marker code).
			while (i + 1 < bytes.Length && bytes[i + 1] == 0xFF) i++;
			if (i + 1 >= bytes.Length) return false;

			var marker = bytes[i + 1];
			i += 2;

			// Markers without a length: TEM, RSTn, SOI, EOI.
			if (marker == 0x01 || marker is >= 0xD0 and <= 0xD9)
			{
				if (marker == 0xD9) return false; // EOI before any SOF
				continue;
			}

			if (i + 2 > bytes.Length) return false;
			var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(i, 2));
			if (length < 2 || i + length > bytes.Length) return false;

			var isSof = marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC);
			if (isSof)
			{
				// length(2) precision(1) height(2) width(2)
				if (length < 7) return false;
				var h = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(i + 3, 2));
				var w = BinaryPrimitives.ReadUInt16BigEndian(bytes.Slice(i + 5, 2));
				if (w == 0 || h == 0) return false;

				(width, height) = (w, h);
				return true;
			}

			i += length;
		}

		return false;
	}

	/// <summary>
	/// Accepts only <c>data:image/png;base64,</c> and <c>data:image/jpeg;base64,</c> (case-sensitive prefix)
	/// followed by valid base64. <paramref name="bytes"/> is empty when false.
	/// </summary>
	public static bool TryParseDataUrl(string? value, out string mimeType, out byte[] bytes)
	{
		mimeType = string.Empty;
		bytes = [];
		if (string.IsNullOrEmpty(value)) return false;

		string mime;
		string prefix;
		if (value.StartsWith(PngPrefix, StringComparison.Ordinal)) (mime, prefix) = (PngMime, PngPrefix);
		else if (value.StartsWith(JpegPrefix, StringComparison.Ordinal)) (mime, prefix) = (JpegMime, JpegPrefix);
		else return false;

		var base64 = value.AsSpan(prefix.Length);
		var buffer = new byte[(base64.Length + 3) / 4 * 3];
		if (!Convert.TryFromBase64Chars(base64, buffer, out var written))
			return false;

		mimeType = mime;
		bytes = buffer[..written];
		return true;
	}
}
