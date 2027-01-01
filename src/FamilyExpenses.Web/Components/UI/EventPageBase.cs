using FamilyExpenses.Application.Events;
using Microsoft.AspNetCore.Components;

namespace FamilyExpenses.Web.Components.UI;

/// <summary>Base for pages under /events/{EventId}: loads the event details (and with them access).</summary>
public abstract class EventPageBase : AppComponentBase
{
    [Parameter]
    public Guid EventId { get; set; }

    [Inject]
    protected EventService Events { get; set; } = default!;

    protected EventDetails? Details { get; private set; }

    private Guid? _loadedEventId;

    protected override Task OnConcurrencyConflictAsync() => ReloadAsync();

    protected override async Task OnParametersSetAsync()
    {
        if (_loadedEventId != EventId)
        {
            _loadedEventId = EventId;
            Details = null;
            ResetReadState();
        }

        await ReloadAsync();
    }

    protected virtual Task ReloadAsync() => LoadPageAsync(() => Events.GetAsync(EventId), details => Details = details);

    protected Task LoadEventPageAsync<T>(Func<EventDetails, Task<T>> read, Action<T> publish) =>
        LoadPageAsync(async () =>
        {
            var details = await Events.GetAsync(EventId);
            return (details, data: await read(details));
        }, result =>
        {
            Details = result.details;
            publish(result.data);
        });
}
