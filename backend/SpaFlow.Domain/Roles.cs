namespace SpaFlow.Domain;

public static class Roles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string SpaAdmin = "SpaAdmin";
    public const string Receptionist = "Receptionist";
    public const string Therapist = "Therapist";

    public static readonly IReadOnlyList<string> Staff = [SpaAdmin, Receptionist, Therapist];
}
