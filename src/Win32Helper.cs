using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace PixelBoardDesktop
{
    public static class Win32Helper
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;

        public const int HOTKEY_VOICE_ID = 1001;
        public const int HOTKEY_AIWRITE_ID = 1002;

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_GRADIENT = 1,
            ACCENT_ENABLE_TRANSPARENTGRADIENT = 2,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        /// <summary>
        /// Enables native Windows 10/11 frosted Acrylic Glass blur behind the window.
        /// </summary>
        public static void EnableAcrylicGlass(IntPtr hwnd)
        {
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE

                AccentPolicy accent = new AccentPolicy
                {
                    AccentState = AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND,
                    AccentFlags = 2,
                    GradientColor = 0xCC12141E // ABGR: ~80% dark obsidian tint
                };
                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData
                    {
                        Attribute = 19, // WCA_ACCENT_POLICY
                        Data = ptr,
                        SizeOfData = size
                    };
                    SetWindowCompositionAttribute(hwnd, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
            }
        }

        private const byte VK_CONTROL = 0x11;
        private const byte VK_C = 0x43;
        private const byte VK_V = 0x56;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        public static string CaptureSelectedText(IntPtr targetWindow)
        {
            if (targetWindow == IntPtr.Zero) return string.Empty;

            string previousClipboard = null;
            bool hadText = false;
            try
            {
                if (Clipboard.ContainsText())
                {
                    previousClipboard = Clipboard.GetText();
                    hadText = true;
                }
                Clipboard.Clear();
            }
            catch
            {
            }

            SetForegroundWindow(targetWindow);
            Thread.Sleep(70);
            SendCtrlKey(VK_C);
            Thread.Sleep(140);

            string captured = string.Empty;
            try
            {
                if (Clipboard.ContainsText())
                {
                    captured = Clipboard.GetText();
                }
                if (hadText && previousClipboard != null)
                {
                    Clipboard.SetText(previousClipboard);
                }
            }
            catch
            {
            }

            return captured ?? string.Empty;
        }

        public static void PasteTextIntoWindow(IntPtr targetWindow, string text)
        {
            if (string.IsNullOrEmpty(text)) return;

            string previousClipboard = null;
            bool hadText = false;
            try
            {
                if (Clipboard.ContainsText())
                {
                    previousClipboard = Clipboard.GetText();
                    hadText = true;
                }
                Clipboard.SetText(text);
            }
            catch
            {
                return;
            }

            if (targetWindow != IntPtr.Zero)
            {
                SetForegroundWindow(targetWindow);
                Thread.Sleep(70);
            }

            SendCtrlKey(VK_V);
            Thread.Sleep(120);

            try
            {
                if (hadText && previousClipboard != null)
                {
                    Clipboard.SetText(previousClipboard);
                }
            }
            catch
            {
            }
        }

        private static void SendCtrlKey(byte vk)
        {
            keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            keybd_event(vk, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
        }
    }
}
