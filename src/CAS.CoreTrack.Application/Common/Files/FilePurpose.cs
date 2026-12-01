namespace CAS.CoreTrack.Application.Common.Files;

/// <summary>
/// Why a file is stored. The purpose fixes the allow-list, the size limit and the disk folder, so a
/// caller can never choose any of them. See <see cref="FilePurposes"/> for the table.
/// </summary>
public enum FilePurpose
{
	/// <summary>Coaching session attachment: pdf.</summary>
	CoachingAttachment,

	/// <summary>Policy document: docx only (BR-POL-003: a binary .doc cannot be stamped).</summary>
	PolicyDocument,

	/// <summary>File Manager (fmg): the allow-list comes from <see cref="IFileTypePolicySource"/> (fmg.AllowedFileTypes, Plan 06 R14).</summary>
	FileManager,

	/// <summary>SFR3 import: xlsx, csv.</summary>
	Sfr3Import,

	/// <summary>Announcement image: png, jpg, jpeg, gif, webp. No svg (stored XSS).</summary>
	AnnouncementAsset
}
