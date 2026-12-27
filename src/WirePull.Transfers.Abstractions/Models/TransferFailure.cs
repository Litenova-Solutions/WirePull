namespace WirePull.Transfers.Abstractions.Models;

/// <summary>
///     Structured error outcome attached to a failed <see cref="DownloadSnapshot"/>.
/// </summary>
public sealed class TransferFailure
{
    /// <summary>
    ///     Stable machine-readable failure category.
    /// </summary>
    public required TransferFailureCode Code { get; init; }

    /// <summary>
    ///     Plain-language diagnostic message suitable for UI display and logs.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    ///     HTTP status code returned by the remote server when <see cref="Code"/> is <see cref="TransferFailureCode.HttpError"/>.
    /// </summary>
    public int? HttpStatusCode { get; init; }

    /// <summary>
    ///     Indicates whether retrying or resuming this download may succeed without changing the request.
    /// </summary>
    public bool IsRetryable { get; init; }
}
