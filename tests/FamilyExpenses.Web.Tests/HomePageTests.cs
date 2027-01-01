using Bunit;
using Bunit.TestDoubles;
using FamilyExpenses.Application.Abstractions;
using FamilyExpenses.Application.Common;
using FamilyExpenses.Application.Events;
using FamilyExpenses.Web.Components.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FamilyExpenses.Web.Tests;

public sealed class HomePageTests : MudTestContext
{
    private readonly BunitAuthorizationContext _auth;

    public HomePageTests()
    {
        _auth = AddAuthorization();
        Services.AddSingleton<IUnitOfWorkFactory>(new EmptyUnitOfWorkFactory());
        Services.AddSingleton<ICurrentUser>(new StaticCurrentUser("anna"));
        Services.AddSingleton<IUserDirectory>(new EmptyUserDirectory());
        Services.AddScoped<EventService>();
    }

    [Fact]
    public void Anonymous_visitor_sees_intro_and_login()
    {
        var cut = Render<Home>();

        cut.Find("h3").TextContent.ShouldBe("Del turen – ikke regnestykket");
        cut.Markup.ShouldContain("børn 0,5");
        cut.Find("img.fe-hero-image").GetAttribute("alt").ShouldNotBeNullOrWhiteSpace();
        cut.Find("a[href='Account/Login']").TextContent.ShouldContain("Log ind");
    }

    [Fact]
    public void Logged_in_user_without_events_is_told_how_to_start()
    {
        _auth.SetAuthorized("Anna");

        var cut = Render<Home>();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Ingen ture endnu"));
        cut.Markup.ShouldContain("Ny begivenhed");
    }

    [Fact]
    public void Failed_load_shows_an_error_and_retry_renders_the_empty_state()
    {
        _auth.SetAuthorized("Anna");
        var events = new EmptyUnitOfWorkFactory(read => read == 1 ? new IOException("Database unavailable") : null);
        Services.RemoveAll<IUnitOfWorkFactory>();
        Services.AddSingleton<IUnitOfWorkFactory>(events);

        var cut = Render<Home>();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.ShouldContain("Oplysningerne kunne ikke hentes.");
            cut.Markup.ShouldNotContain("Ingen ture endnu");
            cut.Markup.ShouldNotContain("0,00 kr.");
        });
        cut.FindAll("button").Single(button => button.TextContent.Contains("Prøv igen")).Click();
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Ingen ture endnu"));
        events.ReadCount.ShouldBe(2);
    }

    [Fact]
    public void Missing_event_offers_a_way_back_instead_of_an_endless_spinner()
    {
        _auth.SetAuthorized("Anna");
        Services.RemoveAll<IUnitOfWorkFactory>();
        Services.AddSingleton<IUnitOfWorkFactory>(
            new EmptyUnitOfWorkFactory(_ => new NotFoundException("Begivenheden findes ikke.")));

        var cut = Render<Home>();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Siden findes ikke, eller du har ikke adgang."));
        cut.Find("a[href='/']").TextContent.ShouldContain("Tilbage til mine begivenheder");
        cut.FindAll("button").ShouldNotContain(button => button.TextContent.Contains("Prøv igen"));
    }
}
