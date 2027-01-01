using Bunit;
using FamilyExpenses.Web.Components.UI;

namespace FamilyExpenses.Web.Tests;

public sealed class RefreshStateTests : MudTestContext
{
    [Fact]
    public async Task Refresh_keeps_existing_content_visible_and_failure_keeps_it_with_retry()
    {
        var first = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var third = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fourth = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = new Queue<Task<string>>([first.Task, second.Task, third.Task, fourth.Task]);
        var cut = Render<Components.RefreshProbe>(p => p.Add(x => x.Read, () => reads.Dequeue()));
        await cut.InvokeAsync(() => { first.SetResult("Første"); return Task.CompletedTask; });
        cut.WaitForAssertion(() => cut.Find("[data-testid=value]").TextContent.ShouldBe("Første"));

        var refreshing = cut.InvokeAsync(async () => await cut.Instance.ReloadAsync());
        cut.Render();
        cut.Find("[data-testid=value]").TextContent.ShouldBe("Første");
        cut.Instance.State.ShouldBe(PageReadState.Refreshing);
        await cut.InvokeAsync(() => { second.SetResult("Anden"); return Task.CompletedTask; });
        await refreshing;
        cut.Render();
        cut.Instance.State.ShouldBe(PageReadState.Ready);
        cut.Find("[data-testid=value]").TextContent.ShouldBe("Anden");
        cut.Instance.State.ShouldBe(PageReadState.Ready);

        var failing = cut.InvokeAsync(async () => await cut.Instance.ReloadAsync());
        await cut.InvokeAsync(() => { third.SetException(new IOException("Database unavailable")); return Task.CompletedTask; });
        await failing;
        cut.Render();
        cut.Find("[data-testid=value]").TextContent.ShouldBe("Anden");
        cut.Instance.State.ShouldBe(PageReadState.RefreshFailed);
        cut.Markup.ShouldContain("De seneste oplysninger kunne ikke hentes. De viste tal kan være forældede.");

        cut.FindAll("button").Single(button => button.TextContent.Contains("Prøv igen")).Click();
        await cut.InvokeAsync(() => { fourth.SetResult("Tredje"); return Task.CompletedTask; });
        cut.Render();
        cut.Find("[data-testid=value]").TextContent.ShouldBe("Tredje");
        cut.Instance.State.ShouldBe(PageReadState.Ready);
        cut.Markup.ShouldNotContain("De seneste oplysninger kunne ikke hentes.");
    }
}
