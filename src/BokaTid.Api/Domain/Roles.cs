namespace BokaTid.Api.Domain;

/// Rollnamn. Används både i databasen och i [Authorize(Roles = ...)].
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string Employee = "Employee";
    public const string Customer = "Customer";

    /// All personal: får se alla bokningar.
    public const string Staff = SuperAdmin + "," + Admin + "," + Employee;

    ///Får hantera tjänster, anställda och alla tidsluckor.
    public const string Administrators = SuperAdmin + "," + Admin;

    public static readonly string[] All = [SuperAdmin, Admin, Employee, Customer];

    public static bool IsStaff(string? role) => role is SuperAdmin or Admin or Employee;
    public static bool IsAdministrator(string? role) => role is SuperAdmin or Admin;
}

/// Namn på händelser i audit-loggen.
public static class AuditActions
{
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string Register = "Register";
    public const string BookingCreated = "BookingCreated";
    public const string BookingCancelled = "BookingCancelled";
    public const string BookingCompleted = "BookingCompleted";
    public const string UserCreated = "UserCreated";
    public const string RoleChanged = "RoleChanged";
    public const string UserActivationChanged = "UserActivationChanged";
    public const string AccessDenied = "AccessDenied";
}
