using AutoMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Pelican.Contracts.Dto.User;
using Pelican.Storage.Models;
using Pelican.Storage.Repository;
using Pelican.Users.Requests;

namespace Pelican.Users.Handlers;

/// <summary>
/// Оброботчик для <see cref="GetUsersRequest"/>
/// </summary>
public class GetUsersHandler(
    IRepository<User> usersRepository, 
    IMapper mapper,
    ILogger<GetUsersHandler> logger) 
    : IRequestHandler<GetUsersRequest, ICollection<UserInfoDto>>
{
    /// <inheritdoc />
    public async Task<ICollection<UserInfoDto>> Handle(GetUsersRequest request, CancellationToken cancellationToken)
    {
        var users = await usersRepository.GetAsync();
        var userInfos = users.Select(user => mapper.Map<UserInfoDto>(user));
        
        return await userInfos.ToArrayAsync(cancellationToken);
    }
}