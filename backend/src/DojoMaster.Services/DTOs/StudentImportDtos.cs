namespace DojoMaster.Services.DTOs;

public sealed record StudentImportRowResultDto(
    int RowNumber,
    string FullName,
    string? Email,
    string? Cpf,
    string Status,
    IReadOnlyList<string> Errors,
    string? TemporaryPassword = null);

public sealed record StudentImportResultDto(
    bool DryRun,
    int TotalRows,
    int ValidCount,
    int SkippedDuplicateCount,
    int ErrorCount,
    int ImportedCount,
    IReadOnlyList<StudentImportRowResultDto> Rows);
