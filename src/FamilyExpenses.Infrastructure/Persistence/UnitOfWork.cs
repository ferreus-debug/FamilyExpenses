using FamilyExpenses.Application.Abstractions;
using FamilyExpenses.Domain.Common;
using FamilyExpenses.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace FamilyExpenses.Infrastructure.Persistence;

internal sealed class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public IExpenseEventRepository Events { get; } = new ExpenseEventRepository(db);

    public IEventMemberRepository Members { get; } = new EventMemberRepository(db);

    public IInvitationRepository Invitations { get; } = new InvitationRepository(db);

    public IExpensePictureRepository Pictures { get; } = new ExpensePictureRepository(db);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (!await TrySaveChangesAsync(cancellationToken))
        {
            throw new DomainException("Begivenheden blev ændret imens. Genindlæs og prøv igen.");
        }
    }

    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    public ValueTask DisposeAsync() => db.DisposeAsync();
}

internal sealed class UnitOfWorkFactory(IDbContextFactory<AppDbContext> contextFactory) : IUnitOfWorkFactory
{
    public IUnitOfWork Create() => new UnitOfWork(contextFactory.CreateDbContext());
}
