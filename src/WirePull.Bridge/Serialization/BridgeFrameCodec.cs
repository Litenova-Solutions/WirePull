using System.Buffers.Binary;
using System.Text.Json;
using WirePull.Bridge.Abstractions.Models;

namespace WirePull.Bridge.Serialization;

/// <summary>
///     Length-prefixed (4-byte little-endian) UTF-8 JSON framing shared by both Unix domain socket IPC and Chromium Native Messaging.
/// </summary>
internal static class BridgeFrameCodec
{
    /// <summary>Maximum allowed frame length (1 MiB, matching Chromium's Native Messaging host limit).</summary>
    public const int MaxFrameBytes = 1024 * 1024;

    /// <summary>Reads one length-prefixed <see cref="BridgeRequest"/> from <paramref name="stream"/>, returning <see langword="null"/> on clean EOF.</summary>
    /// <param name="stream">Source binary stream.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Decoded request, or <see langword="null"/> on EOF or malformed input.</returns>
    public static async ValueTask<BridgeRequest?> ReadRequestAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[]? payload = await ReadFramePayloadAsync(stream, cancellationToken).ConfigureAwait(false);
        if (payload is null)
        {
            return null;
        }

        BridgeRequestDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize(payload, BridgeJsonContext.Default.BridgeRequestDto);
        }
        catch (JsonException)
        {
            return null;
        }

        if (dto is null)
        {
            return null;
        }

        return ToModel(dto);
    }

    /// <summary>Writes one length-prefixed <see cref="BridgeRequest"/> to <paramref name="stream"/>.</summary>
    /// <param name="stream">Destination binary stream.</param>
    /// <param name="request">Request envelope to encode.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once flushed.</returns>
    public static ValueTask WriteRequestAsync(Stream stream, BridgeRequest request, CancellationToken cancellationToken)
    {
        BridgeRequestDto dto = FromModel(request);
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(dto, BridgeJsonContext.Default.BridgeRequestDto);
        return WriteFramePayloadAsync(stream, payload, cancellationToken);
    }

    /// <summary>Reads one length-prefixed <see cref="BridgeResponse"/> from <paramref name="stream"/>.</summary>
    /// <param name="stream">Source binary stream.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Decoded response, or <see langword="null"/> on EOF or malformed input.</returns>
    public static async ValueTask<BridgeResponse?> ReadResponseAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[]? payload = await ReadFramePayloadAsync(stream, cancellationToken).ConfigureAwait(false);
        if (payload is null)
        {
            return null;
        }

        try
        {
            BridgeResponseDto? dto = JsonSerializer.Deserialize(payload, BridgeJsonContext.Default.BridgeResponseDto);
            if (dto is null)
            {
                return null;
            }

            return new BridgeResponse
            {
                Accepted = dto.Accepted,
                Message = dto.Message,
                AddedCount = dto.AddedCount,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes one length-prefixed <see cref="BridgeResponse"/> to <paramref name="stream"/>.</summary>
    /// <param name="stream">Destination binary stream.</param>
    /// <param name="response">Response envelope to encode.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once flushed.</returns>
    public static ValueTask WriteResponseAsync(Stream stream, BridgeResponse response, CancellationToken cancellationToken)
    {
        BridgeResponseDto dto = new()
        {
            Accepted = response.Accepted,
            Message = response.Message,
            AddedCount = response.AddedCount,
        };
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(dto, BridgeJsonContext.Default.BridgeResponseDto);
        return WriteFramePayloadAsync(stream, payload, cancellationToken);
    }

    /// <summary>Reads a 4-byte little-endian length header followed by exact payload bytes.</summary>
    /// <param name="stream">Source stream.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Frame payload bytes, or <see langword="null"/> on EOF or oversized frame.</returns>
    private static async ValueTask<byte[]?> ReadFramePayloadAsync(Stream stream, CancellationToken cancellationToken)
    {
        byte[] header = new byte[4];
        int headerRead = await ReadExactOrEofAsync(stream, header, cancellationToken).ConfigureAwait(false);
        if (headerRead == 0)
        {
            return null;
        }

        if (headerRead < 4)
        {
            return null;
        }

        uint length = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (length == 0 || length > MaxFrameBytes)
        {
            return null;
        }

        byte[] payload = new byte[length];
        int payloadRead = await ReadExactOrEofAsync(stream, payload, cancellationToken).ConfigureAwait(false);
        return payloadRead == (int)length ? payload : null;
    }

    /// <summary>Writes a 4-byte little-endian length prefix followed by <paramref name="payload"/> and flushes.</summary>
    /// <param name="stream">Destination stream.</param>
    /// <param name="payload">Serialized UTF-8 JSON bytes.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once flushed.</returns>
    private static async ValueTask WriteFramePayloadAsync(Stream stream, byte[] payload, CancellationToken cancellationToken)
    {
        byte[] header = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(header, (uint)payload.Length);
        await stream.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellationToken).ConfigureAwait(false);
        await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads until <paramref name="buffer"/> is full or the stream reaches EOF.</summary>
    /// <param name="stream">Source stream.</param>
    /// <param name="buffer">Target buffer.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Total bytes read.</returns>
    private static async ValueTask<int> ReadExactOrEofAsync(Stream stream, byte[] buffer, CancellationToken cancellationToken)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                return total;
            }

            total += read;
        }

        return total;
    }

    /// <summary>Converts a deserialized <see cref="BridgeRequestDto"/> into a normalized <see cref="BridgeRequest"/>.</summary>
    /// <param name="dto">Wire DTO.</param>
    /// <returns>Normalized request model.</returns>
    private static BridgeRequest ToModel(BridgeRequestDto dto)
    {
        List<BridgeUrlItem> items = [];
        if (dto.Items is not null)
        {
            for (int i = 0; i < dto.Items.Count; i++)
            {
                BridgeUrlItemDto item = dto.Items[i];
                if (!string.IsNullOrWhiteSpace(item.Url))
                {
                    items.Add(new BridgeUrlItem
                    {
                        Url = item.Url.Trim(),
                        FileName = item.FileName,
                        Referer = item.Referer,
                        Cookies = item.Cookies,
                        UserAgent = item.UserAgent,
                        DestinationDirectory = item.DestinationDirectory,
                        PromptUser = item.PromptUser,
                    });
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.Url))
        {
            items.Add(new BridgeUrlItem
            {
                Url = dto.Url.Trim(),
                FileName = dto.FileName,
                Referer = dto.Referer,
                Cookies = dto.Cookies,
                UserAgent = dto.UserAgent,
                PromptUser = dto.PromptUser,
            });
        }

        return new BridgeRequest
        {
            Command = string.IsNullOrWhiteSpace(dto.Command) ? "add" : dto.Command.Trim().ToLowerInvariant(),
            Items = items,
            ActivateWindow = dto.ActivateWindow,
        };
    }

    /// <summary>Converts a <see cref="BridgeRequest"/> into its wire <see cref="BridgeRequestDto"/>.</summary>
    /// <param name="request">Domain request model.</param>
    /// <returns>Wire DTO.</returns>
    private static BridgeRequestDto FromModel(BridgeRequest request)
    {
        List<BridgeUrlItemDto> items = new(request.Items.Count);
        for (int i = 0; i < request.Items.Count; i++)
        {
            BridgeUrlItem item = request.Items[i];
            items.Add(new BridgeUrlItemDto
            {
                Url = item.Url,
                FileName = item.FileName,
                Referer = item.Referer,
                Cookies = item.Cookies,
                UserAgent = item.UserAgent,
                DestinationDirectory = item.DestinationDirectory,
                PromptUser = item.PromptUser,
            });
        }

        return new BridgeRequestDto
        {
            Command = request.Command,
            ActivateWindow = request.ActivateWindow,
            Items = items,
        };
    }
}
