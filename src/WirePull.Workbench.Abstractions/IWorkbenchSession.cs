using WirePull.Catalog.Abstractions.Models;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Transfers.Abstractions.Primitives;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Workbench.Abstractions;

/// <summary>
///     OS-agnostic UI state machine coordinating download list filtering, selection, batch URL entry, inspector telemetry, and catalog persistence.
/// </summary>
public interface IWorkbenchSession
{
    /// <summary>Raised whenever visual state changes and the host should repaint.</summary>
    event Action? Changed;

    /// <summary>Raised once when an active transfer transitions to <see cref="TransferStatus.Completed"/>.</summary>
    event Action<DownloadSnapshot>? DownloadCompleted;

    /// <summary>Raised once when an active transfer transitions to <see cref="TransferStatus.Failed"/>.</summary>
    event Action<DownloadSnapshot>? DownloadFailed;

    /// <summary>Currently visible filtered download rows.</summary>
    IReadOnlyList<DownloadRowView> VisibleRows { get; }

    /// <summary>Currently selected download snapshot, or <see langword="null"/> when none is selected.</summary>
    DownloadSnapshot? SelectedDownload { get; }

    /// <summary>Active sidebar filter category.</summary>
    DownloadFilter ActiveFilter { get; }

    /// <summary>Category counts and aggregate transfer metrics.</summary>
    FilterCountSummary Summary { get; }

    /// <summary>Current search filter text.</summary>
    string SearchQuery { get; }

    /// <summary>Whether keyboard input is currently focused on the search filter bar.</summary>
    bool IsSearchFocused { get; }

    /// <summary>Whether the left Views sidebar is visible.</summary>
    bool IsSidebarVisible { get; }

    /// <summary>Whether the bottom transfer Inspector panel is visible.</summary>
    bool IsInspectorVisible { get; }

    /// <summary>Active color theme.</summary>
    UiThemeKind Theme { get; }

    /// <summary>Active modal dialog kind.</summary>
    WorkbenchDialogKind ActiveDialog { get; }

    /// <summary>Current projection of the Add URLs dialog.</summary>
    AddUrlsDialogView AddDialog { get; }

    /// <summary>Current user settings.</summary>
    WirePullSettings Settings { get; }

    /// <summary>Transient status message displayed in the footer bar.</summary>
    string StatusNotice { get; }

    /// <summary>Whether at least one download is actively probing, downloading, or queued.</summary>
    bool HasActiveDownloads { get; }

    /// <summary>Changes the active sidebar filter.</summary>
    /// <param name="filter">Target filter category.</param>
    void SetFilter(DownloadFilter filter);

    /// <summary>Selects a specific download by identifier.</summary>
    /// <param name="id">Target download identifier.</param>
    void SelectDownload(DownloadId id);

    /// <summary>Returns the current snapshot for <paramref name="id"/> regardless of active filter or search query.</summary>
    /// <param name="id">Download identifier.</param>
    /// <returns>Current snapshot, or <see langword="null"/> if not found.</returns>
    DownloadSnapshot? GetDownload(DownloadId id);

    /// <summary>Ensures <paramref name="id"/> is visible in the main workbench list (clearing filters/search if needed) and selects it.</summary>
    /// <param name="id">Download identifier to focus.</param>
    void FocusDownload(DownloadId id);

    /// <summary>Moves selection vertically by <paramref name="delta"/> rows within <see cref="VisibleRows"/>.</summary>
    /// <param name="delta">Row step (<c>-1</c> for up, <c>+1</c> for down).</param>
    void MoveSelection(int delta);

    /// <summary>Toggles pause/resume on the currently selected download.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once the state transition finishes.</returns>
    ValueTask TogglePauseResumeSelectedAsync(CancellationToken cancellationToken = default);

    /// <summary>Toggles pause/resume on a specific download by identifier.</summary>
    /// <param name="id">Target download identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once the state transition finishes.</returns>
    ValueTask TogglePauseResumeAsync(DownloadId id, CancellationToken cancellationToken = default);

    /// <summary>Cancels a specific download and optionally removes its partial files on disk.</summary>
    /// <param name="id">Target download identifier.</param>
    /// <param name="deletePartialFiles"><see langword="true"/> to delete partial and sidecar files.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once canceled.</returns>
    ValueTask CancelDownloadAsync(DownloadId id, bool deletePartialFiles = true, CancellationToken cancellationToken = default);

    /// <summary>Pauses all currently active or queued downloads.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once all active downloads are paused.</returns>
    ValueTask PauseAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Resumes all paused or failed downloads.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once resume requests are queued.</returns>
    ValueTask ResumeAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Removes the selected download from history and optionally deletes its file on disk.</summary>
    /// <param name="deleteFile"><see langword="true"/> to delete local files too.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once removed.</returns>
    ValueTask RemoveSelectedAsync(bool deleteFile = false, CancellationToken cancellationToken = default);

    /// <summary>Clears all completed downloads from the history list without deleting downloaded files.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A value task completing once cleared.</returns>
    ValueTask ClearCompletedAsync(CancellationToken cancellationToken = default);

    /// <summary>Opens the Add URLs dialog, optionally pre-populated with <paramref name="prefillText"/>.</summary>
    /// <param name="prefillText">Optional text containing one or more URLs.</param>
    void OpenAddUrlsDialog(string? prefillText = null);

    /// <summary>Opens the About WirePull dialog.</summary>
    void OpenAboutDialog();

    /// <summary>Formats the About dialog summary for clipboard copy and updates the status notice.</summary>
    /// <returns>Plain-text About metadata summary.</returns>
    string CopyAboutInfo();

    /// <summary>Closes any open modal dialog.</summary>
    void CloseDialog();

    /// <summary>Appends text (for example from clipboard paste or drop) into the Add URLs input.</summary>
    /// <param name="text">Text to append.</param>
    void AppendAddUrlsText(string text);

    /// <summary>Inserts a single typed character into the Add URLs input.</summary>
    /// <param name="character">Character to insert.</param>
    void InsertAddUrlsChar(char character);

    /// <summary>Deletes the trailing character from the Add URLs input.</summary>
    void BackspaceAddUrls();

    /// <summary>Toggles whether downloads added via the dialog start paused.</summary>
    void ToggleAddUrlsStartPaused();

    /// <summary>Parses and enqueues all valid HTTP/HTTPS URLs currently in the Add URLs dialog.</summary>
    /// <returns>Number of downloads queued.</returns>
    int SubmitAddUrls();

    /// <summary>Accepts incoming URLs from CLI arguments, drag-and-drop, or the Chromium browser bridge.</summary>
    /// <param name="items">Incoming URL items.</param>
    /// <param name="forcePrompt"><see langword="true"/> to always open the Add URLs dialog instead of starting immediately.</param>
    /// <returns>Number of downloads started immediately (or <c>0</c> if opened in the prompt dialog).</returns>
    int AcceptExternalItems(IReadOnlyList<IncomingDownloadItem> items, bool forcePrompt = false);

    /// <summary>Accepts incoming URLs and returns the newly enqueued download identifiers.</summary>
    /// <param name="items">Incoming URL items.</param>
    /// <param name="forcePrompt"><see langword="true"/> to always open the Add URLs dialog instead of starting immediately.</param>
    /// <returns>Identifiers of downloads started immediately, or an empty list if opened in the prompt dialog.</returns>
    IReadOnlyList<DownloadId> AcceptExternalItemsWithIds(IReadOnlyList<IncomingDownloadItem> items, bool forcePrompt = false);

    /// <summary>Accepts raw dropped or pasted text, extracting all valid HTTP/HTTPS URLs.</summary>
    /// <param name="rawText">Dropped URI list or plain text.</param>
    /// <param name="startImmediately"><see langword="true"/> to start immediately; <see langword="false"/> to open the Add URLs dialog.</param>
    /// <returns>Number of URLs extracted.</returns>
    int AcceptRawTextUrls(string rawText, bool startImmediately);

    /// <summary>Focuses or toggles the inline search filter.</summary>
    /// <param name="focused">Whether search input is active.</param>
    void SetSearchFocused(bool focused);

    /// <summary>Appends a character to <see cref="SearchQuery"/>.</summary>
    /// <param name="character">Character to append.</param>
    void AppendSearchChar(char character);

    /// <summary>Removes the last character from <see cref="SearchQuery"/>.</summary>
    void BackspaceSearch();

    /// <summary>Clears <see cref="SearchQuery"/> and unfocuses search.</summary>
    void ClearSearch();

    /// <summary>Toggles sidebar visibility.</summary>
    void ToggleSidebar();

    /// <summary>Toggles bottom inspector visibility.</summary>
    void ToggleInspector();

    /// <summary>Toggles between Dark and Light themes and persists settings.</summary>
    void ToggleTheme();

    /// <summary>Sets the active theme explicitly without requiring a toggle.</summary>
    /// <param name="theme">Target theme.</param>
    /// <param name="persist">Whether to persist to <c>settings.json</c>.</param>
    void SetTheme(UiThemeKind theme, bool persist = true);

    /// <summary>Refreshes row projections from the live download engine.</summary>
    void RefreshFromEngine();

    /// <summary>Persists the current download catalog snapshot atomically to disk.</summary>
    void PersistCatalog();
}
