namespace TourSystem.Domain.Entities;

/// <summary>
/// I due valori che <c>ck_role_source</c> ammette. Sono qui perché il vincolo
/// sta nel database: questa classe lo rispecchia, non lo definisce.
/// </summary>
public static class UserRoleSources
{
    public const string StaffPosition = "staff_position";
    public const string Manual = "manual";
}
