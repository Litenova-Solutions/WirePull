using System.Buffers;
using System.Text;
using DirectPixels.Abstractions.Pixels;

namespace WirePull.Linux.Rendering;

/// <summary>
///     Dumps any <see cref="IPixelCanvas"/> framebuffer directly to a binary P6 PPM image for visual verification and regression tests.
/// </summary>
internal static class FrameDumpWriter
{
    /// <summary>Captures <paramref name="canvas"/> and writes a binary P6 PPM image to <paramref name="outputPath"/>.</summary>
    /// <param name="canvas">Rendered pixel canvas.</param>
    /// <param name="outputPath">Destination file path.</param>
    public static void WritePpm(IPixelCanvas canvas, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        string? dir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        int width = canvas.Width;
        int height = canvas.Height;
        int rgbBytes = width * height * 3;
        byte[] header = Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
        int totalBytes = header.Length + rgbBytes;

        byte[] buffer = ArrayPool<byte>.Shared.Rent(totalBytes);
        try
        {
            header.CopyTo(buffer, 0);
            canvas.CopyRgb24To(buffer.AsSpan(header.Length, rgbBytes));
            using FileStream fs = new(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            fs.Write(buffer.AsSpan(0, totalBytes));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
