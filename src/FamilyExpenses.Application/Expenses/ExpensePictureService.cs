using FamilyExpenses.Application.Abstractions;
using FamilyExpenses.Application.Common;
using FamilyExpenses.Domain.Common;
using FamilyExpenses.Domain.Events;
using Microsoft.Extensions.Logging;

namespace FamilyExpenses.Application.Expenses;

/// <summary>
/// Photos on expenses (e.g. receipts). Every member can see them; adding and removing follows the
/// expense: its creator or the administrator, and not after the event is settled.
/// </summary>
public sealed partial class ExpensePictureService(
    IUnitOfWorkFactory uowFactory,
    ICurrentUser currentUser,
    TimeProvider time,
    ILogger<ExpensePictureService> logger)
{
    /// <param name="image">JPEG, already shrunk by the browser.</param>
    /// <param name="thumbnail">Small JPEG for lists.</param>
    public async Task<Guid> AddAsync(
        Guid eventId,
        Guid expenseId,
        byte[] image,
        byte[] thumbnail,
        CancellationToken cancellationToken = default)
    {
        await using var uow = uowFactory.Create();
        var (expenseEvent, member) = await uow.LoadForMemberAsync(currentUser, eventId, cancellationToken);
        EventAccess.RequireCanEdit(member, expenseEvent.GetExpense(expenseId));

        var existing = await uow.Pictures.CountForExpenseAsync(expenseId, cancellationToken);
        var picture = expenseEvent.CreatePicture(expenseId, existing, image, thumbnail, member.UserId, time.GetUtcNow());
        uow.Pictures.Add(picture);
        await uow.SaveChangesAsync(cancellationToken);
        return picture.Id;
    }

    public async Task RemoveAsync(Guid eventId, Guid pictureId, CancellationToken cancellationToken = default)
    {
        await using var uow = uowFactory.Create();
        var (expenseEvent, member) = await uow.LoadForMemberAsync(currentUser, eventId, cancellationToken);
        var owner = await uow.Pictures.GetOwnerAsync(pictureId, cancellationToken);
        if (owner is null || owner.EventId != eventId)
        {
            throw new NotFoundException("Billedet findes ikke.");
        }

        EventAccess.RequireCanEdit(member, expenseEvent.GetExpense(owner.ExpenseId));
        expenseEvent.EnsurePicturesCanChange();
        await uow.Pictures.DeleteAsync(pictureId, cancellationToken);
        await uow.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PendingPictureBatchDto>> ListPendingAsync(
        Guid eventId,
        CancellationToken cancellationToken = default)
    {
        await using var uow = uowFactory.Create();
        var (expenseEvent, member) = await uow.LoadForMemberAsync(currentUser, eventId, cancellationToken);
        var operations = await uow.Pictures.ListPendingAsync(eventId, member.UserId, cancellationToken);
        return
        [
            .. operations
                .GroupBy(p => p.ExpenseId)
                .OrderBy(g => g.Min(p => p.CreatedAt))
                .Select(g => new PendingPictureBatchDto(
                    eventId,
                    g.Key,
                    expenseEvent.GetExpense(g.Key).Description,
                    g.Count())),
        ];
    }

    /// <summary>Applies the current user's queued changes one operation at a time; returns how many still need attention.</summary>
    public async Task<int> ProcessPendingAsync(
        Guid eventId,
        Guid expenseId,
        CancellationToken cancellationToken = default)
    {
        var failed = new HashSet<Guid>();
        while (true)
        {
            PendingPictureOperation? operation = null;
            try
            {
                await using var uow = uowFactory.Create();
                var (expenseEvent, member) = await uow.LoadForMemberAsync(currentUser, eventId, cancellationToken);
                var pending = await uow.Pictures.ListPendingAsync(eventId, member.UserId, cancellationToken);
                operation = pending.FirstOrDefault(p => p.ExpenseId == expenseId && !failed.Contains(p.Id));
                if (operation is null)
                {
                    return failed.Count;
                }

                EventAccess.RequireCanEdit(member, expenseEvent.GetExpense(expenseId));
                await ApplyPendingAsync(uow, expenseEvent, operation, cancellationToken);
                await uow.SaveChangesAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                if (operation is null)
                {
                    throw;
                }

                failed.Add(operation.Id);
                AttachmentOperationFailed(logger, expenseId, operation.Id, ex);
            }
        }
    }

    public async Task<int> DiscardPendingAsync(
        Guid eventId,
        Guid expenseId,
        CancellationToken cancellationToken = default)
    {
        await using var uow = uowFactory.Create();
        var (_, member) = await uow.LoadForMemberAsync(currentUser, eventId, cancellationToken);
        return await uow.Pictures.DeletePendingAsync(eventId, expenseId, member.UserId, cancellationToken);
    }

    private static async Task ApplyPendingAsync(
        IUnitOfWork uow,
        ExpenseEvent expenseEvent,
        PendingPictureOperation operation,
        CancellationToken cancellationToken)
    {
        var owner = await uow.Pictures.GetOwnerAsync(operation.PictureId, cancellationToken);
        if (operation.Kind == PendingPictureKind.Add)
        {
            if (owner is null)
            {
                if (operation.Image is null || operation.Thumbnail is null)
                {
                    throw new DomainException("Det gemte billede mangler.");
                }

                var existing = await uow.Pictures.CountForExpenseAsync(operation.ExpenseId, cancellationToken);
                var picture = expenseEvent.CreatePicture(
                    operation.ExpenseId,
                    existing,
                    operation.Image,
                    operation.Thumbnail,
                    operation.CreatedByUserId,
                    operation.CreatedAt,
                    operation.PictureId);
                uow.Pictures.Add(picture);
            }
            else if (owner.EventId != operation.EventId || owner.ExpenseId != operation.ExpenseId)
            {
                throw new DomainException("Billedet tilhører ikke denne udgift.");
            }
        }
        else
        {
            expenseEvent.EnsurePicturesCanChange();
            if (owner is not null)
            {
                if (owner.EventId != operation.EventId || owner.ExpenseId != operation.ExpenseId)
                {
                    throw new DomainException("Billedet tilhører ikke denne udgift.");
                }

                await uow.Pictures.DeleteAsync(operation.PictureId, cancellationToken);
            }
        }

        uow.Pictures.RemovePending(operation.Id);
    }

    [LoggerMessage(EventId = 2201, Level = LogLevel.Warning, Message = "Could not apply attachment operation {OperationId} for expense {ExpenseId}")]
    private static partial void AttachmentOperationFailed(ILogger logger, Guid expenseId, Guid operationId, Exception exception);

    /// <summary>The JPEG bytes, or null if the picture doesn't exist or the user isn't a member of its event.</summary>
    public async Task<byte[]?> GetAsync(Guid pictureId, bool thumbnail, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        if (userId is null)
        {
            return null;
        }

        await using var uow = uowFactory.Create();
        var content = await uow.Pictures.GetContentAsync(pictureId, thumbnail, cancellationToken);
        if (content is null || await uow.Members.GetAsync(content.EventId, userId, cancellationToken) is null)
        {
            return null;
        }

        return content.Data;
    }
}
