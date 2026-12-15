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

        private const string OfficeFilter =
            "Office (*.txt, *.md, *.csv, *.xlsx, *.pdf, *.docx, *.pptx)\0*.txt;*.md;*.csv;*.xlsx;*.pdf;*.docx;*.pptx\0\0";
        public static string PickDocument() => PickFile(OfficeFilter,
            GameLanguage.Text("업무에 참고할 파일", "Choose a reference document"));
        public static string[] PickDocuments() => PickFiles(OfficeFilter,
            GameLanguage.Text("비교할 파일을 선택하세요", "Choose files to compare"), true);

        public static string Pick()
        {
            string path = PickFile(GameLanguage.Text("이미지 파일 (*.png, *.jpg, *.jpeg, *.webp)\0*.png;*.jpg;*.jpeg;*.webp\0\0", "Image files (*.png, *.jpg, *.jpeg, *.webp)\0*.png;*.jpg;*.jpeg;*.webp\0\0"),
                GameLanguage.Text("공책에 넣을 그림을 고르세요", "Choose a drawing for your notebook"));
            if (path != null && new FileInfo(path).Length > 16 * 1024 * 1024)
                throw new InvalidDataException(GameLanguage.Text("16MB 이하의 그림을 골라 주세요.", "Choose a drawing that's 16 MB or smaller."));
            return path;
        }

        private static string PickFile(string filters, string title) => PickFiles(filters,title,false)?[0];

        private static string[] PickFiles(string filters, string title, bool multiple)
        {
            var dialog = new FileDialog {
                size = Marshal.SizeOf(typeof(FileDialog)), owner = GetActiveWindow(),
                title = title,
                filter = Marshal.StringToHGlobalUni(filters),
                file = Marshal.AllocHGlobal(32768 * 2), maxFile = 32768, filterIndex = 1,
                flags = 0x80000 | 0x1000 | 0x800 | 8 | (multiple ? 0x200 : 0)
            };
            try
            {
                Marshal.WriteInt16(dialog.file, 0);
                if (!GetOpenFileNameW(dialog)) return null;
                string first = Marshal.PtrToStringUni(dialog.file);
                // Explorer returns directory\0filename\0filename\0\0 for multiple selection.
                if (!multiple || dialog.fileOffset <= first.Length) return new[] {first};
                var paths = new System.Collections.Generic.List<string>();
                int offset = dialog.fileOffset;
                while (offset < dialog.maxFile)
                {
                    string name = Marshal.PtrToStringUni(IntPtr.Add(dialog.file,offset*2));
                    if (string.IsNullOrEmpty(name)) break;
                    paths.Add(Path.Combine(first,name));
                    offset += name.Length+1;
                }
                return paths.ToArray();
            }
            finally
            {
                Marshal.FreeHGlobal(dialog.file);
                Marshal.FreeHGlobal(dialog.filter);
            }
        }
    }
}
