using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MfeLauncher
{
    /// <summary>The modern Explorer-style folder picker (IFileOpenDialog), falling back to the classic tree dialog.</summary>
    static class FolderPicker
    {
        const uint FosPickFolders = 0x20;
        const uint FosForceFileSystem = 0x40;
        const uint FosPathMustExist = 0x800;
        const uint SigdnFileSysPath = 0x80058000;
        const int ErrorCancelled = unchecked((int)0x800704C7);

        /// <summary>The chosen folder, or null when cancelled.</summary>
        public static string Pick(IWin32Window owner, string title, string okLabel)
        {
            try
            {
                return PickModern(owner, title, okLabel);
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                using (var dialog = new FolderBrowserDialog { Description = title, ShowNewFolderButton = false })
                {
                    return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.SelectedPath : null;
                }
            }
        }

        static string PickModern(IWin32Window owner, string title, string okLabel)
        {
            var dialog = (IFileOpenDialog)new FileOpenDialog();
            try
            {
                dialog.GetOptions(out var options);
                dialog.SetOptions(options | FosPickFolders | FosForceFileSystem | FosPathMustExist);
                dialog.SetTitle(title);
                dialog.SetOkButtonLabel(okLabel);

                var result = dialog.Show(owner?.Handle ?? IntPtr.Zero);
                if (result == ErrorCancelled) return null;
                Marshal.ThrowExceptionForHR(result);

                dialog.GetResult(out var item);
                try
                {
                    item.GetDisplayName(SigdnFileSysPath, out var path);
                    return path;
                }
                finally
                {
                    Marshal.ReleaseComObject(item);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }

        [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        class FileOpenDialog { }

        // Only the vtable prefix up to GetResult is declared; later slots are never called.
        [ComImport, Guid("d57c7288-d4ad-4768-be02-9d969532d960"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileOpenDialog
        {
            [PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr filterSpec);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid interfaceId, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
    }
}
