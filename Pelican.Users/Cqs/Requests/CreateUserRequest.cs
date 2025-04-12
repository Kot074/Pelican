using MediatR;
using Pelican.Contracts.Dto.User;

namespace Pelican.Users.Cqs.Requests;

/// <summary>
/// Команда для создания пользователя.
/// </summary>
public class CreateUserRequest : IRequest
{
    /// <summary>
    /// Данные пользователя для создания.
    /// </summary>
    public CreateUserDto User { get; set; }
}