using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Nelsar.Axia.Application.Services;
using Nelsar.Axia.Contracts.Common;
using Nelsar.Axia.Contracts.Modules;
using Nelsar.Axia.Contracts.Requests;
using Nelsar.Axia.Contracts.Responses;
using Nelsar.Axia.Infrastructure.BackgroundServices;
using Nelsar.Axia.Infrastructure.Identity;

namespace Nelsar.Axia.Tests;

/// <summary>
/// What a queued job's state says once the worker is done with it.
///
/// A job whose every row was attempted is <c>completed</c>, even when some rows failed; those
/// show in the failed count and in their own results. <c>failed</c> is kept for a job that did
/// not run to the end. Any failed row used to make the whole job <c>failed</c>, so "two of three
/// created" read exactly like a job that never ran, against what docs/api.md promises.
/// </summary>
public class BulkJobOutcomeTests
{
    private static readonly List<BulkUserRequest> ThreeRows =
    [
        new BulkUserRequest { Email = "one@example.org", Name = "One", Password = "P@ssw0rd!" },
        new BulkUserRequest { Email = "two@example.org", Name = "Two", Password = "P@ssw0rd!" },
        new BulkUserRequest { Email = "taken@example.org", Name = "Taken", Password = "P@ssw0rd!" }
    ];

    /// <summary>Runs one job through the real worker, with the users module answering as given.</summary>
    private static async Task<BulkUserJob> Run(Action<Mock<IUsersModule>> setup)
    {
        var services = new ServiceCollection();
        services.AddScoped<LdapProviderScope>();
        services.AddScoped<BackgroundPrincipal>();
        services.AddScoped<IUsersModule>(_ =>
        {
            var users = new Mock<IUsersModule>();
            setup(users);
            return users.Object;
        });

        var queue = new InMemoryBulkJobQueue();
        var worker = new BulkUserBackgroundService(
            queue,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<BulkUserBackgroundService>.Instance);

        var job = new BulkUserJob { Requests = [.. ThreeRows], RequestedBy = "admin@example.org" };

        await worker.StartAsync(CancellationToken.None);
        try
        {
            await queue.EnqueueAsync(job);

            // Bounded so a worker that never finishes fails the test rather than hanging it.
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (job.CompletedAt is null && DateTime.UtcNow < deadline)
                await Task.Delay(20);

            Assert.True(job.CompletedAt is not null, "The worker never finished the job.");
            return job;
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task AJobWithAFailedRow_IsCompleted()
    {
        var job = await Run(users => users
            .Setup(x => x.ProcessQueuedBulkAsync(It.IsAny<IEnumerable<BulkUserRequest>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BulkOperationResponse<BulkUserResult>
            {
                Items =
                [
                    new BulkUserResult { Email = "one@example.org", Status = BulkOperationStatus.Completed },
                    new BulkUserResult { Email = "two@example.org", Status = BulkOperationStatus.Completed },
                    new BulkUserResult { Email = "taken@example.org", Status = BulkOperationStatus.Failed, Message = "User already exists." }
                ],
                CompletedCount = 2,
                FailedCount = 1
            }));

        Assert.Equal(BulkJobState.Completed, job.State);
        Assert.Equal(BulkOperationStatus.Failed, job.Results.Single(r => r.Email == "taken@example.org").Status);
        Assert.Null(job.ErrorMessage);
    }

    [Fact]
    public async Task AJobWhoseRowsAllFailed_IsStillCompleted()
    {
        // Each row was tried and answered for. That is a finished job with bad rows, not a job
        // that did not run.
        var job = await Run(users => users
            .Setup(x => x.ProcessQueuedBulkAsync(It.IsAny<IEnumerable<BulkUserRequest>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BulkOperationResponse<BulkUserResult>
            {
                Items = ThreeRows.Select(r => new BulkUserResult { Email = r.Email, Status = BulkOperationStatus.Failed }).ToList(),
                FailedCount = 3
            }));

        Assert.Equal(BulkJobState.Completed, job.State);
    }

    [Fact]
    public async Task AJobThatCouldNotRun_IsFailed()
    {
        var job = await Run(users => users
            .Setup(x => x.ProcessQueuedBulkAsync(It.IsAny<IEnumerable<BulkUserRequest>?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("The directory is gone.")));

        Assert.Equal(BulkJobState.Failed, job.State);
        Assert.NotNull(job.ErrorMessage);

        // The real exception stays in the server log; clients get the generic text.
        Assert.DoesNotContain("directory is gone", job.ErrorMessage);
    }
}
