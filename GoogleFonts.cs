using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace task
{
    public static class GoogleFonts
    {
        private static readonly PrivateFontCollection _pfc = new();
        private static readonly FontFamily? _sansFamily;
        private static readonly FontFamily? _monoFamily;

        static GoogleFonts()
        {
            _sansFamily = LoadEmbeddedFont("Inter_18pt-Regular.ttf")
                       ?? LoadEmbeddedFont("Inter-Regular.ttf")
                       ?? LoadEmbeddedFont("Roboto-Regular.ttf");
            LoadEmbeddedFont("Inter_18pt-SemiBold.ttf");
            LoadEmbeddedFont("Inter-SemiBold.ttf");
            LoadEmbeddedFont("Inter-Bold.ttf");
            LoadEmbeddedFont("Roboto-Bold.ttf");

            _monoFamily = LoadEmbeddedFont("JetBrainsMono-Regular.ttf")
                       ?? LoadEmbeddedFont("RobotoMono-Regular.ttf");
            LoadEmbeddedFont("JetBrainsMono-Bold.ttf");
            LoadEmbeddedFont("RobotoMono-Bold.ttf");
        }

        private static FontFamily? LoadEmbeddedFont(string fileName)
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string? resourceName = Array.Find(asm.GetManifestResourceNames(), n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
                if (resourceName == null) return null;

                using Stream? stream = asm.GetManifestResourceStream(resourceName);
                if (stream == null) return null;

                byte[] data = new byte[stream.Length];
                stream.ReadExactly(data, 0, data.Length);

                IntPtr ptr = Marshal.AllocCoTaskMem(data.Length);
                Marshal.Copy(data, 0, ptr, data.Length);
                _pfc.AddMemoryFont(ptr, data.Length);
                Marshal.FreeCoTaskMem(ptr);

                return _pfc.Families[^1];
            }
            catch
            {
                return null;
            }
        }

        public static Font Sans(float size, FontStyle style = FontStyle.Regular)
        {
            if (_sansFamily != null) return new Font(_sansFamily, size, style);
            try { return new Font("Segoe UI Variable Text", size, style); }
            catch { return new Font("Segoe UI", size, style); }
        }

        public static Font Mono(float size, FontStyle style = FontStyle.Regular)
        {
            if (_monoFamily != null) return new Font(_monoFamily, size, style);
            try { return new Font("Cascadia Code", size, style); }
            catch { return new Font("Consolas", size, style); }
        }
    }
}