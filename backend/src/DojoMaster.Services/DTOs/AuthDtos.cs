namespace DojoMaster.Services.DTOs;

public sealed record LoginRequest(string AcademySlug, string Identifier, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record AuthTokenResponse(string AccessToken, string RefreshToken, DateTime ExpiresAtUtc);

public sealed record CurrentUserDto(Guid Id, Guid AcademyId, string Email, string? Cpf, string Role);
