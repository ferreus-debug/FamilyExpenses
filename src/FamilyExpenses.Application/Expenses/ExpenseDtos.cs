namespace FamilyExpenses.Application.Expenses;

/// <param name="SharedWithParticipantIds"><c>null</c> means everyone in the event right now.</param>
public sealed record ExpenseInput(
    string Description,
    decimal Amount,
    DateOnly Date,
    Guid PaidByParticipantId,
    IReadOnlyCollection<Guid>? SharedWithParticipantIds);

/// <param name="SharedWithSummary">E.g. "Alle" or "Familie A, Bo" (whole households shown by name).</param>
/// <param name="CanEdit">Whether the current user may edit or delete it (creator or administrator).</param>
/// <param name="PictureIds">Attached photos (e.g. receipts), oldest first; shown via /pictures/{id}.</param>
public sealed record ExpenseDto(
    Guid Id,
    string Description,
    decimal Amount,
    DateOnly Date,
    Guid PaidByParticipantId,
    string PaidByName,
    string PaidByHouseholdName,
    IReadOnlyList<Guid> SharedWithParticipantIds,
    string SharedWithSummary,
    string CreatedByName,
    bool CanEdit,
    IReadOnlyList<Guid> PictureIds);

public sealed record NewPictureData(byte[] Image, byte[] Thumbnail);

/// <summary>Attachment work stored with an expense change and processed later, one idempotent operation at a time.</summary>
public sealed record ExpenseAttachmentChanges(
    IReadOnlyCollection<Guid> RemovedPictureIds,
    IReadOnlyCollection<NewPictureData> NewPictures)
{
    public static ExpenseAttachmentChanges Empty { get; } = new([], []);
}

public sealed record PendingPictureBatchDto(Guid EventId, Guid ExpenseId, string Description, int Remaining);
