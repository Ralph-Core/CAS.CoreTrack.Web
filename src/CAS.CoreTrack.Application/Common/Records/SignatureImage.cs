using System.Buffers.Binary;

namespace CAS.CoreTrack.Application.Common.Records;

/// <summary>
/// D5: the Ops Portal's format, kept so migrated signatures render unchanged: a PNG data URL. Used by the
/// saved-signature and scorecard validators and by <see cref="IRecordLifecycle"/>; the PDF decoder
/// (Infrastructure) calls <see cref="IsAcceptablePng"/> on stored rows before it decodes them.
/// <para>SEC H1: a PNG's pixel size is independent of its byte size (a few hundred KB of deflated zero rows
/// can declare 40000 x 40000), so the size is read from the PNG header and capped BEFORE any decoder sees
/// the image.</para>
/// </summary>
public static class SignatureImage
{
	public const string PngDataUrlPrefix = "data:image/png;base64,";

	/// <summary>
	/// SEC H1: at most 500,000 characters (about 366 KB of PNG). The client exports the ink cropped, at
	/// most 2x, as one-colour line art on a transparent background, which deflates to tens of KB; 500,000
	/// leaves roughly ten times that as headroom while halving the old portal's 1,000,000 (Ops Portal
	/// SignatureInput.MaxLength) that every stored and posted copy could carry.
	/// </summary>
	public const int MaxLength = 500_000;

	/// <summary>SEC H1: the largest image accepted, in pixels, read from the PNG header.</summary>
	public const int MaxWidth = 2000;
	public const int MaxHeight = 1000;

	public const string EmptyMessage = "Draw your signature first.";
	public const string UnreadableMessage = "The signature could not be read. Clear it and sign again.";
	public const string TooLargeMessage = "The signature is too large. Clear it and sign again.";

	private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

	/// <summary>Null when the image is acceptable, otherwise the message to show.</summary>
	public static string? Validate(string? value)
	{
		if (string.IsNullOrWhiteSpace(value)) return EmptyMessage;
		if (!value.StartsWith(PngDataUrlPrefix, StringComparison.Ordinal) || value.Length == PngDataUrlPrefix.Length)
			return UnreadableMessage;
		if (value.Length > MaxLength) return TooLargeMessage;

		// SEC H1: the bytes must be a PNG (not a JPEG or WebP behind the PNG prefix), sized within the cap.
		var base64 = value[PngDataUrlPrefix.Length..];
		var bytes = new byte[(base64.Length + 3) / 4 * 3];
		if (!Convert.TryFromBase64String(base64, bytes, out var written)
			|| !TryReadPngSize(bytes.AsSpan(0, written), out var width, out var height))
			return UnreadableMessage;

		return IsWithinSize(width, height) ? null : TooLargeMessage;
	}

	/// <summary>
	/// SEC H1: true when <paramref name="bytes"/> are a PNG whose header declares at most
	/// <see cref="MaxWidth"/> x <see cref="MaxHeight"/>. Reads only the header; never decodes pixels.
	/// </summary>
	public static bool IsAcceptablePng(ReadOnlySpan<byte> bytes) =>
		TryReadPngSize(bytes, out var width, out var height) && IsWithinSize(width, height);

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

	private static bool IsWithinSize(int width, int height) => width <= MaxWidth && height <= MaxHeight;
}
