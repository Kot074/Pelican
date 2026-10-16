namespace Pelican.Tools.Models;

public sealed record RisYearDto(int Id, string Year);

public sealed record RisProtocolDto(string Id, string Title, string Url);

public sealed record RisProtocolRequest(string Title, string Url);

public sealed record RisProtocolUploadResponse(string Path);

public sealed record RisContentDto(int Id, string Title, string IntroText, int Catid, int Ordering);

public sealed record RisContentCreateDto(string Title, string IntroText, int Catid);

public sealed record RisContentUpdateDto(string? Title = null, string? IntroText = null);