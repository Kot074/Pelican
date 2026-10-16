namespace Pelican.Tools.Models;

public sealed record ScientificCouncilYearDto(int Id, string Year);

public sealed record ScientificCouncilProtocolDto(string Id, string Title, string Url);

public sealed record ScientificCouncilProtocolRequest(string Title, string Url);

public sealed record ScientificCouncilProtocolUploadResponse(string Path);

public sealed record ScientificCouncilContentDto(int Id, string Title, string IntroText, int Catid, int Ordering);

public sealed record ScientificCouncilContentCreateDto(string Title, string IntroText, int Catid);

public sealed record ScientificCouncilContentUpdateDto(string? Title = null, string? IntroText = null);
