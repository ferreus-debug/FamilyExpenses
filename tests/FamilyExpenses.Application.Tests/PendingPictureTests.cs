using FamilyExpenses.Application.Expenses;

namespace FamilyExpenses.Application.Tests;

public sealed class PendingPictureTests : ServiceTestBase
{
    private static readonly byte[] Image = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static readonly byte[] Thumbnail = [0xFF, 0xD8, 0xFF, 0xE0, 9];

    [Fact]
    public async Task Expense_commit_persists_attachment_work_and_processing_it_twice_creates_one_picture()
    {
        App.LogInAs(S.BoUser);
        var input = new ExpenseInput("Kvittering", 100m, AppHarness.Today, S.Person("Bo"), [S.Person("Bo")]);
        var expenseId = await App.Expenses.AddWithPicturesAsync(
            S.EventId, input, new ExpenseAttachmentChanges([], [new NewPictureData(Image, Thumbnail)]));

        var pictures = App.Get<ExpensePictureService>();
        (await pictures.ListPendingAsync(S.EventId)).ShouldHaveSingleItem().Remaining.ShouldBe(1);
        (await App.Expenses.ListAsync(S.EventId)).ShouldHaveSingleItem().PictureIds.ShouldBeEmpty();

        (await pictures.ProcessPendingAsync(S.EventId, expenseId)).ShouldBe(0);
        (await pictures.ProcessPendingAsync(S.EventId, expenseId)).ShouldBe(0);
        var pictureId = (await App.Expenses.ListAsync(S.EventId)).ShouldHaveSingleItem().PictureIds.ShouldHaveSingleItem();
        (await pictures.GetAsync(pictureId, thumbnail: false)).ShouldBe(Image);
        (await pictures.GetAsync(pictureId, thumbnail: true)).ShouldBe(Thumbnail);
        (await pictures.ListPendingAsync(S.EventId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Failed_and_successful_operations_are_independent_and_discard_removes_only_pending_work()
    {
        App.LogInAs(S.BoUser);
        var expenseId = await AddExpenseAsync();
        var pictures = App.Get<ExpensePictureService>();
        var removedId = await pictures.AddAsync(S.EventId, expenseId, Image, Thumbnail);
        await App.Expenses.UpdateWithPicturesAsync(
            S.EventId,
            expenseId,
            new ExpenseInput("Rettet", 100m, AppHarness.Today, S.Person("Bo"), [S.Person("Bo")]),
            new ExpenseAttachmentChanges([removedId],
            [
                new NewPictureData([1, 2, 3, 4], Thumbnail),
                new NewPictureData(Image, Thumbnail),
            ]));

        (await pictures.ProcessPendingAsync(S.EventId, expenseId)).ShouldBe(1);
        (await pictures.ProcessPendingAsync(S.EventId, expenseId)).ShouldBe(1);
        var expense = (await App.Expenses.ListAsync(S.EventId)).ShouldHaveSingleItem();
        expense.Description.ShouldBe("Rettet");
        expense.PictureIds.ShouldHaveSingleItem().ShouldNotBe(removedId);
        (await pictures.GetAsync(removedId, thumbnail: false)).ShouldBeNull();

        (await pictures.DiscardPendingAsync(S.EventId, expenseId)).ShouldBe(1);
        (await pictures.ListPendingAsync(S.EventId)).ShouldBeEmpty();
        expense = (await App.Expenses.ListAsync(S.EventId)).ShouldHaveSingleItem();
        expense.PictureIds.ShouldHaveSingleItem().ShouldNotBe(removedId);
    }

    [Fact]
    public async Task Locked_event_keeps_pending_upload_for_later_retry()
    {
        App.LogInAs(S.BoUser);
        var input = new ExpenseInput("Kvittering", 100m, AppHarness.Today, S.Person("Bo"), [S.Person("Bo")]);
        var expenseId = await App.Expenses.AddWithPicturesAsync(
            S.EventId, input, new ExpenseAttachmentChanges([], [new NewPictureData(Image, Thumbnail)]));
        var pictures = App.Get<ExpensePictureService>();
        App.LogInAs(S.AnnaUser);
        await App.Events.CloseAsync(S.EventId);

        App.LogInAs(S.BoUser);
        (await pictures.ProcessPendingAsync(S.EventId, expenseId)).ShouldBe(1);
        (await pictures.ListPendingAsync(S.EventId)).ShouldHaveSingleItem().Remaining.ShouldBe(1);

        App.LogInAs(S.AnnaUser);
        await App.Events.ReopenAsync(S.EventId);
        App.LogInAs(S.BoUser);
        (await pictures.ProcessPendingAsync(S.EventId, expenseId)).ShouldBe(0);
        (await App.Expenses.ListAsync(S.EventId)).ShouldHaveSingleItem().PictureIds.ShouldHaveSingleItem();
    }

    private async Task<Guid> AddExpenseAsync() =>
        await App.Expenses.AddAsync(
            S.EventId,
            new ExpenseInput("Indkøb", 100m, AppHarness.Today, S.Person("Bo"), [S.Person("Bo")]));
}
