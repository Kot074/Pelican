using MediatR;
using Pelican.Contracts.Dto.Filter;
using Pelican.Contracts.Dto.User;

namespace Pelican.Users.Cqs.Requests;

/// <summary>
/// Запрос пользвателей согласно фильтру.
/// </summary>
public class GetUsersRequest : IRequest<ICollection<UserInfoDto>>
{
    /// <summary>
    /// Фильтр для пользователей.
    /// </summary>
    public BaseFilterDto Filter { get; set; }
}