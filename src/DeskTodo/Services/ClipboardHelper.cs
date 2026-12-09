using System.Runtime.InteropServices;
using System.Windows;

namespace DeskTodo.Services;

public static class ClipboardHelper
{
    /// <summary>剪貼簿可能被其他程式佔用，重試幾次。</summary>
    public static bool TryCopy(string text)
    {
        for (var i = 0; i < 5; i++)
        {
            try
            {
                Clipboard.SetDataObject(text, true);
                return true;
            }
            catch (COMException)
            {
                Thread.Sleep(50);
            }
        }
        return false;
    }
}
