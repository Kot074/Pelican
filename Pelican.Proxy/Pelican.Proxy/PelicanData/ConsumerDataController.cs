using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pelican.Consumers.Contracts;

namespace Pelican.Proxy.PelicanData;

[ApiController]
[Route("api/pelican-data/consumers")]
public sealed class ConsumerDataController(PelicanDataDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<ConsumerCard>> List([FromQuery] string? search, CancellationToken cancellationToken)
    {
        var query = database.Set<ConsumerEntity>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(card =>
                card.LastName.ToLower().Contains(term) ||
                card.FirstName.ToLower().Contains(term) ||
                (card.Patronymic != null && card.Patronymic.ToLower().Contains(term)) ||
                (card.AcademicDegree != null && card.AcademicDegree.ToLower().Contains(term)) ||
                (card.AcademicTitle != null && card.AcademicTitle.ToLower().Contains(term)) ||
                (card.Workplace != null && card.Workplace.ToLower().Contains(term)) ||
                (card.Position != null && card.Position.ToLower().Contains(term)) ||
                (card.Country != null && card.Country.ToLower().Contains(term)) ||
                (card.PostalCode != null && card.PostalCode.ToLower().Contains(term)) ||
                (card.Region != null && card.Region.ToLower().Contains(term)) ||
                (card.City != null && card.City.ToLower().Contains(term)) ||
                (card.Street != null && card.Street.ToLower().Contains(term)) ||
                (card.HouseNumber != null && card.HouseNumber.ToLower().Contains(term)) ||
                (card.ApartmentNumber != null && card.ApartmentNumber.ToLower().Contains(term)) ||
                card.Email.ToLower().Contains(term) ||
                (card.Recipient != null && card.Recipient.ToLower().Contains(term)) ||
                card.Phones.Any(phone => phone.Number.ToLower().Contains(term)));
        }

        var cards = await query.Include(card => card.Phones)
            .OrderBy(card => card.LastName).ThenBy(card => card.FirstName).ThenBy(card => card.Id)
            .ToListAsync(cancellationToken);
        return cards.Select(ToCard).ToArray();
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConsumerCard>> Get(Guid id, CancellationToken cancellationToken)
    {
        var entity = await FindAsync(id, cancellationToken);
        return entity is null ? NotFound() : Ok(ToCard(entity));
    }

    [HttpPost]
    public async Task<ActionResult<ConsumerCard>> Create(ConsumerCard card, CancellationToken cancellationToken)
    {
        var entity = new ConsumerEntity { Id = Guid.NewGuid() };
        Apply(entity, card);
        database.Add(entity);
        await database.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = entity.Id }, ToCard(entity));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ConsumerCard>> Update(Guid id, ConsumerCard card, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        var entity = await FindAsync(id, cancellationToken);
        if (entity is null)
        {
            return NotFound();
        }

        Apply(entity, card);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Ok(ToCard(entity));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var count = await database.Set<ConsumerEntity>()
            .Where(card => card.Id == id).ExecuteDeleteAsync(cancellationToken);
        return count == 0 ? NotFound() : NoContent();
    }

    private Task<ConsumerEntity?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        database.Set<ConsumerEntity>().Include(card => card.Phones)
            .SingleOrDefaultAsync(card => card.Id == id, cancellationToken);

    internal static void Apply(ConsumerEntity entity, ConsumerCard card)
    {
        entity.LastName = card.LastName!.Trim();
        entity.FirstName = card.FirstName!.Trim();
        entity.Patronymic = card.Patronymic?.Trim();
        entity.AcademicDegree = card.AcademicDegree?.Trim();
        entity.AcademicTitle = card.AcademicTitle?.Trim();
        entity.Workplace = card.Workplace?.Trim();
        entity.Position = card.Position?.Trim();
        entity.Country = card.Country?.Trim();
        entity.PostalCode = card.PostalCode?.Trim();
        entity.Region = card.Region?.Trim();
        entity.City = card.City?.Trim();
        entity.Street = card.Street?.Trim();
        entity.HouseNumber = card.HouseNumber?.Trim();
        entity.ApartmentNumber = card.ApartmentNumber?.Trim();
        entity.Email = card.Email!.Trim();
        entity.Recipient = card.Recipient?.Trim();
        entity.PrimaryPhoneIndex = card.PrimaryPhoneIndex;
        entity.Phones = card.Phones.Select(phone => new ConsumerPhoneEntity { Number = phone.Trim() }).ToList();
    }

    private static ConsumerCard ToCard(ConsumerEntity entity) => new()
    {
        Id = entity.Id,
        LastName = entity.LastName,
        FirstName = entity.FirstName,
        Patronymic = entity.Patronymic,
        AcademicDegree = entity.AcademicDegree,
        AcademicTitle = entity.AcademicTitle,
        Workplace = entity.Workplace,
        Position = entity.Position,
        Country = entity.Country,
        PostalCode = entity.PostalCode,
        Region = entity.Region,
        City = entity.City,
        Street = entity.Street,
        HouseNumber = entity.HouseNumber,
        ApartmentNumber = entity.ApartmentNumber,
        Email = entity.Email,
        Recipient = entity.Recipient,
        PrimaryPhoneIndex = entity.PrimaryPhoneIndex,
        Phones = entity.Phones.OrderBy(phone => phone.Id).Select(phone => phone.Number).ToList()
    };
}
