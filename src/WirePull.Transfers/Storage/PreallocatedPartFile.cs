using Microsoft.Win32.SafeHandles;

namespace WirePull.Transfers.Storage;

/// <summary>
///     Manages a single preallocated <c>.wirepull.part</c> file handle supporting lock-free concurrent positional writes and atomic finalization.
/// </summary>
internal sealed class PreallocatedPartFile : IDisposable
{
    /// <summary>Final destination path where the file is moved once complete.</summary>
    private readonly string _finalPath;

    /// <summary>Temporary partial file path (<c>.wirepull.part</c>).</summary>
    private readonly string _partPath;

    /// <summary>Open asynchronous random-access file handle.</summary>
    private SafeFileHandle? _handle;

    /// <summary>Indicates whether this file wrapper has been disposed.</summary>
    private bool _disposed;

    /// <summary>Opens or creates the <c>.wirepull.part</c> file, optionally preallocating extents for <paramref name="preallocationBytes"/>.</summary>
    /// <param name="finalPath">Final destination file path.</param>
    /// <param name="preallocationBytes">Known total byte size to preallocate, or <c>0</c> for indeterminate streams.</param>
    /// <param name="truncateExisting"><see langword="true"/> to truncate an existing partial file when starting fresh.</param>
    public PreallocatedPartFile(string finalPath, long preallocationBytes, bool truncateExisting)
    {
        _finalPath = finalPath;
        _partPath = GetPartPath(finalPath);

        string? directory = Path.GetDirectoryName(_partPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        FileMode mode = truncateExisting ? FileMode.Create : FileMode.OpenOrCreate;
        long preallocation = truncateExisting && preallocationBytes > 0 ? preallocationBytes : 0L;
        _handle = File.OpenHandle(
            _partPath,
            mode,
            FileAccess.ReadWrite,
            FileShare.Read,
            FileOptions.Asynchronous | FileOptions.RandomAccess,
            preallocationSize: preallocation);

        if (preallocationBytes > 0 && RandomAccess.GetLength(_handle) < preallocationBytes)
        {
            RandomAccess.SetLength(_handle, preallocationBytes);
        }
    }

    /// <summary>Full path to the active <c>.wirepull.part</c> file.</summary>
    public string PartPath => _partPath;

    /// <summary>Returns the <c>.wirepull.part</c> path corresponding to <paramref name="destinationPath"/>.</summary>
    /// <param name="destinationPath">Final destination file path.</param>
    /// <returns>Partial file path.</returns>
    public static string GetPartPath(string destinationPath)
        => destinationPath + ".wirepull.part";

    /// <summary>Writes <paramref name="buffer"/> at exact file offset <paramref name="fileOffset"/> without locking or seeking.</summary>
    /// <param name="buffer">Bytes to write.</param>
    /// <param name="fileOffset">Zero-based destination file offset.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once the OS write finishes.</returns>
    public ValueTask WriteAtAsync(ReadOnlyMemory<byte> buffer, long fileOffset, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed || _handle is null, this);
        return RandomAccess.WriteAsync(_handle, buffer, fileOffset, cancellationToken);
    }

    /// <summary>Flushes OS file buffers to disk for crash durability.</summary>
    public void FlushToDisk()
    {
        if (!_disposed && _handle is not null)
        {
            RandomAccess.FlushToDisk(_handle);
        }
    }

    /// <summary>Flushes, closes the handle, truncates to <paramref name="exactLength"/> when specified, and atomically moves the part file to the final destination.</summary>
    /// <param name="exactLength">Exact verified byte length to enforce before renaming, or <see langword="null"/> for indeterminate streams.</param>
    public void FinalizeAtomic(long? exactLength)
    {
        if (_handle is not null)
        {
            if (exactLength is { } length)
            {
                RandomAccess.SetLength(_handle, length);
            }

            RandomAccess.FlushToDisk(_handle);
            _handle.Dispose();
            _handle = null;
        }

        _disposed = true;
        File.Move(_partPath, _finalPath, overwrite: true);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _handle?.Dispose();
        _handle = null;
    }
}
