using DojoMaster.Api.Data.Entities;

namespace DojoMaster.Api.Features.Students;

public static class AvatarResolver
{
    public static string Resolve(
        string? customAvatarUrl,
        Sex sex,
        DateOnly birthDate,
        DateOnly today,
        bool isAnonymized = false)
    {
        if (isAnonymized)
        {
            return "avatar-anonymized";
        }

        if (!string.IsNullOrWhiteSpace(customAvatarUrl))
        {
            return customAvatarUrl;
        }

        var age = CalculateAge(birthDate, today);
        var suffix = sex == Sex.F ? "f" : "m";

        var category = age switch
        {
            < 12 => "kids",
            <= 17 => "juvenil",
            <= 39 => "adult",
            _ => "master"
        };

        return $"avatar-{category}-{suffix}";
    }

    public static int CalculateAge(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        if (birthDate > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }
}
