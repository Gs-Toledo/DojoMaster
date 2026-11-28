namespace DojoMaster.Services.DTOs;

public sealed record ModalityDto(Guid Id, string Name, bool IsActive);

public sealed record CreateModalityRequest(string Name);
