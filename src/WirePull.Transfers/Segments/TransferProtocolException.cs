using WirePull.Transfers.Abstractions.Models;

namespace WirePull.Transfers.Segments;

/// <summary>
///     Internal exception mapping structured HTTP or resume-validation errors directly to a <see cref="TransferFailure"/>.
/// </summary>
internal sealed class TransferProtocolException : Exception
{
    /// <summary>Initializes a protocol exception carrying structured failure metadata.</summary>
    /// <param name="code">Stable failure code.</param>
    /// <param name="message">Diagnostic message.</param>
    /// <param name="httpStatusCode">Optional HTTP status code.</param>
    /// <param name="isRetryable">Whether retrying may succeed.</param>
    public TransferProtocolException(TransferFailureCode code, string message, int? httpStatusCode, bool isRetryable)
        : base(message)
    {
        Code = code;
        HttpStatusCode = httpStatusCode;
        IsRetryable = isRetryable;
    }

    /// <summary>Machine-readable failure code.</summary>
    public TransferFailureCode Code { get; }

    /// <summary>Optional HTTP status code returned by the remote host.</summary>
    public int? HttpStatusCode { get; }

    /// <summary>Indicates whether transient retries are permitted.</summary>
    public bool IsRetryable { get; }

    /// <summary>Converts this exception into a public <see cref="TransferFailure"/> model.</summary>
    /// <returns>Structured transfer failure.</returns>
    public TransferFailure ToFailure()
        => new()
        {
            Code = Code,
            Message = Message,
            HttpStatusCode = HttpStatusCode,
            IsRetryable = IsRetryable,
        };
}
