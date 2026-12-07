namespace BokaTid.Api.Domain;

/// <summary>Rollnamn. Används både i databasen och i [Authorize(Roles = ...)].</summary>
public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string Employee = "Employee";
    public const string Customer = "Customer";

    /// <summary>All personal: får se alla bokningar.</summary>
    public const string Staff = SuperAdmin + "," + Admin + "," + Employee;

    /// <summary>Får hantera tjänster, anställda och alla tidsluckor.</summary>
    public const string Administrators = SuperAdmin + "," + Admin;

    public static readonly string[] All = [SuperAdmin, Admin, Employee, Customer];

    public static bool IsStaff(string? role) => role is SuperAdmin or Admin or Employee;
    public static bool IsAdministrator(string? role) => role is SuperAdmin or Admin;
}

/// <summary>Namn på händelser i audit-loggen.</summary>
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
