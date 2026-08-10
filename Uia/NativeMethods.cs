using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace FuSan21.MacroDeck.Teams.Uia
{
    internal static class NativeMethods
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder buffer, int maxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder buffer, int maxCount);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

        private const uint SPI_GETSCREENREADER = 0x0046;
        private const uint SPI_SETSCREENREADER = 0x0047;

        public static string GetClassName(IntPtr hWnd)
        {
            var buffer = new StringBuilder(256);
            return GetClassName(hWnd, buffer, buffer.Capacity) > 0 ? buffer.ToString() : string.Empty;
        }

        public static string GetWindowText(IntPtr hWnd)
        {
            var buffer = new StringBuilder(512);
            return GetWindowTextW(hWnd, buffer, buffer.Capacity) > 0 ? buffer.ToString() : string.Empty;
        }

        /// <summary>Top-level windows whose class name contains <paramref name="classFragment"/>.</summary>
        public static List<IntPtr> FindTopLevelWindows(string classFragment)
        {
            var results = new List<IntPtr>();
            EnumWindows((hWnd, _) =>
            {
                if (GetClassName(hWnd).IndexOf(classFragment, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    results.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);
            return results;
        }

        /// <summary>Descendant windows whose class name contains <paramref name="classFragment"/>.</summary>
        public static List<IntPtr> FindChildWindows(IntPtr parent, string classFragment)
        {
            var results = new List<IntPtr>();
            EnumChildWindows(parent, (hWnd, _) =>
            {
                if (GetClassName(hWnd).IndexOf(classFragment, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    results.Add(hWnd);
                }
                return true;
            }, IntPtr.Zero);
            return results;
        }

        public static bool GetScreenReaderFlag()
        {
            var value = false;
            SystemParametersInfo(SPI_GETSCREENREADER, 0, ref value, 0);
            return value;
        }

        public static void SetScreenReaderFlag(bool value)
        {
            var v = value;
            SystemParametersInfo(SPI_SETSCREENREADER, value ? 1u : 0u, ref v, 0);
        }
    }
}
