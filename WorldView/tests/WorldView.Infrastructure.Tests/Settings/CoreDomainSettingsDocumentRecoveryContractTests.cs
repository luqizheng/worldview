using System;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;
using WorldView.Infrastructure.Settings;
using Xunit;

namespace WorldView.Infrastructure.Tests.Settings;

public sealed class CoreDomainSettingsDocumentRecoveryContractTests
{
    [Fact]
    public async Task ReconcileAsync_ArgumentValidationIsReturnedAsFaultedTask()
    {
        var recovery = new CoreDomainSettingsDocumentRecovery();

        // The public async API historically captures argument validation failures in its Task.
        // This call must not throw synchronously before returning the operation.
        var operation = recovery.ReconcileAsync((IPackageDatabase)null!, "unused", Guid.Empty);

        await Assert.ThrowsAsync<ArgumentNullException>(() => operation);
    }
}
