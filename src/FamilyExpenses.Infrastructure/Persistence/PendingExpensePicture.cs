using FamilyExpenses.Application.Abstractions;

namespace FamilyExpenses.Infrastructure.Persistence;

/// <summary>A committed expense's pending attachment work; image bytes leave the database only for processing.</summary>
internal sealed class PendingExpensePicture
{
    public Guid Id { get; set; }
    public Guid EventId { get; set; }
    public Guid ExpenseId { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public PendingPictureKind Kind { get; set; }
    public Guid PictureId { get; set; }
    public byte[]? Image { get; set; }
    public byte[]? Thumbnail { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
