using System.IO;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Services;

// Large captures are spooled one part at a time. Closing the handles also removes
// unfinished captures on cancellation, errors or process termination.
internal sealed class CaptureParts : IDisposable
{
    private readonly List<FileStream> _files = [];
    internal int Count => _files.Count;

    internal void Append(BitmapSource image)
    {
        var path = Path.Combine(Path.GetTempPath(), $"SnapAnchor-Scroll-{Guid.NewGuid():N}.png");
        var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(image));
            encoder.Save(stream);
            _files.Add(stream);
        }
        catch { stream.Dispose(); throw; }
    }

    internal string[] Save(string parent)
    {
        var name = $"SnapAnchor-{DateTime.Now:yyyyMMdd-HHmmss-fff}";
        var destination = Path.Combine(parent, name);
        var temporary = Path.Combine(parent, $".{name}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        try
        {
            var files = new string[_files.Count];
            for (int i = 0; i < _files.Count; i++)
            {
                var part = _files[i];
                var fileName = $"SnapAnchor-{i + 1:000}.png";
                part.Position = 0;
                using var output = File.Open(Path.Combine(temporary, fileName), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                part.CopyTo(output);
                files[i] = Path.Combine(destination, fileName);
            }
            Directory.Move(temporary, destination);
            return files;
        }
        finally
        {
            if (Directory.Exists(temporary))
            {
                try { Directory.Delete(temporary, true); }
                catch (Exception ex) { DiagnosticsService.Log("scroll-cleanup", temporary, ex); }
            }
        }
    }

    public void Dispose()
    {
        foreach (var file in _files) file.Dispose();
        _files.Clear();
    }
}
