using Arraigo.Application;
using Arraigo.Application.Documents;

using Hangfire;

using Microsoft.Extensions.DependencyInjection;

namespace Arraigo.Infrastructure.Jobs;

/// <summary>Production queue: Hangfire with PostgreSQL storage (retries and dashboard for free).</summary>
public sealed class HangfireBackgroundJobs(IBackgroundJobClient client) : IBackgroundJobs
{
    public Task EnqueueDocumentProcessingAsync(Guid documentId)
    {
        client.Enqueue<DocumentProcessor>(p => p.ProcessAsync(documentId, CancellationToken.None));
        return Task.CompletedTask;
    }
}

/// <summary>Runs the job immediately in its own scope. Used by tests and the seed for deterministic results.</summary>
public sealed class InlineBackgroundJobs(IServiceScopeFactory scopes) : IBackgroundJobs
{
    public async Task EnqueueDocumentProcessingAsync(Guid documentId)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DocumentProcessor>().ProcessAsync(documentId, CancellationToken.None);
    }
}
