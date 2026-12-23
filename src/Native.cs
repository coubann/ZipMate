using System;
using System.Runtime.InteropServices;

namespace ZipMate
{
    internal static class Native
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void UseDarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int enabled = 1;
                // 20 is supported on Windows 10 2004+ / Windows 11; 19 on older 1809 builds.
                if (DwmSetWindowAttribute(hwnd, 20, ref enabled, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref enabled, sizeof(int));
            }
            catch (Exception)
            {
            }
        }

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        public static void NotifyAssociationsChanged()
        {
            try
            {
                // SHCNE_ASSOCCHANGED, SHCNF_IDLIST
                SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception)
            {
            }
        }
    }
}
