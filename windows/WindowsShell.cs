using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

// The parts Windows draws itself: the title bar, the folder picker and message windows.
public sealed partial class FirstSearch
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    // Dark caption on Windows 10, and the app's own colours on Windows 11. Older builds ignore both.
    static void DarkTitle(Window target)
    {
        target.SourceInitialized += (s,e) => {
            var handle = new WindowInteropHelper(target).Handle;
            foreach (var pair in new[] { new[] { 20, 1 }, new[] { 35, 0x28250B }, new[] { 36, 0xDEF4FA } }) {
                int value = pair[1];
                try { DwmSetWindowAttribute(handle, pair[0], ref value, sizeof(int)); }
                catch (DllNotFoundException) { }
            }
        };
    }

    // A small themed window in place of the system message box. It also works before the main window exists.
    static void Notice(string text)
    {
        Window look;
        using (var stream = typeof(FirstSearch).Assembly.GetManifestResourceStream("FirstSearch.xaml"))
            look = (Window)XamlReader.Load(stream);
        var resources = look.Resources;
        look.Close();
        var close = new Button { Content = "OK", Style = (Style)resources["Primary"], IsDefault = true, IsCancel = true,
            HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 92, HorizontalContentAlignment = HorizontalAlignment.Center };
        var words = new TextBox { Text = text, IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            TextWrapping = TextWrapping.Wrap, Padding = new Thickness(0), FontSize = 16, Margin = new Thickness(0,0,0,20) };
        var panel = new StackPanel { Margin = new Thickness(26,22,26,22) };
        panel.Children.Add(words);
        panel.Children.Add(close);
        var notice = new Window { Title = "AnyRAG", Resources = resources, Content = panel, Width = 520, SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = look.FontFamily,
            Foreground = look.Foreground, Background = look.Background };
        DarkTitle(notice);
        close.Click += (s,e) => notice.Close();
        notice.ContentRendered += (s,e) => close.Focus();
        notice.ShowDialog();
    }

    // The current Explorer folder window. FolderBrowserDialog on .NET Framework still opens the old tree.
    static string PickFolder(Window owner)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialog();
        try {
            uint options;
            dialog.GetOptions(out options);
            dialog.SetOptions(options | 0x20 | 0x40 | 0x800); // pick folders, file system only, path must exist
            dialog.SetTitle("Choose a folder to search");
            dialog.SetOkButtonLabel("Choose folder");
            int result = dialog.Show(new WindowInteropHelper(owner).Handle);
            if (result == unchecked((int)0x800704C7)) return null; // cancelled
            Marshal.ThrowExceptionForHR(result);
            IShellItem item;
            dialog.GetResult(out item);
            string path;
            item.GetDisplayName(0x80058000, out path);
            return path;
        } finally { Marshal.FinalReleaseComObject(dialog); }
    }

    [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    class FileOpenDialog { }

    // Methods stay in vtable order. Unused ones only hold their place.
    [ComImport, Guid("D57C7288-D4AD-4768-BE02-9D969532D960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr owner);
        void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex(); void Advise(); void Unadvise();
        void SetOptions(uint options);
        void GetOptions(out uint options);
        void SetDefaultFolder(); void SetFolder(); void GetFolder(); void GetCurrentSelection(); void SetFileName(); void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel();
        void GetResult(out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(); void GetParent();
        void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
}
