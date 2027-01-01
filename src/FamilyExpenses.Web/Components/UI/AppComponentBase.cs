using FamilyExpenses.Application.Common;
using FamilyExpenses.Domain.Common;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace FamilyExpenses.Web.Components.UI;

/// <summary>
/// Base for interactive pages: runs service calls and turns business errors into friendly snackbars,
/// so pages contain no try/catch boilerplate.
/// </summary>
public abstract partial class AppComponentBase : ComponentBase
{
    private long _readVersion;

    [Inject]
    private ILogger<AppComponentBase> ReadLogger { get; set; } = default!;

    protected PageReadState ReadState { get; private set; }

    protected bool HasReadContent => ReadState is PageReadState.Ready or PageReadState.Refreshing or PageReadState.RefreshFailed;

    [Inject]
    protected ISnackbar Snackbar { get; set; } = default!;

    [Inject]
    protected IDialogService Dialogs { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    protected bool Busy { get; private set; }

    /// <summary>Runs a change. Returns true on success; shows <paramref name="success"/> as a snackbar.</summary>
    protected async Task<bool> RunAsync(Func<Task> action, string? success = null)
    {
        ArgumentNullException.ThrowIfNull(action);
        Busy = true;
        var conflict = false;

        // Show the busy state (disabled buttons) while the change runs, not only when it's done.
        StateHasChanged();
        try
        {
            await action();
            if (success is not null)
            {
                Snackbar.Add(success, Severity.Success);
            }

            return true;
        }
        catch (DomainException ex)
        {
            Snackbar.Add(ex.Message, Severity.Warning);
        }
        catch (ForbiddenException ex)
        {
            Snackbar.Add(ex.Message, Severity.Error);
        }
        catch (NotFoundException ex)
        {
            Snackbar.Add(ex.Message, Severity.Error);
            Navigation.NavigateTo("/");
        }
        catch (ConcurrencyConflictException ex)
        {
            Snackbar.Add(ex.Message, Severity.Warning);
            conflict = true;
        }
        finally
        {
            Busy = false;
        }

        if (conflict)
        {
            await OnConcurrencyConflictAsync();
        }

        return false;
    }

    /// <summary>Someone else saved first and nothing was changed: reload so the user retries on fresh data.</summary>
    protected virtual Task OnConcurrencyConflictAsync() => Task.CompletedTask;

    /// <summary>Publish only a complete read for the latest navigation or retry.</summary>
    protected async Task LoadPageAsync<T>(Func<Task<T>> load, Action<T> publish)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(publish);
        var refreshing = HasReadContent;
        var version = ++_readVersion;
        ReadState = refreshing ? PageReadState.Refreshing : PageReadState.Loading;
        T value;
        try
        {
            value = await load();
        }
        catch (Exception ex)
        {
            if (version == _readVersion)
            {
                ReadState = ex is ForbiddenException or NotFoundException
                    ? PageReadState.Unavailable
                    : refreshing ? PageReadState.RefreshFailed : PageReadState.Failed;
                if (ReadState is PageReadState.Failed or PageReadState.RefreshFailed)
                {
                    LogReadFailure(ReadLogger, GetType().Name, ex);
                }
            }

            return;
        }

        if (version == _readVersion)
        {
            publish(value);
            ReadState = PageReadState.Ready;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not load data for {Page}")]
    private static partial void LogReadFailure(ILogger logger, string page, Exception exception);

    protected void ResetReadState()
    {
        _readVersion++;
        ReadState = PageReadState.Loading;
    }

    protected Task<bool?> ConfirmAsync(string title, string message, string yes = "Ja") =>
        Dialogs.ShowMessageBoxAsync(title, message, yesText: yes, cancelText: "Annullér");
}
