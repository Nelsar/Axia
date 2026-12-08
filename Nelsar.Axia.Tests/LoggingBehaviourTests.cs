using System.Collections.Concurrent;
using MediatR;
using Microsoft.Extensions.Logging;
using Nelsar.Axia.Application.Common.Behaviours;
using Nelsar.Axia.Contracts.Exceptions;
using Nelsar.Axia.Domain.Exceptions;

namespace Nelsar.Axia.Tests;

/// <summary>
/// How a use case that did not finish is logged: a refusal as a warning that gives its reason, a
/// fault as an error with its stack trace. A permission refusal used to land with the faults, so
/// every request refused for want of a permission put an error and a stack trace in the log.
/// </summary>
public class LoggingBehaviourTests
{
    private sealed record SomeRequest;

    public static TheoryData<Exception> Refusals() =>
    [
        new DomainNotFoundException("No such entry."),
        new PermissionDeniedException("You are not permitted to perform this operation."),
        new NotAuthenticatedException("Authentication is required for this operation."),
    ];

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task ARefusal_IsAWarningWithItsReason(Exception refusal)
    {
        var (entry, thrown) = await Run(refusal);

        Assert.Same(refusal, thrown);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Null(entry.Exception);
        Assert.Contains(refusal.Message, entry.Message);
    }

    [Fact]
    public async Task AFault_IsAnErrorWithItsException()
    {
        var fault = new InvalidOperationException("Something broke.");

        var (entry, thrown) = await Run(fault);

        Assert.Same(fault, thrown);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(fault, entry.Exception);
    }

    private static async Task<(Entry Entry, Exception Thrown)> Run(Exception failure)
    {
        var logger = new ListLogger();
        var behaviour = new LoggingBehaviour<SomeRequest, int>(logger);

        var thrown = await Assert.ThrowsAnyAsync<Exception>(
            () => behaviour.Handle(new SomeRequest(), _ => throw failure, CancellationToken.None));

        // The debug line that the use case started comes first; the outcome is the last line.
        return (logger.Entries[^1], thrown);
    }

    private sealed record Entry(LogLevel Level, string Message, Exception? Exception);

    private sealed class ListLogger : ILogger<LoggingBehaviour<SomeRequest, int>>
    {
        private readonly ConcurrentQueue<Entry> _entries = new();

        public IReadOnlyList<Entry> Entries => [.. _entries];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => _entries.Enqueue(new Entry(logLevel, formatter(state, exception), exception));
    }
}
