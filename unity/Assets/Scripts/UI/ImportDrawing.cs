using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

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

        public static Texture2D Pick()
        {
            const string filters = "그림 파일 (*.png, *.jpg, *.jpeg)\0*.png;*.jpg;*.jpeg\0\0";
            var dialog = new FileDialog {
                size = Marshal.SizeOf(typeof(FileDialog)), owner = GetActiveWindow(),
                title = "공책에 넣을 그림을 고르세요",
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
                throw new InvalidDataException("16MB 이하의 그림을 골라 주세요.");
            byte[] data = File.ReadAllBytes(path);
            Vector2Int size = Dimensions(data);
            if (size.x < 1 || size.y < 1 || size.x > 4096 || size.y > 4096)
                throw new InvalidDataException("한 변이 4096픽셀 이하인 PNG 또는 JPEG 그림을 골라 주세요.");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (ImageConversion.LoadImage(texture, data)) return texture;
            UnityEngine.Object.Destroy(texture);
            throw new InvalidDataException("그림 파일을 읽을 수 없어요.");
        }

        private static int Short(byte[] data, int i) => data[i] * 256 + data[i + 1];

        private static Vector2Int Dimensions(byte[] data)
        {
            if (data.Length >= 24 && data[0] == 137 && data[1] == 80 && data[2] == 78 &&
                data[3] == 71 && Short(data, 16) == 0 && Short(data, 20) == 0)
                return new Vector2Int(Short(data, 18), Short(data, 22));
            if (data.Length < 4 || data[0] != 255 || data[1] != 216) return default;
            int i = 2;
            while (i + 9 <= data.Length && data[i] == 255)
            {
                while (i < data.Length && data[i] == 255) i++;
                if (i + 8 > data.Length) break;
                int marker = data[i++];
                if (marker == 0xda || marker == 0xd9) break;
                int length = Short(data, i);
                if (length < 2 || length > data.Length - i) break;
                if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 && marker != 0xcc)
                    return new Vector2Int(Short(data, i + 5), Short(data, i + 3));
                i += length;
            }
            return default;
        }
    }
}
