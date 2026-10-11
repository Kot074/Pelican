using Pelican.Events.Models;

namespace Pelican.Events.Services;

public interface IFtpUploadService
{
    Task<string> UploadFileAsync(byte[] fileBytes, string fileName, DateTime uploadDate);
}
