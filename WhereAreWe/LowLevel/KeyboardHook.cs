using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;

namespace WhereAreWe
{
    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    public interface IKeyboardHookCallback
    {
        /// <summary>
        /// Called when a low-level key of interest is pressed
        /// </summary>
        /// <param name="key">The key that was pressed</param>
        /// <param name="kbState">The 256-element array indicating what other keys are simultaneously pressed</param>
        /// <returns>false to pass the message through to other hooks, true otherwise</returns>
        bool OnLLKeyDown(Keys key, bool[] kbState);

        /// <summary>
        /// Called when a low-level key of interest is released
        /// </summary>
        /// <param name="key">The key that was released</param>
        /// <param name="kbState">The 256-element array indicating what other keys are simultaneously pressed</param>
        /// <returns>false to pass the message through to other hooks, true otherwise</returns>
        bool OnLLKeyUp(Keys key, bool[] kbState);
    }

    static class KeyboardHook
    {
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x104;
        public const int WM_KEYUP = 0x101;
        public const int WM_SYSKEYUP = 0x105;
        public const int WH_KEYBOARD_LL = 13;

        [StructLayout(LayoutKind.Sequential)]
        public struct KeyboardHookStruct
        {
            public int VirtualKeyCode;
            public int ScanCode;
            public int Flags;
            public int Time;
            public int ExtraInfo;
        }

        private static bool[] m_keysDown = new bool[256];
        private static bool[] m_keysWanted = new bool[256];

        private static LowLevelKeyboardProc m_llKeyboardProc = null;
        private static IntPtr m_hhKeyboard = IntPtr.Zero;
        private static IKeyboardHookCallback m_callback = null;
        private static bool m_bResumeOnUnpause = false;

        public static bool ConsolidateModifiers { get; set; }

        public static void Initialize()
        {
            ConsolidateModifiers = false;
            InitKeys();
        }

        public static void Start(IKeyboardHookCallback main, Keys[] keysWanted)
        {
            if (m_llKeyboardProc != null)
                Stop();

            m_callback = main;

            InitKeys();

            foreach (Keys key in keysWanted)
                m_keysWanted[(int)key] = true;

            SetKeyboardHook();
        }

        public static void Pause()
        {
            if (IsActive())
            {
                m_bResumeOnUnpause = true;
                NativeMethods.UnhookWindowsHookEx(m_hhKeyboard);
            }
        }

        public static void Unpause()
        {
            if (m_bResumeOnUnpause)
            {
                m_bResumeOnUnpause = false;
                m_hhKeyboard = NativeMethods.SetWindowsHookEx(WH_KEYBOARD_LL, m_llKeyboardProc, NativeMethods.LoadLibrary("user32"), 0);
            }
        }

        private static void InitKeys()
        {
            for (int i = 0; i < m_keysDown.Length; i++)
            {
                m_keysDown[i] = false;
                m_keysWanted[i] = false;
            }
        }

        public static void Stop()
        {
            NativeMethods.UnhookWindowsHookEx(m_hhKeyboard);
            m_llKeyboardProc = null;
        }

        public static bool IsActive()
        {
            return (m_llKeyboardProc != null);
        }

        private static void SetKeyboardHook()
        {
            m_llKeyboardProc = new LowLevelKeyboardProc(KeyboardHookProc);
            m_hhKeyboard = NativeMethods.SetWindowsHookEx(WH_KEYBOARD_LL, m_llKeyboardProc, NativeMethods.LoadLibrary("user32"), 0);
        }

        private static IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            bool handled = false;

            int iMsg = (Int32)wParam;
            //string strTempKey = "None";

            if (nCode >= 0)
            {
                KeyboardHookStruct khStruct = (KeyboardHookStruct)Marshal.PtrToStructure(lParam, typeof(KeyboardHookStruct));
                int iKey = (int) khStruct.VirtualKeyCode % 256;
                Keys key = (Keys)khStruct.VirtualKeyCode;
                //strTempKey = Global.KeyNames[iKey];

                if (iMsg == WM_KEYUP)
                {
                    if (m_keysWanted[iKey])
                    {
                        NativeMethods.VerifyAsyncKeyboardState(m_keysDown);
                        m_keysDown[iKey] = false;
                        if (ConsolidateModifiers)
                        {
                            m_keysDown[(int)Keys.ShiftKey] = (m_keysDown[(int)Keys.LShiftKey] || m_keysDown[(int)Keys.RShiftKey]);
                            m_keysDown[(int)Keys.ControlKey] = (m_keysDown[(int)Keys.LControlKey] || m_keysDown[(int)Keys.RControlKey]);
                            m_keysDown[(int)Keys.Menu] = (m_keysDown[(int)Keys.LMenu] || m_keysDown[(int)Keys.RMenu]);
                        }
                        else
                        {
                            // remove the combined keys
                            m_keysDown[(int)Keys.ShiftKey] = false;
                            m_keysDown[(int)Keys.ControlKey] = false;
                            m_keysDown[(int)Keys.Menu] = false;
                        }

                        handled = m_callback.OnLLKeyUp(key, m_keysDown);
                        //Global.Log("Keyup processed: {0} - {1}", strTempKey, handled ? "handled" : "not handled");
                    }
                }
                else if (iMsg == WM_KEYDOWN || iMsg == WM_SYSKEYDOWN)
                {
                    if (Global.Debug && key == Keys.Scroll)
                        handled = m_callback.OnLLKeyDown(key, m_keysDown);

                    if (m_keysWanted[iKey])
                    {
                        //Win32.VerifyAsyncKeyboardState(m_keysDown);
                        m_keysDown[iKey] = true;
                        if (ConsolidateModifiers)
                        {
                            m_keysDown[(int)Keys.ShiftKey] = (m_keysDown[(int)Keys.LShiftKey] || m_keysDown[(int)Keys.RShiftKey]);
                            m_keysDown[(int)Keys.ControlKey] = (m_keysDown[(int)Keys.LControlKey] || m_keysDown[(int)Keys.RControlKey]);
                            m_keysDown[(int)Keys.Menu] = (m_keysDown[(int)Keys.LMenu] || m_keysDown[(int)Keys.RMenu]);
                        }
                        else
                        {
                            // remove the combined keys
                            m_keysDown[(int)Keys.ShiftKey] = false;
                            m_keysDown[(int)Keys.ControlKey] = false;
                            m_keysDown[(int)Keys.Menu] = false;
                        }
                        handled = m_callback.OnLLKeyDown(key, m_keysDown);
                        //Global.Log("Keydown processed: {0} - {1}", strTempKey, handled ? "handled" : "not handled");
                    }
                }
                //else Global.Log("Key event not processed: {0}", strTempKey);
            }

            //if event handled in application do not handoff to other listeners
            if (handled)
                return new IntPtr(-1);

            //forward to other application
            //Global.Log("Calling next hook for: {0}", strTempKey);
            return NativeMethods.CallNextHookEx(m_hhKeyboard, nCode, wParam, lParam);
        }
    }
}
