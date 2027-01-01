using FamilyExpenses.Application.Abstractions;
using FamilyExpenses.Application.Events;
using FamilyExpenses.Domain.Common;
using FamilyExpenses.Domain.Events;
using Microsoft.Extensions.Logging;

namespace FamilyExpenses.Application.Tests;

public sealed class ParticipantWeightLogTests : ServiceTestBase
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Changing_weight_logs_structured_values_after_save(bool extraPerson)
    {
        var log = new RecordingLogger();
        var service = new HouseholdService(App.Get<IUnitOfWorkFactory>(), App.CurrentUser, log);
        var person = S.Person(extraPerson ? "Xenia" : "Anna");
        await App.Expenses.AddAsync(S.EventId, new("Fælles", 90m, AppHarness.Today, person, null));
        await App.Expenses.AddAsync(S.EventId, new("Eget", 10m, AppHarness.Today, person, [S.Person("Bo")]));
        if (extraPerson)
        {
            await service.SetExtraPersonAsync(S.EventId, "Xenia", ParticipantType.Child);
        }
        else
        {
            await service.UpdateParticipantAsync(S.EventId, person, "Anna", ParticipantType.Child);
        }

        var entry = log.Entries.ShouldHaveSingleItem();
        entry["TripId"].ShouldBe(S.EventId);
        entry["ParticipantId"].ShouldBe(person);
        entry["OldWeight"].ShouldBe(1m);
        entry["NewWeight"].ShouldBe(0.5m);
        entry["SharedExpenseCount"].ShouldBe(1);
    }

    [Fact]
    public async Task Rename_and_rejected_weight_change_do_not_log_a_recalculation()
    {
        var log = new RecordingLogger();
        var service = new HouseholdService(App.Get<IUnitOfWorkFactory>(), App.CurrentUser, log);
        var person = S.Person("Anna");
        await App.Expenses.AddAsync(S.EventId, new("Eget", 10m, AppHarness.Today, person, [person]));
        await service.UpdateParticipantAsync(S.EventId, person, "Ann", ParticipantType.Adult);
        await Should.ThrowAsync<DomainException>(() => service.UpdateParticipantAsync(S.EventId, person, "Ann", ParticipantType.Baby));
        log.Entries.ShouldBeEmpty();
    }

    private sealed class RecordingLogger : ILogger<HouseholdService>
    {
        public List<Dictionary<string, object?>> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (state is IEnumerable<KeyValuePair<string, object?>> fields)
            {
                Entries.Add(fields.ToDictionary());
            }
        }
    }
}
