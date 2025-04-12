using MediatR;
using Pelican.Contracts.Dto.User;

namespace Pelican.Users.Cqs.Requests;

/// <summary>
/// Команда для обновления данных пользователя.
/// </summary>
public class UpdateUserRequest : IRequest
{
    /// <summary>
    /// Данные пользователя для обновления.
    /// </summary>
    public UpdateUserDto User { get; set; }
}