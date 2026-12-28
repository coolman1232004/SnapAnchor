using System.Collections.Specialized;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Services;

internal static class ClipboardWriter
{
    internal static void SetImage(BitmapSource image) => Retry(() => Clipboard.SetImage(image));
    internal static void SetText(string text) => Retry(() => Clipboard.SetText(text));
    internal static void SetFileDropList(StringCollection files) => Retry(() => Clipboard.SetFileDropList(files));

    internal static void Retry(Action write)
    {
        for (var attempt = 0; ; attempt++)
        {
            try { write(); return; }
            catch (ExternalException ex) when (ex.ErrorCode == unchecked((int)0x800401D0))
            {
                if (attempt >= 2)
                    throw new ExternalException(LocalizationService.Current("Clipboard is busy. Close the other clipboard app and try again."), ex);
                Thread.Sleep(25 << attempt);
            }
        }
    }
}
