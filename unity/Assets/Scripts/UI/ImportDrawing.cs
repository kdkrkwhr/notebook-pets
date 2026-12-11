using System;
using System.IO;
using System.Runtime.InteropServices;

namespace NoteBuddy.UnityGame
{
    internal static class ImportDrawing
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private class FileDialog
        {
            public int size;
            public IntPtr owner, instance;
            public IntPtr filter;
            public IntPtr customFilter;
            public int maxCustomFilter, filterIndex;
            public IntPtr file;
            public int maxFile;
            public IntPtr fileTitle;
            public int maxFileTitle;
            public string initialDir, title;
            public int flags;
            public short fileOffset, fileExtension;
            public IntPtr defaultExtension, customData, hook, template, reserved;
            public int reservedSize, extendedFlags;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetOpenFileNameW([In, Out] FileDialog dialog);
        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        public static string Pick()
        {
            string filters = GameLanguage.Text("이미지 파일 (*.png, *.jpg, *.jpeg, *.webp)\0*.png;*.jpg;*.jpeg;*.webp\0\0", "Image files (*.png, *.jpg, *.jpeg, *.webp)\0*.png;*.jpg;*.jpeg;*.webp\0\0");
            var dialog = new FileDialog {
                size = Marshal.SizeOf(typeof(FileDialog)), owner = GetActiveWindow(),
                title = GameLanguage.Text("공책에 넣을 그림을 고르세요", "Choose a drawing for your notebook"),
                filter = Marshal.StringToHGlobalUni(filters),
                file = Marshal.AllocHGlobal(32768 * 2), maxFile = 32768, filterIndex = 1,
                flags = 0x80000 | 0x1000 | 0x800 | 8
            };
            string path;
            try
            {
                Marshal.WriteInt16(dialog.file, 0);
                if (!GetOpenFileNameW(dialog)) return null;
                path = Marshal.PtrToStringUni(dialog.file);
            }
            finally
            {
                Marshal.FreeHGlobal(dialog.file);
                Marshal.FreeHGlobal(dialog.filter);
            }
            if (new FileInfo(path).Length > 16 * 1024 * 1024)
                throw new InvalidDataException(GameLanguage.Text("16MB 이하의 그림을 골라 주세요.", "Choose a drawing that's 16 MB or smaller."));
            return path;
        }
    }
}
