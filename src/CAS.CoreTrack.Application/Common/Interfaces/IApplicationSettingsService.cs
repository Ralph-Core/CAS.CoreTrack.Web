namespace CAS.CoreTrack.Application.Common.Interfaces;

public interface IApplicationSettingsService
{
	string? GetValue(string name);
	string GetRequiredValue(string name);
}
