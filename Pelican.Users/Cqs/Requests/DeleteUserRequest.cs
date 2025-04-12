using MediatR;

namespace Pelican.Users.Cqs.Requests;

/// <summary>
/// Команда для удаления пользователя.
/// </summary>
public class DeleteUserRequest : IRequest
{
    /// <summary>
    /// Идентификатор удаляемого пользователя.
    /// </summary>
    public Guid UserId { get; set; }
}