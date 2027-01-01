using Bunit;
using FamilyExpenses.Application.Abstractions;
using FamilyExpenses.Application.Events;
using FamilyExpenses.Application.Expenses;
using FamilyExpenses.Domain.Events;
using FamilyExpenses.Web.Components.UI;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;

namespace FamilyExpenses.Web.Tests;

public sealed class ExpenseDialogTests : MudTestContext
{
    private static readonly DateOnly Today = new(2026, 7, 1);
    private static readonly ParticipantDto Anna = new(Guid.NewGuid(), "Anna", ParticipantType.Adult, 1m);
    private static readonly ParticipantDto Alma = new(Guid.NewGuid(), "Alma", ParticipantType.Child, 0.5m);
    private static readonly ParticipantDto Bo = new(Guid.NewGuid(), "Bo", ParticipantType.Adult, 1m);
    private static readonly HouseholdDto A = new(Guid.NewGuid(), "Familie A", HouseholdKind.Family, 1.5m, [Anna, Alma], []);
    private static readonly HouseholdDto B = new(Guid.NewGuid(), "Familie B", HouseholdKind.Family, 1m, [Bo], []);

    [Fact]
    public void Photo_and_scan_controls_keep_focusable_file_inputs_and_show_the_split()
    {
        RegisterReceipt(available: true);
        var model = Model(100m);

        var cut = Show(model);

        var scan = cut.Find("[data-testid=scan-receipt] input[type=file]");
        scan.HasAttribute("hidden").ShouldBeFalse();
        scan.HasAttribute("tabindex").ShouldBeFalse();
        scan.GetAttribute("aria-label").ShouldBe("Udfyld fra kvittering");
        scan.GetAttribute("accept").ShouldBe("image/*");

        var photos = cut.Find("label.fe-picture-add input[type=file]");
        photos.HasAttribute("hidden").ShouldBeFalse();
        photos.HasAttribute("multiple").ShouldBeTrue();
        photos.GetAttribute("aria-label").ShouldBe("Tilføj billeder");
        cut.FindAll(".fe-split-preview dd").Select(amount => amount.TextContent).ShouldBe(["60,00 kr.", "40,00 kr."]);
        cut.Find(".fe-split-preview").GetAttribute("aria-live").ShouldBe("polite");
        cut.Markup.ShouldContain("5 af 5 pladser ledige");
    }

    [Fact]
    public void Invalid_form_keeps_the_dialog_open_and_shows_an_accessible_error_summary()
    {
        RegisterReceipt(available: false);
        var model = Model(0m);
        model.Description = "";
        var cut = Show(model);

        cut.FindAll("button").Single(button => button.TextContent.Contains("Gem")).Click();

        cut.WaitForAssertion(() =>
        {
            cut.Markup.ShouldContain("Skriv hvad udgiften var til.");
            cut.Markup.ShouldContain("Beløbet skal være større end 0.");
            cut.Find(".fe-error-summary").HasAttribute("tabindex").ShouldBeTrue();
            cut.FindAll("input[type=file]").Count.ShouldBe(1);
        });
    }

    [Fact]
    public void Selecting_more_photos_than_remaining_is_rejected_without_closing_the_form()
    {
        RegisterReceipt(available: false);
        var model = Model(100m);
        var cut = Show(model);
        var photos = cut.FindComponents<InputFile>().ShouldHaveSingleItem();
        photos.UploadFiles(Enumerable.Range(0, ExpensePicture.MaxPerExpense + 1)
            .Select(i => InputFileContent.CreateFromBinary([1], $"billede-{i}.jpg", null, "image/jpeg")).ToArray());

        cut.WaitForAssertion(() =>
        {
            cut.Markup.ShouldContain("Du valgte 6 billeder, men der er kun plads til 5.");
            model.PictureCount.ShouldBe(0);
            cut.FindAll("input[type=file]").Count.ShouldBe(1);
        });
    }

    [Fact]
    public void Photo_picker_disappears_when_all_five_slots_are_used()
    {
        RegisterReceipt(available: false);
        var model = Model(100m);
        for (var i = 0; i < ExpensePicture.MaxPerExpense; i++)
        {
            model.AddPicture(new NewPicture([1], [2]));
        }

        var cut = Show(model);

        cut.FindAll("label.fe-picture-add").ShouldBeEmpty();
        cut.Markup.ShouldContain("0 af 5 pladser ledige");
    }

    private static ExpenseFormModel Model(decimal amount) =>
        new([A, B], Today, Anna.Id) { Amount = amount };

    private void RegisterReceipt(bool available)
    {
        Services.AddSingleton<ICurrentUser>(new StaticCurrentUser("anna"));
        Services.AddSingleton<IReceiptReader>(new StubReceiptReader(available));
        Services.AddScoped<ReceiptService>();
    }

    private IRenderedComponent<MudDialogProvider> Show(ExpenseFormModel model)
    {
        var cut = Render<MudDialogProvider>();
        var dialogs = Services.GetRequiredService<IDialogService>();
        cut.InvokeAsync(() => dialogs.ShowAsync<ExpenseDialog>("Tilføj udgift",
            new DialogParameters<ExpenseDialog> { { d => d.Model, model } }));
        cut.WaitForAssertion(() => cut.FindAll("button").ShouldContain(button => button.TextContent.Contains("Gem")));
        return cut;
    }

    private sealed class StubReceiptReader(bool available) : IReceiptReader
    {
        public bool IsAvailable => available;

        public Task<ReceiptReading?> ReadAsync(byte[] jpeg, CancellationToken cancellationToken = default) =>
            Task.FromResult<ReceiptReading?>(null);
    }
}
