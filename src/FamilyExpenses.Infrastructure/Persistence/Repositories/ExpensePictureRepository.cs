using FamilyExpenses.Application.Abstractions;
using FamilyExpenses.Domain.Events;
using Microsoft.EntityFrameworkCore;

namespace FamilyExpenses.Infrastructure.Persistence.Repositories;

internal sealed class ExpensePictureRepository(AppDbContext db) : IExpensePictureRepository
{
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>> ListIdsByExpenseAsync(
        Guid eventId,
        CancellationToken cancellationToken = default)
    {
        // SQLite can't order by DateTimeOffset, so order the few rows here.
        var rows = await db.ExpensePictures
            .Where(p => p.EventId == eventId)
            .Select(p => new { p.Id, p.ExpenseId, p.CreatedAt })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.ExpenseId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<Guid>)[.. g.OrderBy(r => r.CreatedAt).Select(r => r.Id)]);
    }

    public Task<int> CountForExpenseAsync(Guid expenseId, CancellationToken cancellationToken = default) =>
        db.ExpensePictures.CountAsync(p => p.ExpenseId == expenseId, cancellationToken);

    public Task<PictureOwner?> GetOwnerAsync(Guid pictureId, CancellationToken cancellationToken = default) =>
        db.ExpensePictures
            .Where(p => p.Id == pictureId)
            .Select(p => new PictureOwner(p.EventId, p.ExpenseId))
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PictureContent?> GetContentAsync(Guid pictureId, bool thumbnail, CancellationToken cancellationToken = default) =>
        thumbnail
            ? db.ExpensePictures.Where(p => p.Id == pictureId).Select(p => new PictureContent(p.EventId, p.Thumbnail)).SingleOrDefaultAsync(cancellationToken)
            : db.ExpensePictures.Where(p => p.Id == pictureId).Select(p => new PictureContent(p.EventId, p.Image)).SingleOrDefaultAsync(cancellationToken);

    public void Add(ExpensePicture picture) => db.ExpensePictures.Add(picture);

    public async Task DeleteAsync(Guid pictureId, CancellationToken cancellationToken = default)
    {
        var picture = await db.ExpensePictures.FirstOrDefaultAsync(p => p.Id == pictureId, cancellationToken);
        if (picture is not null)
        {
            db.ExpensePictures.Remove(picture);
        }
    }

    public void AddPending(PendingPictureOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        db.Set<PendingExpensePicture>().Add(new PendingExpensePicture
        {
            Id = operation.Id,
            EventId = operation.EventId,
            ExpenseId = operation.ExpenseId,
            CreatedByUserId = operation.CreatedByUserId,
            Kind = operation.Kind,
            PictureId = operation.PictureId,
            Image = operation.Image,
            Thumbnail = operation.Thumbnail,
            CreatedAt = operation.CreatedAt,
        });
    }

    public async Task<PendingPictureOperation?> GetPendingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await db.Set<PendingExpensePicture>().AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == id, cancellationToken);
        return row is null ? null : ToOperation(row);
    }

    public async Task<IReadOnlyList<PendingPictureOperation>> ListPendingAsync(
        Guid eventId,
        string createdByUserId,
        CancellationToken cancellationToken = default)
    {
        var rows = await db.Set<PendingExpensePicture>().AsNoTracking()
            .Where(p => p.EventId == eventId && p.CreatedByUserId == createdByUserId)
            .ToListAsync(cancellationToken);
        return [.. rows.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).Select(ToOperation)];
    }

    public void RemovePending(Guid id) =>
        db.Set<PendingExpensePicture>().Remove(new PendingExpensePicture { Id = id });

    public Task<int> DeletePendingAsync(
        Guid eventId,
        Guid expenseId,
        string createdByUserId,
        CancellationToken cancellationToken = default) =>
        db.Set<PendingExpensePicture>()
            .Where(p => p.EventId == eventId && p.ExpenseId == expenseId && p.CreatedByUserId == createdByUserId)
            .ExecuteDeleteAsync(cancellationToken);

    private static PendingPictureOperation ToOperation(PendingExpensePicture row) => new(
        row.Id,
        row.EventId,
        row.ExpenseId,
        row.CreatedByUserId,
        row.Kind,
        row.PictureId,
        row.Image,
        row.Thumbnail,
        row.CreatedAt);
}
