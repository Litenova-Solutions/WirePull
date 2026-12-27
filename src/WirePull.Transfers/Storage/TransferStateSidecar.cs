using System.Buffers.Binary;
using System.Text;
using WirePull.Transfers.Abstractions.Primitives;

namespace WirePull.Transfers.Storage;

/// <summary>
///     Versioned, CRC32-checksummed binary snapshot persisted to <c>.wirepull.state</c> for crash-safe pause and resume.
/// </summary>
internal sealed class TransferStateSidecar
{
    /// <summary>4-byte format signature (<c>WPL1</c>).</summary>
    private static ReadOnlySpan<byte> Magic => "WPL1"u8;

    /// <summary>Current binary schema version.</summary>
    private const ushort CurrentVersion = 1;

    /// <summary>Effective source URL used for resumed segment requests.</summary>
    public required Uri EffectiveUrl { get; init; }

    /// <summary>Total known byte size of the remote file.</summary>
    public required long TotalBytes { get; init; }

    /// <summary>Whether the remote server supports HTTP byte-range resume.</summary>
    public required bool SupportsResume { get; init; }

    /// <summary>Captured HTTP resource validator (<c>ETag</c> / <c>Last-Modified</c>).</summary>
    public required RemoteValidator Validator { get; init; }

    /// <summary>Persisted segment progress triples (<c>Start, Current, End</c>).</summary>
    public required IReadOnlyList<(long Start, long Current, long End)> Segments { get; init; }

    /// <summary>Returns the <c>.wirepull.state</c> path corresponding to <paramref name="destinationPath"/>.</summary>
    /// <param name="destinationPath">Final destination file path.</param>
    /// <returns>Absolute path to the state sidecar file.</returns>
    public static string GetSidecarPath(string destinationPath)
        => destinationPath + ".wirepull.state";

    /// <summary>Serializes and atomically writes this sidecar to <paramref name="sidecarPath"/> using a temporary file rename.</summary>
    /// <param name="sidecarPath">Target <c>.wirepull.state</c> file path.</param>
    public void WriteAtomic(string sidecarPath)
    {
        byte[] payload = Serialize();
        string tempPath = sidecarPath + ".tmp";
        string? directory = Path.GetDirectoryName(sidecarPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(tempPath, payload);
        File.Move(tempPath, sidecarPath, overwrite: true);
    }

    /// <summary>Reads and CRC32-validates a <c>.wirepull.state</c> file, returning <see langword="false"/> if missing or corrupt.</summary>
    /// <param name="sidecarPath">Path to the state sidecar file.</param>
    /// <param name="state">Parsed state when valid; otherwise <see langword="null"/>.</param>
    /// <param name="isCorrupt"><see langword="true"/> when the file existed on disk but failed signature, version, bounds, or CRC32 validation.</param>
    /// <returns><see langword="true"/> when a valid sidecar was loaded; otherwise <see langword="false"/>.</returns>
    public static bool TryRead(string sidecarPath, out TransferStateSidecar? state, out bool isCorrupt)
    {
        state = null;
        isCorrupt = false;
        if (!File.Exists(sidecarPath))
        {
            return false;
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(sidecarPath);
        }
        catch (IOException)
        {
            isCorrupt = true;
            return false;
        }

        if (bytes.Length < 4 + 2 + 2 + 8 + 4 + 4 + 8 + 4 + 4)
        {
            isCorrupt = true;
            return false;
        }

        ReadOnlySpan<byte> span = bytes;
        if (!span[..4].SequenceEqual(Magic))
        {
            isCorrupt = true;
            return false;
        }

        uint storedCrc = BinaryPrimitives.ReadUInt32LittleEndian(span[^4..]);
        uint computedCrc = Crc32Checksum.Compute(span[..^4]);
        if (storedCrc != computedCrc)
        {
            isCorrupt = true;
            return false;
        }

        ReadOnlySpan<byte> body = span[..^4];
        int offset = 4;
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(offset, 2));
        offset += 2;
        if (version != CurrentVersion)
        {
            isCorrupt = true;
            return false;
        }

        ushort flags = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(offset, 2));
        offset += 2;
        bool supportsResume = (flags & 1) != 0;

        long totalBytes = BinaryPrimitives.ReadInt64LittleEndian(body.Slice(offset, 8));
        offset += 8;

        if (!TryReadUtf8String(body, ref offset, out string? urlString)
            || string.IsNullOrEmpty(urlString)
            || !Uri.TryCreate(urlString, UriKind.Absolute, out Uri? effectiveUrl))
        {
            isCorrupt = true;
            return false;
        }

        if (!TryReadUtf8String(body, ref offset, out string? etag))
        {
            isCorrupt = true;
            return false;
        }

        if (offset + 12 > body.Length)
        {
            isCorrupt = true;
            return false;
        }

        long lastModifiedTicks = BinaryPrimitives.ReadInt64LittleEndian(body.Slice(offset, 8));
        offset += 8;
        DateTimeOffset? lastModified = lastModifiedTicks >= 0
            ? new DateTimeOffset(lastModifiedTicks, TimeSpan.Zero)
            : null;

        int segmentCount = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(offset, 4));
        offset += 4;
        if (segmentCount < 0 || segmentCount > 256 || offset + (segmentCount * 24) != body.Length)
        {
            isCorrupt = true;
            return false;
        }

        List<(long Start, long Current, long End)> segments = new(segmentCount);
        for (int i = 0; i < segmentCount; i++)
        {
            long segStart = BinaryPrimitives.ReadInt64LittleEndian(body.Slice(offset, 8));
            long segCurrent = BinaryPrimitives.ReadInt64LittleEndian(body.Slice(offset + 8, 8));
            long segEnd = BinaryPrimitives.ReadInt64LittleEndian(body.Slice(offset + 16, 8));
            offset += 24;
            if (segStart < 0 || segCurrent < segStart || segEnd < segCurrent)
            {
                isCorrupt = true;
                return false;
            }

            segments.Add((segStart, segCurrent, segEnd));
        }

        state = new TransferStateSidecar
        {
            EffectiveUrl = effectiveUrl,
            TotalBytes = totalBytes,
            SupportsResume = supportsResume,
            Validator = new RemoteValidator(string.IsNullOrEmpty(etag) ? null : etag, lastModified),
            Segments = segments,
        };
        return true;
    }

    /// <summary>Encodes the binary sidecar body and appends its trailing IEEE CRC32 checksum.</summary>
    /// <returns>Serialized byte array ready for atomic write.</returns>
    private byte[] Serialize()
    {
        byte[] urlBytes = Encoding.UTF8.GetBytes(EffectiveUrl.AbsoluteUri);
        byte[] etagBytes = string.IsNullOrEmpty(Validator.ETag) ? [] : Encoding.UTF8.GetBytes(Validator.ETag);
        int bodySize = 4 + 2 + 2 + 8 + 4 + urlBytes.Length + 4 + etagBytes.Length + 8 + 4 + (Segments.Count * 24);
        byte[] buffer = new byte[bodySize + 4];
        Span<byte> span = buffer;

        int offset = 0;
        Magic.CopyTo(span[..4]);
        offset += 4;

        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset, 2), CurrentVersion);
        offset += 2;

        BinaryPrimitives.WriteUInt16LittleEndian(span.Slice(offset, 2), SupportsResume ? (ushort)1 : (ushort)0);
        offset += 2;

        BinaryPrimitives.WriteInt64LittleEndian(span.Slice(offset, 8), TotalBytes);
        offset += 8;

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(offset, 4), urlBytes.Length);
        offset += 4;
        urlBytes.CopyTo(span.Slice(offset, urlBytes.Length));
        offset += urlBytes.Length;

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(offset, 4), etagBytes.Length);
        offset += 4;
        etagBytes.CopyTo(span.Slice(offset, etagBytes.Length));
        offset += etagBytes.Length;

        long ticks = Validator.LastModifiedUtc is { } lm ? lm.UtcTicks : -1L;
        BinaryPrimitives.WriteInt64LittleEndian(span.Slice(offset, 8), ticks);
        offset += 8;

        BinaryPrimitives.WriteInt32LittleEndian(span.Slice(offset, 4), Segments.Count);
        offset += 4;

        foreach ((long segStart, long segCurrent, long segEnd) in Segments)
        {
            BinaryPrimitives.WriteInt64LittleEndian(span.Slice(offset, 8), segStart);
            BinaryPrimitives.WriteInt64LittleEndian(span.Slice(offset + 8, 8), segCurrent);
            BinaryPrimitives.WriteInt64LittleEndian(span.Slice(offset + 16, 8), segEnd);
            offset += 24;
        }

        uint crc = Crc32Checksum.Compute(span[..bodySize]);
        BinaryPrimitives.WriteUInt32LittleEndian(span.Slice(bodySize, 4), crc);
        return buffer;
    }

    /// <summary>Reads a 32-bit length-prefixed UTF-8 string from <paramref name="body"/>.</summary>
    /// <param name="body">Source span.</param>
    /// <param name="offset">Current byte cursor updated on success.</param>
    /// <param name="value">Decoded string.</param>
    /// <returns><see langword="true"/> if bounds were valid; otherwise <see langword="false"/>.</returns>
    private static bool TryReadUtf8String(ReadOnlySpan<byte> body, ref int offset, out string? value)
    {
        value = null;
        if (offset + 4 > body.Length)
        {
            return false;
        }

        int len = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(offset, 4));
        offset += 4;
        if (len < 0 || len > 16_384 || offset + len > body.Length)
        {
            return false;
        }

        value = len == 0 ? string.Empty : Encoding.UTF8.GetString(body.Slice(offset, len));
        offset += len;
        return true;
    }
}
