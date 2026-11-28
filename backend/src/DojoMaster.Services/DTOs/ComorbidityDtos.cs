namespace DojoMaster.Services.DTOs;

public sealed record ComorbidityFlagDto(
    Guid Id,
    Guid StudentId,
    Guid CreatedByUserId,
    string Title,
    string? Description,
    string Severity,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record CreateComorbidityRequest(
    string Title,
    string? Description,
    string Severity);

public sealed record UpdateComorbidityRequest(
    string Title,
    string? Description,
    string Severity,
    bool IsActive);
