namespace CAS.CoreTrack.Infrastructure.Identity;

/// <summary>
/// app.CombinedUserInformationView.user_type. The view's employee branch is
/// <c>WHERE U.user_type = 1</c> (user_reference_id = HRIS EmployeeId); type 2 is a client login
/// whose user_reference_id is a client_informations id.
/// </summary>
public static class LoginUserTypes
{
	public const int Employee = 1;
	public const int Client = 2;
}
