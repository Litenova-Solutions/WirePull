using System.Globalization;
using DirectPixels.Abstractions.Pixels;
using WirePull.Linux.Rendering;
using WirePull.Linux.Text;
using WirePull.Transfers.Abstractions.Models;
using WirePull.Workbench.Abstractions.Models;

namespace WirePull.Linux.Dialogs;

/// <summary>
///     Paints the compact focused transfer window (active progress view and in-place completion view) in LiteNova Dark and Light palettes.
/// </summary>
internal sealed class TransferDialogPainter
{
    /// <summary>FreeType glyph atlas for crisp UI and tabular monospace text.</summary>
    private readonly GlyphAtlas _glyphs;

    /// <summary>Anti-aliased rounded rectangle painter.</summary>
    private readonly RoundedRectPainter _rounded;

    /// <summary>Supersampled WirePull Twin-Wire Conduit Gate brand mark painter.</summary>
    private readonly BrandMarkPainter _brandMark = new();

    /// <summary>Initializes the compact transfer dialog painter.</summary>
    /// <param name="glyphs">Text glyph atlas.</param>
    /// <param name="rounded">Rounded rectangle helper.</param>
    public TransferDialogPainter(GlyphAtlas glyphs, RoundedRectPainter rounded)
    {
        _glyphs = glyphs;
        _rounded = rounded;
    }

    /// <summary>Paints one full frame of the compact transfer dialog for <paramref name="snapshot"/>.</summary>
    /// <param name="canvas">Target DirectPixels canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="snapshot">Live download snapshot.</param>
    /// <param name="theme">Active UI color theme.</param>
    /// <param name="scale">Active DPI scale factor.</param>
    /// <param name="hovered">Currently hovered hit target.</param>
    public void Paint(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        DownloadSnapshot snapshot,
        UiThemeKind theme,
        float scale,
        TransferDialogHitRegion hovered)
    {
        float s = Math.Clamp(scale, 0.75f, 4.0f);

        _glyphs.ConfigureScale(s);
        ThemeColors colors = ThemeColors.Resolve(theme);

        canvas.Clear(colors.PanelBackground);

        PaintTopBar(canvas, layout, snapshot, colors, s, hovered);
        PaintHeader(canvas, layout, snapshot, colors, s);

        if (snapshot.Status == TransferStatus.Completed)
        {
            PaintCompletedBody(canvas, layout, snapshot, colors, s);
        }
        else
        {
            PaintActiveBody(canvas, layout, snapshot, colors, s);
        }

        PaintFooter(canvas, layout, snapshot, colors, s, hovered);

        // Crisp 1px outer frame border for borderless Wayland window separation.
        PixelRect bounds = layout.WindowBounds;
        canvas.FillRect(0, 0, bounds.Width, 1, colors.WindowFrameBorder);
        canvas.FillRect(0, bounds.Height - 1, bounds.Width, 1, colors.WindowFrameBorder);
        canvas.FillRect(0, 0, 1, bounds.Height, colors.WindowFrameBorder);
        canvas.FillRect(bounds.Width - 1, 0, 1, bounds.Height, colors.WindowFrameBorder);
    }

    /// <summary>Paints the borderless draggable top bar with brand mark, title, and window buttons.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="snapshot">Live download snapshot.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    /// <param name="hovered">Currently hovered hit target.</param>
    private void PaintTopBar(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        DownloadSnapshot snapshot,
        ThemeColors colors,
        float s,
        TransferDialogHitRegion hovered)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));

        PixelRect bar = layout.TopBarBounds;
        canvas.FillRect(bar.X, bar.Y, bar.Width, bar.Height, colors.Canvas);
        canvas.FillRect(bar.X, bar.Bottom - 1, bar.Width, 1, colors.Border);

        _brandMark.DrawMark(canvas, layout.BrandMarkBounds, colors.BrandMarkInk, colors.BrandMarkAccent);

        int textX = layout.BrandMarkBounds.Right + S(9);
        int wireW = _glyphs.MeasureText(canvas, FontSlot.UiBold, "Wire");
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, "Wire", textX, bar.Y, bar.Height, colors.TextBright);
        int pullW = _glyphs.MeasureText(canvas, FontSlot.UiBold, "Pull");
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, "Pull", textX + wireW, bar.Y, bar.Height, colors.BrandWordmarkAccent);

        string subtitle = snapshot.Status switch
        {
            TransferStatus.Completed => " · Download Complete",
            TransferStatus.Paused => " · Paused",
            TransferStatus.Failed => " · Transfer Failed",
            TransferStatus.Canceled => " · Canceled",
            TransferStatus.Probing => " · Connecting...",
            _ => " · Downloading",
        };
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, subtitle, textX + wireW + pullW + S(4), bar.Y, bar.Height, colors.TextMuted);

        PaintCaptionButtons(canvas, layout, colors, s, hovered);
    }

    /// <summary>Paints minimize and close window buttons in the top-right corner.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    /// <param name="hovered">Currently hovered hit target.</param>
    private static void PaintCaptionButtons(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        ThemeColors colors,
        float s,
        TransferDialogHitRegion hovered)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));

        PixelRect min = layout.MinimizeButtonBounds;
        if (hovered.Kind == TransferDialogHitRegionKind.WindowMinimize)
        {
            canvas.FillRect(min.X, min.Y, min.Width, min.Height - 1, colors.SurfaceHover);
        }

        int lineW = S(10);
        int lineH = Math.Max(1, S(1.5f));
        canvas.FillRect(min.X + ((min.Width - lineW) / 2), min.Y + (min.Height / 2) + S(2), lineW, lineH, colors.TextSecondary);

        PixelRect close = layout.CloseButtonBounds;
        bool closeHover = hovered.Kind == TransferDialogHitRegionKind.WindowClose;
        if (closeHover)
        {
            canvas.FillRect(close.X, close.Y, close.Width, close.Height - 1, colors.CloseHoverBackground);
        }

        PixelColor xColor = closeHover ? new PixelColor(255, 255, 255) : colors.TextSecondary;
        int half = S(4.5f);
        int cx = close.X + (close.Width / 2);
        int cy = close.Y + (close.Height / 2);
        int thickness = Math.Max(1, S(1.4f));
        for (int i = -half; i <= half; i++)
        {
            canvas.FillRect(cx + i, cy + i, thickness, thickness, xColor);
            canvas.FillRect(cx + i, cy - i, thickness, thickness, xColor);
        }
    }

    /// <summary>Paints the filename title, semantic status pill, and host/destination subtitle.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="snapshot">Live download snapshot.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    private void PaintHeader(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        DownloadSnapshot snapshot,
        ThemeColors colors,
        float s)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));

        PixelRect body = layout.BodyBounds;
        (string statusText, PixelColor pillBg, PixelColor pillFg) = ResolveStatusStyle(snapshot.Status, colors);

        int pillTextW = _glyphs.MeasureText(canvas, FontSlot.UiSmall, statusText);
        int pillW = pillTextW + S(18);
        int pillH = S(22);
        PixelRect pillRect = new(body.Right - pillW, body.Y + S(1), pillW, pillH);
        _rounded.DrawRoundedRect(canvas, pillRect, S(6), pillBg);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, statusText, pillRect.X + S(9), pillRect.Y, pillRect.Height, pillFg);

        int maxTitleW = Math.Max(S(120), pillRect.X - body.X - S(12));
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiTitle, snapshot.FileName, body.X, body.Y, S(24), colors.TextBright, maxTitleW);

        string folder = ShortenHomePath(Path.GetDirectoryName(snapshot.DestinationPath) ?? snapshot.DestinationPath);
        string meta = string.IsNullOrWhiteSpace(snapshot.Url.Host)
            ? folder
            : $"{snapshot.Url.Host}  ·  {folder}";
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, meta, body.X, body.Y + S(28), S(18), colors.TextSecondary, body.Width);
    }

    /// <summary>Paints the live progress bar, segment lane strip, and tabular transfer metrics.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="snapshot">Live download snapshot.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    private void PaintActiveBody(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        DownloadSnapshot snapshot,
        ThemeColors colors,
        float s)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));

        PixelRect track = layout.ProgressTrackBounds;
        int radius = track.Height / 2;
        _rounded.DrawRoundedRect(canvas, track, radius, colors.Surface);

        double fraction = Math.Clamp(snapshot.ProgressFraction ?? 0.0, 0.0, 1.0);
        PixelColor barColor = snapshot.Status switch
        {
            TransferStatus.Paused => colors.CautionForeground,
            TransferStatus.Failed or TransferStatus.Canceled => colors.DestructiveForeground,
            _ => colors.InfoForeground,
        };

        int fillW = (int)MathF.Round((float)(track.Width * fraction));
        if (fillW > 0)
        {
            _rounded.DrawRoundedRect(canvas, new PixelRect(track.X, track.Y, Math.Max(track.Height, fillW), track.Height), radius, barColor);
        }

        // Parallel segment lane strip visualizing work-stealing chunks.
        PixelRect segBar = layout.SegmentTrackBounds;
        _rounded.DrawRoundedRect(canvas, segBar, Math.Max(1, segBar.Height / 2), colors.Surface);

        if (snapshot.TotalBytes is > 0 && snapshot.Segments.Count > 0)
        {
            long total = snapshot.TotalBytes.Value;
            for (int i = 0; i < snapshot.Segments.Count; i++)
            {
                SegmentSnapshot seg = snapshot.Segments[i];
                if (seg.CurrentOffset <= seg.StartOffset)
                {
                    continue;
                }

                int x0 = segBar.X + (int)MathF.Round((float)((double)seg.StartOffset / total * segBar.Width));
                int x1 = segBar.X + (int)MathF.Round((float)((double)seg.CurrentOffset / total * segBar.Width));
                int w = Math.Max(1, x1 - x0);
                PixelColor segColor = seg.IsActive ? colors.SelectedEdge : barColor;
                canvas.FillRect(x0, segBar.Y, Math.Min(w, segBar.Right - x0), segBar.Height, segColor);
            }
        }

        int metricsY = layout.SegmentTrackBounds.Bottom + S(14);
        int metricsH = S(20);

        string leftMetric = FormatProgressMetric(snapshot);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.MonoRegular, leftMetric, layout.BodyBounds.X, metricsY, metricsH, colors.TextPrimary);

        if (snapshot.Status == TransferStatus.Failed && snapshot.Failure is not null)
        {
            string err = snapshot.Failure.Message;
            _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, err, layout.BodyBounds.X, metricsY + S(24), S(18), colors.DestructiveForeground, layout.BodyBounds.Width);
        }
        else
        {
            string rightMetric = FormatLiveSpeedMetric(snapshot);
            _glyphs.DrawTextRightAligned(canvas, FontSlot.MonoRegular, rightMetric, layout.BodyBounds.Right, metricsY, metricsH, colors.TextSecondary);

            string hint = snapshot.Status == TransferStatus.Paused
                ? "Paused cleanly. Safe to resume anytime."
                : "Closing this window keeps the download running in the background.";
            _glyphs.DrawTextCenteredY(canvas, FontSlot.UiSmall, hint, layout.BodyBounds.X, metricsY + S(24), S(18), colors.TextMuted, layout.BodyBounds.Width);
        }
    }

    /// <summary>Paints the calm in-place completion summary card once the download hits 100%.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="snapshot">Completed download snapshot.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    private void PaintCompletedBody(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        DownloadSnapshot snapshot,
        ThemeColors colors,
        float s)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));

        PixelRect card = layout.CompletionCardBounds;
        _rounded.DrawRoundedRect(canvas, card, S(8), colors.Surface, colors.Border);

        // Crisp left emerald accent bar indicating verified completion.
        int accentW = Math.Max(2, S(3));
        canvas.FillRect(card.X, card.Y + S(8), accentW, Math.Max(1, card.Height - S(16)), colors.SuccessForeground);

        int innerX = card.X + S(14);
        int innerW = Math.Max(1, card.Width - S(26));
        string savedPath = ShortenHomePath(snapshot.DestinationPath);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, savedPath, innerX, card.Y + S(10), S(20), colors.TextBright, innerW);

        string summary = FormatCompletionSummary(snapshot);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.MonoRegular, summary, innerX, card.Y + S(34), S(18), colors.TextSecondary, innerW);
    }

    /// <summary>Paints the footer action buttons matching active vs completed transfer state.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="layout">Precomputed dialog layout.</param>
    /// <param name="snapshot">Live download snapshot.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    /// <param name="hovered">Currently hovered hit target.</param>
    private void PaintFooter(
        IPixelCanvas canvas,
        TransferDialogLayout layout,
        DownloadSnapshot snapshot,
        ThemeColors colors,
        float s,
        TransferDialogHitRegion hovered)
    {
        PixelRect footer = layout.FooterBounds;
        canvas.FillRect(footer.X, footer.Y, footer.Width, footer.Height, colors.Canvas);
        canvas.FillRect(footer.X, footer.Y, footer.Width, 1, colors.Border);

        PaintSecondaryButton(
            canvas,
            layout.OpenManagerButtonBounds,
            "Open Manager",
            colors,
            s,
            hovered.Kind == TransferDialogHitRegionKind.OpenManager);

        if (snapshot.Status == TransferStatus.Completed)
        {
            PaintSecondaryButton(
                canvas,
                layout.DismissButtonBounds,
                "Close",
                colors,
                s,
                hovered.Kind == TransferDialogHitRegionKind.DismissAction);

            PaintSecondaryButton(
                canvas,
                layout.SecondaryButtonBounds,
                "Show in Folder",
                colors,
                s,
                hovered.Kind == TransferDialogHitRegionKind.SecondaryAction);

            PaintPrimaryButton(
                canvas,
                layout.PrimaryButtonBounds,
                "Open File",
                colors,
                s,
                hovered.Kind == TransferDialogHitRegionKind.PrimaryAction);
        }
        else
        {
            PaintSecondaryButton(
                canvas,
                layout.SecondaryButtonBounds,
                "Cancel",
                colors,
                s,
                hovered.Kind == TransferDialogHitRegionKind.SecondaryAction);

            string primaryLabel = snapshot.Status switch
            {
                TransferStatus.Paused => "Resume",
                TransferStatus.Failed or TransferStatus.Canceled => "Retry",
                _ => "Pause",
            };

            PaintPrimaryButton(
                canvas,
                layout.PrimaryButtonBounds,
                primaryLabel,
                colors,
                s,
                hovered.Kind == TransferDialogHitRegionKind.PrimaryAction);
        }
    }

    /// <summary>Paints a milled Saffron primary CTA button matching the main WirePull workbench.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Button bounds.</param>
    /// <param name="label">Centered button label.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    /// <param name="isHovered">Whether the pointer hovers this button.</param>
    private void PaintPrimaryButton(
        IPixelCanvas canvas,
        PixelRect rect,
        string label,
        ThemeColors colors,
        float s,
        bool isHovered)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));
        int radius = S(6);

        if (isHovered)
        {
            _rounded.DrawRoundedRect(canvas, rect, radius, colors.PrimaryActionHover);
        }
        else
        {
            _rounded.DrawRoundedRect(canvas, rect, radius, colors.PrimaryActionBottom);
            const int bands = 6;
            for (int b = 0; b < bands; b++)
            {
                int y0 = rect.Y + ((rect.Height * b) / bands);
                int y1 = rect.Y + ((rect.Height * (b + 1)) / bands);
                float t = b / (float)(bands - 1);
                PixelColor stop = LerpColor(colors.PrimaryActionTop, colors.PrimaryActionBottom, t);
                using (canvas.PushClip(new PixelRect(rect.X, y0, rect.Width, Math.Max(1, y1 - y0))))
                {
                    _rounded.DrawRoundedRect(canvas, rect, radius, stop);
                }
            }
        }

        canvas.FillRect(rect.X + radius, rect.Y + 1, Math.Max(1, rect.Width - (2 * radius)), 1, colors.PrimaryActionHighlight);

        int textW = _glyphs.MeasureText(canvas, FontSlot.UiBold, label);
        int textX = rect.X + ((rect.Width - textW) / 2);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiBold, label, textX, rect.Y, rect.Height, colors.PrimaryActionForeground);
    }

    /// <summary>Paints a secondary hairline-bordered button.</summary>
    /// <param name="canvas">Target canvas.</param>
    /// <param name="rect">Button bounds.</param>
    /// <param name="label">Centered button label.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <param name="s">Clamped DPI scale factor.</param>
    /// <param name="isHovered">Whether the pointer hovers this button.</param>
    private void PaintSecondaryButton(
        IPixelCanvas canvas,
        PixelRect rect,
        string label,
        ThemeColors colors,
        float s,
        bool isHovered)
    {
        int S(float logical) => Math.Max(1, (int)MathF.Round(logical * s));
        PixelColor bg = isHovered ? colors.SurfaceHover : colors.Surface;
        _rounded.DrawRoundedRect(canvas, rect, S(6), bg, colors.Border);

        int textW = _glyphs.MeasureText(canvas, FontSlot.UiRegular, label);
        int textX = rect.X + ((rect.Width - textW) / 2);
        _glyphs.DrawTextCenteredY(canvas, FontSlot.UiRegular, label, textX, rect.Y, rect.Height, colors.TextPrimary);
    }

    /// <summary>Resolves label and soft-wash semantic colors for <paramref name="status"/>.</summary>
    /// <param name="status">Current transfer status.</param>
    /// <param name="colors">Resolved theme colors.</param>
    /// <returns>Display label, pill background, and pill foreground colors.</returns>
    private static (string Label, PixelColor Bg, PixelColor Fg) ResolveStatusStyle(TransferStatus status, ThemeColors colors)
        => status switch
        {
            TransferStatus.Downloading => ("Downloading", colors.InfoBackground, colors.InfoForeground),
            TransferStatus.Probing => ("Connecting", colors.InfoBackground, colors.InfoForeground),
            TransferStatus.Queued => ("Queued", colors.NeutralBackground, colors.NeutralForeground),
            TransferStatus.Pausing => ("Pausing", colors.CautionBackground, colors.CautionForeground),
            TransferStatus.Paused => ("Paused", colors.CautionBackground, colors.CautionForeground),
            TransferStatus.Completed => ("Completed", colors.SuccessBackground, colors.SuccessForeground),
            TransferStatus.Failed => ("Failed", colors.DestructiveBackground, colors.DestructiveForeground),
            TransferStatus.Canceled => ("Canceled", colors.NeutralBackground, colors.NeutralForeground),
            _ => ("Idle", colors.NeutralBackground, colors.NeutralForeground),
        };

    /// <summary>Formats left-hand downloaded/total byte and percentage text.</summary>
    /// <param name="snapshot">Download snapshot.</param>
    /// <returns>Formatted progress string.</returns>
    private static string FormatProgressMetric(DownloadSnapshot snapshot)
    {
        if (snapshot.TotalBytes is > 0)
        {
            double pct = Math.Clamp((snapshot.ProgressFraction ?? 0.0) * 100.0, 0.0, 100.0);
            return string.Create(
                CultureInfo.InvariantCulture,
                $"{FormatBytes(snapshot.DownloadedBytes)} / {FormatBytes(snapshot.TotalBytes.Value)} ({pct:0.0}%)");
        }

        return FormatBytes(snapshot.DownloadedBytes);
    }

    /// <summary>Formats right-hand live speed, ETA, and lane count text.</summary>
    /// <param name="snapshot">Download snapshot.</param>
    /// <returns>Formatted rate and ETA string.</returns>
    private static string FormatLiveSpeedMetric(DownloadSnapshot snapshot)
    {
        if (snapshot.Status != TransferStatus.Downloading)
        {
            return snapshot.Status == TransferStatus.Paused ? "Paused" : "--";
        }

        string rate = FormatRate(snapshot.Rate.BytesPerSecond);
        string eta = FormatDuration(snapshot.EstimatedRemaining);
        return string.Create(CultureInfo.InvariantCulture, $"{rate} · {eta} · {snapshot.ActiveConnections}/{snapshot.MaxConnections} lanes");
    }

    /// <summary>Formats the completed download size, average speed, and elapsed duration summary.</summary>
    /// <param name="snapshot">Completed download snapshot.</param>
    /// <returns>Formatted completion summary string.</returns>
    private static string FormatCompletionSummary(DownloadSnapshot snapshot)
    {
        long finalBytes = snapshot.TotalBytes ?? snapshot.DownloadedBytes;
        string sizeText = FormatBytes(finalBytes);

        if (snapshot.CompletedAtUtc is { } completedAt)
        {
            TimeSpan elapsed = completedAt - snapshot.CreatedAtUtc;
            double secs = Math.Max(0.1, elapsed.TotalSeconds);
            string avgRate = FormatRate(finalBytes / secs);
            string durationText = elapsed.TotalSeconds < 1.0
                ? "<1s"
                : FormatDuration(elapsed);
            return $"{sizeText}  ·  Avg {avgRate}  ·  {durationText}";
        }

        return $"{sizeText}  ·  Ready to open";
    }

    /// <summary>Replaces the user's home directory prefix with <c>~</c> for compact display.</summary>
    /// <param name="path">Full filesystem path.</param>
    /// <returns>Shortened display path.</returns>
    private static string ShortenHomePath(string path)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (!string.IsNullOrEmpty(home) && path.StartsWith(home, StringComparison.Ordinal))
        {
            return "~" + path[home.Length..];
        }

        return path;
    }

    /// <summary>Formats a byte count into a human-readable string.</summary>
    /// <param name="bytes">Byte count.</param>
    /// <returns>Formatted size string.</returns>
    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytes} B");
        }

        double kb = bytes / 1024.0;
        if (kb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kb:0.0} KB");
        }

        double mb = kb / 1024.0;
        if (mb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{mb:0.0} MB");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{mb / 1024.0:0.00} GB");
    }

    /// <summary>Formats a throughput value in bytes per second.</summary>
    /// <param name="bytesPerSecond">Throughput in bytes per second.</param>
    /// <returns>Formatted throughput string.</returns>
    private static string FormatRate(double bytesPerSecond)
    {
        if (bytesPerSecond < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{bytesPerSecond:0} B/s");
        }

        double kb = bytesPerSecond / 1024.0;
        if (kb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{kb:0.0} KB/s");
        }

        double mb = kb / 1024.0;
        if (mb < 1024.0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{mb:0.0} MB/s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{mb / 1024.0:0.00} GB/s");
    }

    /// <summary>Formats a time span into compact <c>Xm Ys</c> notation.</summary>
    /// <param name="duration">Optional duration.</param>
    /// <returns>Formatted duration string.</returns>
    private static string FormatDuration(TimeSpan? duration)
    {
        if (duration is not { } d || d.TotalSeconds < 0)
        {
            return "--";
        }

        if (d.TotalSeconds < 60)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{Math.Max(1, (int)Math.Ceiling(d.TotalSeconds))}s");
        }

        if (d.TotalHours < 1)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{d.Minutes}m {d.Seconds:D2}s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{(int)d.TotalHours}h {d.Minutes:D2}m");
    }

    /// <summary>Linearly interpolates two <see cref="PixelColor"/> stops.</summary>
    /// <param name="a">Start color.</param>
    /// <param name="b">End color.</param>
    /// <param name="t">Interpolation factor in <c>[0, 1]</c>.</param>
    /// <returns>Interpolated color.</returns>
    private static PixelColor LerpColor(PixelColor a, PixelColor b, float t)
        => new(
            (byte)Math.Clamp((int)MathF.Round(a.Red + ((b.Red - a.Red) * t)), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(a.Green + ((b.Green - a.Green) * t)), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(a.Blue + ((b.Blue - a.Blue) * t)), 0, 255),
            (byte)Math.Clamp((int)MathF.Round(a.Alpha + ((b.Alpha - a.Alpha) * t)), 0, 255));
}
