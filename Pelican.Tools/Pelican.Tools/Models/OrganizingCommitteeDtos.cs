namespace Pelican.Tools.Models;

public sealed record OrganizingCommitteeDocumentDto(int Id, string Title, string Url);

public sealed record OrganizingCommitteeDocumentRequest(string Title, string Url);

public sealed record OrganizingCommitteeDocumentContentDto(int Id, string Title, string IntroText, int Catid, int Ordering);

public sealed record OrganizingCommitteeDocumentCreateDto(string Title, string IntroText, int Catid);

public sealed record OrganizingCommitteeDocumentUpdateDto(string Title, string IntroText);

public sealed record OrganizingCommitteeDocumentUploadResponse(string Path);