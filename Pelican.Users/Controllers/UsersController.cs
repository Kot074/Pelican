using MediatR;
using Microsoft.AspNetCore.Mvc;
using Pelican.Contracts.Dto.Filter;
using Pelican.Contracts.Dto.User;
using Pelican.Users.Cqs.Requests;

namespace Pelican.Users.Controllers;

/// <summary>
/// Контроллер для взаимодействия с пользователями.
/// </summary>
[Route("api/[controller]")]
public class UsersController(IMediator mediator) : ControllerBase
{
    /// <summary>
    /// Создание нового пользователя.
    /// </summary>
    /// <param name="createUserDto">Информация о пользователе.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserDto createUserDto, CancellationToken cancellationToken)
    {
        var request = new CreateUserRequest { User = createUserDto };
        await mediator.Send(request, cancellationToken);
        return Ok();
    }

    /// <summary>
    /// Получение списка пользователей.
    /// </summary>
    /// <param name="filterDto">Фильтр пользователей.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Список пользователей.</returns>
    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] BaseFilterDto filterDto, CancellationToken cancellationToken)
    {
        var request = new GetUsersRequest() { Filter = filterDto };
        var users = await mediator.Send(request, cancellationToken);
        
        return Ok(users);
    }

    /// <summary>
    /// Обновление информации о пользователе.
    /// </summary>
    /// <param name="updateUserDto">Новая информация о пользователе.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateUserDto updateUserDto, CancellationToken cancellationToken)
    {
        var request = new UpdateUserRequest { User = updateUserDto };
        await mediator.Send(request, cancellationToken);
        return Ok();
    }

    /// <summary>
    /// Удаление пользователя.
    /// </summary>
    /// <param name="userId">Идентификатор удаляемого пользователя.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    [HttpDelete]
    public async Task<IActionResult> Delete([FromBody] Guid userId, CancellationToken cancellationToken)
    {
        var request = new DeleteUserRequest { UserId = userId };
        await mediator.Send(request, cancellationToken);
        return Ok();
    }
}