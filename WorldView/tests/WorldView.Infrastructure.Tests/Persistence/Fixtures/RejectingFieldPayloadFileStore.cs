using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WorldView.Application.Abstractions;

namespace WorldView.Infrastructure.Tests.Persistence.Fixtures;

/// <summary>
/// Rejecting test double for SQLite-Blob-only application tests. Any attempted managed-file
/// read or write fails immediately, proving that those scenarios do not depend on disk.
/// </summary>
internal sealed class RejectingFieldPayloadFileStore : IFieldPayloadFileStore
{
    public string RootPath => Path.GetTempPath();

    public Task<FieldPayloadFilePutResult> PutAsync(
        Stream content,
        CancellationToken cancellationToken = default) =>
        Task.FromException<FieldPayloadFilePutResult>(
            new InvalidOperationException("This test must not publish a managed Field Payload file."));

    public Task<Stream?> OpenReadAsync(
        string contentHash,
        CancellationToken cancellationToken = default) =>
        Task.FromException<Stream?>(
            new InvalidOperationException("This test must not read a managed Field Payload file."));

    public bool Exists(string contentHash) => false;

    public IReadOnlyList<string> ListContentHashes() => Array.Empty<string>();

    public int CleanupStagingFiles() => 0;

    public bool Delete(string contentHash) => false;
}
