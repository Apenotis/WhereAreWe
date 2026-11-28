using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace WhereAreWe
{
    public static class NativeMethods
    {
        static byte[] keyboardState = new byte[256];
        public const int TVM_SETEXTENDEDSTYLE = 0x1100 + 44;
        public const int TVM_GETEXTENDEDSTYLE = 0x1100 + 45;
        public const int TVS_EX_DOUBLEBUFFER = 0x0004;
        public const int LVM_FIRST = 0x1000;
        public const int LVM_SCROLL = (LVM_FIRST + 20);
        public const int LVM_GETHEADER = (LVM_FIRST + 31);

        public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        public const uint MOUSEEVENTF_MOVE = 0x0001;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        public const uint MOUSEEVENTF_XDOWN = 0x0080;
        public const uint MOUSEEVENTF_XUP = 0x0100;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;
        public const uint MOUSEEVENTF_HWHEEL = 0x01000;

        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint KEYEVENTF_UNICODE = 0x0004;
        public const uint KEYEVENTF_SCANCODE = 0x0008;

        public const uint INPUT_MOUSE = 0;
        public const uint INPUT_KEYBOARD = 1;
        public const uint INPUT_HARDWARE = 2;

        public const uint WA_INACTIVE = 0;
        public const uint WA_ACTIVE = 1;
        public const uint WA_CLICKACTIVE = 2;
        public const int WS_EX_APPWINDOW = 0x00040000;

        [DllImport("user32.dll")]
        internal static extern bool ShowScrollBar(IntPtr hWnd, int wBar, bool bShow);

        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(Keys vKey);

        [return: MarshalAs(UnmanagedType.Bool)]
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);

        [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern uint GetWindowThreadProcessId(IntPtr handle, out int processId);

        [DllImport("user32.dll")]
        internal static extern uint SendInput(uint nInputs, [MarshalAs(UnmanagedType.LPArray), In] INPUT[] pInputs, int cbSize);

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            internal uint type;
            internal InputUnion U;
            internal static int Size
            {
                get { return Marshal.SizeOf(typeof(INPUT)); }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct HARDWAREINPUT
        {
            internal int uMsg;
            internal short wParamL;
            internal short wParamH;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MOUSEINPUT
        {
            internal int dx;
            internal int dy;
            internal int mouseData;
            internal uint dwFlags;  // MOUSEEVENTF
            internal uint time;
            internal UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct KEYBDINPUT
        {
            internal ushort wVk; // VirtualKeyShort
            internal ushort wScan; // ScanCodeShort
            internal uint dwFlags; // KEYEVENTF
            internal int time;
            internal UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct InputUnion
        {
            [FieldOffset(0)]
            internal MOUSEINPUT mi;
            [FieldOffset(0)]
            internal KEYBDINPUT ki;
            [FieldOffset(0)]
            internal HARDWAREINPUT hi;
        }

        public static uint ExtendedKey(Keys key)
        {
            // Some programs need the extended flag set for certain keys
            switch (key)
            {
                case Keys.PageUp:
                case Keys.PageDown:
                    return KEYEVENTF_EXTENDEDKEY;
                default: return 0;
            }
        }

        public static ushort GetScanCode(Keys key)
        {
            // Some programs need the scan code to be nonzero for certain keys
            switch (key)
            {
                case Keys.PageUp: return 0x0049;
                case Keys.PageDown: return 0x0051;
                case Keys.Escape: return 0x0001;
                case Keys.Return: return 0x001C;
                case Keys.Up: return 0x0048;
                case Keys.Down: return 0x0050;
                case Keys.Left: return 0x004B;
                case Keys.Right: return 0x004D;
                default: return 0;
            }
        }

        public static INPUT CreateKeyInput(Keys key, bool bKeyDown)
        {
            INPUT input = new INPUT();
            input.type = INPUT_KEYBOARD;
            input.U = new InputUnion();
            input.U.ki = new KEYBDINPUT();
            input.U.ki.dwFlags = (bKeyDown ? 0 : KEYEVENTF_KEYUP) | ExtendedKey(key);
            input.U.ki.time = 0;
            input.U.ki.dwExtraInfo = (UIntPtr)1;
            input.U.ki.wScan = GetScanCode(key);
            input.U.ki.wVk = (ushort)key;
            return input;
        }

        public static INPUT[] CreateKeyInputs(bool bKeyDown, params Keys[] keys)
        {
            INPUT[] inputs = new INPUT[keys.Length];
            for (int i = 0; i < keys.Length; i++)
                inputs[i] = CreateKeyInput(keys[i], bKeyDown);
            return inputs;
        }

        public static bool ApplicationIsActivated()
        {
            IntPtr hForeground = GetForegroundWindow();
            if (hForeground == IntPtr.Zero)
                return false;

            int idActive;
            GetWindowThreadProcessId(hForeground, out idActive);

            return idActive == Process.GetCurrentProcess().Id;
        }

        [DllImport("kernel32.dll", SetLastError = true, CallingConvention = CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWow64Process([In] IntPtr processHandle,
             [Out, MarshalAs(UnmanagedType.Bool)] out bool wow64Process);

        public static bool Is64Bit(IntPtr hProcess)
        {
            bool bIs64 = false;
            if (IsWow64Process(hProcess, out bIs64))
                return !bIs64 && Environment.Is64BitOperatingSystem;
            return false;
        }

        public static Rectangle GetListViewHeaderRect(ListView lv)
        {
            RECT rc = new RECT();
            IntPtr hwnd = SendMessage(lv.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
            if (hwnd != null)
            {
                if (GetWindowRect(new HandleRef(null, hwnd), out rc))
                    return new Rectangle(rc.Left, rc.Top, rc.Right - rc.Left, rc.Bottom - rc.Top);
            }
            return Rectangle.Empty;
        }

        [DllImport("user32.dll")]
        internal static extern bool SetKeyboardState(byte[] lpKeyState);

        public static Keys GetModifiers()
        {
            Keys keys = Keys.None;
            if (IsShiftDown())
                keys |= Keys.Shift;
            if (IsControlDown())
                keys |= Keys.Control;
            if (IsAltDown())
                keys |= Keys.Alt;
            return keys;
        }

        public static bool IsKeyDown(Keys key)
        {
            return (GetAsyncKeyState(key) < 0);
        }

        public static bool IsShiftDown()
        {
            return (GetAsyncKeyState(Keys.ShiftKey) < 0);
        }

        public static bool IsControlDown()
        {
            return (GetAsyncKeyState(Keys.ControlKey) < 0);
        }

        public static bool IsWinDown()
        {
            return (GetAsyncKeyState(Keys.LWin) < 0 || GetAsyncKeyState(Keys.RWin) < 0);
        }

        public static bool IsAltDown()
        {
            return (GetAsyncKeyState(Keys.Menu) < 0);
        }

        public static bool IsModifierDown()
        {
            return IsShiftDown() || IsControlDown() || IsAltDown() || IsWinDown();
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetKeyboardState(byte[] lpKeyState);

        public static void VerifyKeyboardState(bool[] lpKeyState)
        {
            // Mark any keys that are not pressed as such
            GetKeyboardState(keyboardState);
            for (int i = 0; i < lpKeyState.Length; i++)
                if (keyboardState[i] < 0x80)
                    lpKeyState[i] = false;
        }

        public static void VerifyAsyncKeyboardState(bool[] lpKeyState)
        {
            // Mark any keys that are not pressed as such
            for (int i = 0; i < lpKeyState.Length; i++)
                if (GetAsyncKeyState((Keys) i) >= 0)
                    lpKeyState[i] = false;
        }

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public static readonly IntPtr HWND_TOP = new IntPtr(0);
        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;

            public override bool Equals(object obj)
            {
                if (obj is RECT)
                {
                    RECT rc = (RECT)obj;
                    return (rc.Left == Left && rc.Right == Right && rc.Top == Top && rc.Bottom == Bottom);
                }
                else if (obj is System.Drawing.Rectangle)
                {
                    System.Drawing.Rectangle rc = (System.Drawing.Rectangle)obj;
                    return (rc.Left == Left && rc.Right == Right && rc.Top == Top && rc.Bottom == Bottom);
                }
                return base.Equals(obj);
            }

            public static bool operator ==(RECT r1, RECT r2)
            {
                return r1.Equals(r2);
            }

            public static bool operator !=(RECT r1, RECT r2)
            {
                return !r1.Equals(r2);
            }

            public override int GetHashCode()
            {
                return (Left & 0xff) << 24 | (Top & 0xff) << 16 | (Right & 0xff) << 8 | (Bottom & 0xff);
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowRect(HandleRef hwnd, out RECT lpRect);

        public static Rectangle GetWindowRect(IntPtr hwnd)
        {
            RECT rc;
            GetWindowRect(new HandleRef(null, hwnd), out rc);
            return new Rectangle(rc.Left, rc.Top, rc.Right - rc.Left, rc.Bottom - rc.Top);
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool SetWindowText(IntPtr hwnd, String lpString);

        [Flags]
        public enum SetWindowPosFlags
        {
            None = 0,
            NOSIZE = 0x0001,
            NOMOVE = 0x0002,
            NOZORDER = 0x0004,
            NOREDRAW = 0x0008,
            NOACTIVATE = 0x0010,
            DRAWFRAME = 0x0020,
            FRAMECHANGED = 0x0020,
            SHOWWINDOW = 0x0040,
            HIDEWINDOW = 0x0080,
            NOCOPYBITS = 0x0100,
            NOOWNERZORDER = 0x0200,
            NOREPOSITION = 0x0200,
            NOSENDCHANGING = 0x0400,
            DEFERERASE = 0x2000,
            ASYNCWINDOWPOS = 0x4000,
            PosOnly = NOSIZE | NOZORDER,
            ZOnly = NOSIZE | NOMOVE | NOREPOSITION | NOACTIVATE,
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        // Find window by Caption only. Note you must pass IntPtr.Zero as the first parameter.
        [DllImport("user32.dll", EntryPoint = "FindWindow", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindowByCaption(IntPtr ZeroOnly, string lpWindowName);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, SetWindowPosFlags uFlags);

        private class SWPInfo
        {
            public IntPtr hWnd;
            public IntPtr hWndInsertAfter;
            public int X;
            public int Y;
            public int cx;
            public int cy;
            public SetWindowPosFlags uFlags;

            public SWPInfo(IntPtr hwnd, IntPtr hwndInsertAfter, int in_x, int in_y, int in_cx, int in_cy, SetWindowPosFlags flags)
            {
                hWnd = hwnd;
                hWndInsertAfter = hwndInsertAfter;
                X = in_x;
                Y = in_y;
                cx = in_cx;
                cy = in_cy;
                uFlags = flags;
            }
        }

        private static void SetWindowPosThread(object oInfo)
        {
            SWPInfo info = oInfo as SWPInfo;

            try
            {
                SetWindowPos(info.hWnd, info.hWndInsertAfter, info.X, info.Y, info.cx, info.cy, info.uFlags);
            }
            catch (Exception)
            {
            }
            SWPThread = null;
        }

        private static Thread SWPThread = null;

        public static void JoinSWPThread()
        {
            if (SWPThread == null)
                return;
            SWPThread.Join();
        }

        public static bool SetWindowPosAsync(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, SetWindowPosFlags uFlags)
        {
            // Calls SetWindowPos() from a thread so that a hung window will not hang this program as well
            // Only one SWPThread may be running at a time; an existing one (probably hung) will be aborted first.
            ParameterizedThreadStart ts = new ParameterizedThreadStart(SetWindowPosThread);
            if (SWPThread != null && SWPThread.IsAlive)
                SWPThread.Abort();
            SWPThread = new Thread(ts);
            SWPThread.Start(new SWPInfo(hWnd, hWndInsertAfter, X, Y, cx, cy, uFlags));
            return true;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public static void SetTooltipDelay(ListView lv, int showTime)
        {
            const int TTM_SETDELAYTIME = 0x400 + 3;
            const int TTDT_AUTOPOP = 2;
            const int LVM_GETTOOLTIPS = 0x1000 + 78;

            IntPtr tooltip = SendMessage(lv.Handle, LVM_GETTOOLTIPS, IntPtr.Zero, IntPtr.Zero);
            if (tooltip != IntPtr.Zero)
                SendMessage(tooltip, TTM_SETDELAYTIME, new IntPtr(TTDT_AUTOPOP), new IntPtr(showTime));
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern short VkKeyScan(char ch);

        public static IntPtr MakeLParam(ushort l, ushort h)
        {
            return new IntPtr(((Int32) h << 16) | (Int32) l);
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindow(IntPtr hWnd);

        // For Windows Mobile, replace user32.dll with coredll.dll
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        public static void AttachThreadInputToCurrentProcess(IntPtr window)
        {
            int pid = 0;
            uint tid1 = GetWindowThreadProcessId(window, out pid);
            uint tid2 = GetWindowThreadProcessId(Process.GetCurrentProcess().MainWindowHandle, out pid);
            AttachThreadInput(tid1, tid2, true);
        }

        public static void DetachThreadInputFromCurrentProcess(IntPtr window)
        {
            int pid = 0;
            uint tid1 = GetWindowThreadProcessId(window, out pid);
            uint tid2 = GetWindowThreadProcessId(Process.GetCurrentProcess().MainWindowHandle, out pid);
            AttachThreadInput(tid1, tid2, false);
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;

            public POINT(int x, int y)
            {
                this.X = x;
                this.Y = y;
            }

            public POINT(System.Drawing.Point pt) : this(pt.X, pt.Y) { }

            public static implicit operator System.Drawing.Point(POINT p)
            {
                return new System.Drawing.Point(p.X, p.Y);
            }

            public static implicit operator POINT(System.Drawing.Point p)
            {
                return new POINT(p.X, p.Y);
            }
        }

        public enum ShowWindowCommands
        {
            /// <summary>
            /// Hides the window and activates another window.
            /// </summary>
            Hide = 0,
            /// <summary>
            /// Activates and displays a window. If the window is minimized or
            /// maximized, the system restores it to its original size and position.
            /// An application should specify this flag when displaying the window
            /// for the first time.
            /// </summary>
            Normal = 1,
            /// <summary>
            /// Activates the window and displays it as a minimized window.
            /// </summary>
            ShowMinimized = 2,
            /// <summary>
            /// Maximizes the specified window.
            /// </summary>
            Maximize = 3, // is this the right value?
            /// <summary>
            /// Activates the window and displays it as a maximized window.
            /// </summary>      
            ShowMaximized = 3,
            /// <summary>
            /// Displays a window in its most recent size and position. This value
            /// is similar to <see cref="NativeMethods.ShowWindowCommand.Normal"/>, except
            /// the window is not activated.
            /// </summary>
            ShowNoActivate = 4,
            /// <summary>
            /// Activates the window and displays it in its current size and position.
            /// </summary>
            Show = 5,
            /// <summary>
            /// Minimizes the specified window and activates the next top-level
            /// window in the Z order.
            /// </summary>
            Minimize = 6,
            /// <summary>
            /// Displays the window as a minimized window. This value is similar to
            /// <see cref="NativeMethods.ShowWindowCommand.ShowMinimized"/>, except the
            /// window is not activated.
            /// </summary>
            ShowMinNoActive = 7,
            /// <summary>
            /// Displays the window in its current size and position. This value is
            /// similar to <see cref="NativeMethods.ShowWindowCommand.Show"/>, except the
            /// window is not activated.
            /// </summary>
            ShowNA = 8,
            /// <summary>
            /// Activates and displays the window. If the window is minimized or
            /// maximized, the system restores it to its original size and position.
            /// An application should specify this flag when restoring a minimized window.
            /// </summary>
            Restore = 9,
            /// <summary>
            /// Sets the show state based on the SW_* value specified in the
            /// STARTUPINFO structure passed to the CreateProcess function by the
            /// program that started the application.
            /// </summary>
            ShowDefault = 10,
            /// <summary>
            ///  <b>Windows 2000/XP:</b> Minimizes a window, even if the thread
            /// that owns the window is not responding. This flag should only be
            /// used when minimizing windows from a different thread.
            /// </summary>
            ForceMinimize = 11
        }

        /// <summary>
        /// Contains information about the placement of a window on the screen.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT
        {
            /// <summary>
            /// The length of the structure, in bytes. Before calling the GetWindowPlacement or SetWindowPlacement functions, set this member to sizeof(WINDOWPLACEMENT).
            /// <para>
            /// GetWindowPlacement and SetWindowPlacement fail if this member is not set correctly.
            /// </para>
            /// </summary>
            public int Length;

            /// <summary>
            /// Specifies flags that control the position of the minimized window and the method by which the window is restored.
            /// </summary>
            public int Flags;

            /// <summary>
            /// The current show state of the window.
            /// </summary>
            public ShowWindowCommands ShowCmd;

            /// <summary>
            /// The coordinates of the window's upper-left corner when the window is minimized.
            /// </summary>
            public POINT MinPosition;

            /// <summary>
            /// The coordinates of the window's upper-left corner when the window is maximized.
            /// </summary>
            public POINT MaxPosition;

            /// <summary>
            /// The window's coordinates when the window is in the restored position.
            /// </summary>
            public RECT NormalPosition;

            /// <summary>
            /// Gets the default (empty) value.
            /// </summary>
            public static WINDOWPLACEMENT Default
            {
                get
                {
                    WINDOWPLACEMENT result = new WINDOWPLACEMENT();
                    result.Length = Marshal.SizeOf(result);
                    return result;
                }
            }
        }

        /// <summary>
        /// Retrieves the show state and the restored, minimized, and maximized positions of the specified window.
        /// </summary>
        /// <param name="hWnd">
        /// A handle to the window.
        /// </param>
        /// <param name="lpwndpl">
        /// A pointer to the WINDOWPLACEMENT structure that receives the show state and position information.
        /// <para>
        /// Before calling GetWindowPlacement, set the length member to sizeof(WINDOWPLACEMENT). GetWindowPlacement fails if lpwndpl-> length is not set correctly.
        /// </para>
        /// </param>
        /// <returns>
        /// If the function succeeds, the return value is nonzero.
        /// <para>
        /// If the function fails, the return value is zero. To get extended error information, call GetLastError.
        /// </para>
        /// </returns>
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowPlacement(IntPtr hWnd, out WINDOWPLACEMENT lpwndpl);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr GetWindow(IntPtr hWnd, GetWindow_Cmd uCmd);

        public enum GetWindow_Cmd : uint
        {
            GW_HWNDFIRST = 0,
            GW_HWNDLAST = 1,
            GW_HWNDNEXT = 2,
            GW_HWNDPREV = 3,
            GW_OWNER = 4,
            GW_CHILD = 5,
            GW_ENABLEDPOPUP = 6
        }

        [DllImport("user32.dll")]
        internal static extern IntPtr GetTopWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetActiveWindow();

        public const int WM_ACTIVATE = 0x0006;
        public const int WM_ACTIVATEAPP = 0x001C;
        public const int WM_MOUSEWHEEL = 0x020A;
        public const int WM_MOUSEACTIVATE = 0x21;
        public const int WM_NCACTIVATE = 0x0086;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_WINDOWPOSCHANGING = 0x0046;
        public const int WM_MOVING = 0x0216;
        public const int WM_SIZING = 0x0214;
        public const int WM_ENTERSIZEMOVE = 0x231;
        public const int WM_CONTEXTMENU = 0x7B;
        public const int WM_INITDIALOG = 0x110;
        public const int WM_ENTERIDLE = 0x121;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int WM_SETCURSOR = 0x0020;
        public const int WM_PARENTNOTIFY = 0x210;
        public const int WM_SYSCOMMAND = 0x112;

        public const int SC_MINIMIZE = 0xF020;
        public const int SC_MAXIMIZE = 0xF030;
        public const int SC_RESTORE = 0xF120;

        public const int WMSZ_BOTTOM = 6;
        public const int WMSZ_BOTTOMLEFT = 7;
        public const int WMSZ_BOTTOMRIGHT = 8;
        public const int WMSZ_LEFT = 1;
        public const int WMSZ_RIGHT = 2;
        public const int WMSZ_TOP = 3;
        public const int WMSZ_TOPLEFT = 4;
        public const int WMSZ_TOPRIGHT = 5;

        [Flags]
        public enum ProcessAccessType
        {
            PROCESS_TERMINATE = (0x0001),
            PROCESS_CREATE_THREAD = (0x0002),
            PROCESS_SET_SESSIONID = (0x0004),
            PROCESS_VM_OPERATION = (0x0008),
            PROCESS_VM_READ = (0x0010),
            PROCESS_VM_WRITE = (0x0020),
            PROCESS_DUP_HANDLE = (0x0040),
            PROCESS_CREATE_PROCESS = (0x0080),
            PROCESS_SET_QUOTA = (0x0100),
            PROCESS_SET_INFORMATION = (0x0200),
            PROCESS_QUERY_INFORMATION = (0x0400)
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public IntPtr RegionSize;
            public MemoryState State;
            public uint Protect;
            public uint Type;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MEMORY_BASIC_INFORMATION64
        {
            public long BaseAddress;
            public long AllocationBase;
            public uint AllocationProtect;
            public long RegionSize;
            public MemoryState State;
            public uint Protect;
            public uint Type;
        }

        [Flags]
        public enum AllocationProtect : uint
        {
            PAGE_EXECUTE = 0x00000010,
            PAGE_EXECUTE_READ = 0x00000020,
            PAGE_EXECUTE_READWRITE = 0x00000040,
            PAGE_EXECUTE_WRITECOPY = 0x00000080,
            PAGE_NOACCESS = 0x00000001,
            PAGE_READONLY = 0x00000002,
            PAGE_READWRITE = 0x00000004,
            PAGE_WRITECOPY = 0x00000008,
            PAGE_GUARD = 0x00000100,
            PAGE_NOCACHE = 0x00000200,
            PAGE_WRITECOMBINE = 0x00000400
        }

        public enum MemoryState : uint
        {
            MEM_COMMIT = 0x1000,
            MEM_FREE = 0x10000,
            MEM_RESERVE = 0x2000
        }

        [DllImport("kernel32.dll")]
        internal static extern IntPtr OpenProcess(UInt32 dwDesiredAccess, Int32 bInheritHandle, UInt32 dwProcessId);

        [DllImport("kernel32.dll")]
        internal static extern Int32 CloseHandle(IntPtr hObject);

        [DllImport("kernel32.dll", EntryPoint="ReadProcessMemory")]
        private static extern bool ReadProcessMemory32(IntPtr hProcess, UIntPtr lpBaseAddress, [In, Out] byte[] buffer, UIntPtr size, out UInt32 lpNumberOfBytesRead);

        [DllImport("kernel32.dll", EntryPoint="ReadProcessMemory")]
        private static extern bool ReadProcessMemory64(IntPtr hProcess, UIntPtr lpBaseAddress, [In, Out] byte[] buffer, UIntPtr size, out long lpNumberOfBytesRead);

        public static bool ReadProcessMemory(IntPtr hProcess, ulong lpBaseAddress, [In, Out] byte[] buffer, ulong size, out long lpNumberOfBytesRead)
        {
            if (Extended.ScummVmBridge.IsBridgeHandle(hProcess))
                return Extended.ScummVmBridge.ReadVirtual(hProcess, lpBaseAddress, buffer, size, out lpNumberOfBytesRead);

            if (Environment.Is64BitProcess)
                return ReadProcessMemory64(hProcess, new UIntPtr(lpBaseAddress), buffer, new UIntPtr(size), out lpNumberOfBytesRead);

            if (lpBaseAddress > UInt32.MaxValue || lpBaseAddress + size > UInt32.MaxValue)
            {
                lpNumberOfBytesRead = 0;
                return false;   // Can't read upper memory of a 64-bit target process from a 32-bit host process
            }

            UInt32 numRead = 0;
            bool bResult = ReadProcessMemory32(hProcess, new UIntPtr(lpBaseAddress), buffer, new UIntPtr(size), out numRead);
            lpNumberOfBytesRead = numRead;
            return bResult;
        }

        [DllImport("kernel32.dll", EntryPoint="WriteProcessMemory")]
        private static extern bool WriteProcessMemory32(IntPtr hProcess, UIntPtr lpBaseAddress, [In, Out] byte[] buffer, UIntPtr size, out UInt32 lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", EntryPoint="WriteProcessMemory")]
        private static extern bool WriteProcessMemory64(IntPtr hProcess, UIntPtr lpBaseAddress, [In, Out] byte[] buffer, UIntPtr size, out long lpNumberOfBytesWritten);

        public static bool WriteProcessMemory(IntPtr hProcess, ulong lpBaseAddress, [In, Out] byte[] buffer, ulong size, out long lpNumberOfBytesWritten)
        {
            if (Extended.ScummVmBridge.IsBridgeHandle(hProcess))
                return Extended.ScummVmBridge.WriteVirtual(hProcess, lpBaseAddress, buffer, size, out lpNumberOfBytesWritten);

            if (Environment.Is64BitProcess)
                return WriteProcessMemory64(hProcess, new UIntPtr(lpBaseAddress), buffer, new UIntPtr(size), out lpNumberOfBytesWritten);

            if (lpBaseAddress > UInt32.MaxValue || lpBaseAddress + size > UInt32.MaxValue)
            {
                lpNumberOfBytesWritten = 0;
                return false;   // Can't read upper memory of a 64-bit target process from a 32-bit host process
            }

            UInt32 numWritten = 0;
            bool bResult = WriteProcessMemory32(hProcess, new UIntPtr(lpBaseAddress), buffer, new UIntPtr(size), out numWritten);
            lpNumberOfBytesWritten = numWritten;
            return bResult;
        }

        [DllImport("kernel32.dll")]
        internal static extern IntPtr VirtualQueryEx(IntPtr hProcess, UIntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, UIntPtr dwLength);

        [DllImport("kernel32.dll", EntryPoint="VirtualQueryEx")]
        internal static extern IntPtr VirtualQueryEx64(IntPtr hProcess, IntPtr lpAddress, out MEMORY_BASIC_INFORMATION64 lpBuffer, UIntPtr dwLength);

        public static int QueryMemory(IntPtr hProcess, ulong lpAddress, out MEMORY_BASIC_INFORMATION64 lpBuffer, uint dwLength)
        {
            if (Environment.Is64BitProcess)
                return (int) VirtualQueryEx64(hProcess, (IntPtr) lpAddress, out lpBuffer, new UIntPtr(dwLength));

            if (lpAddress > UInt32.MaxValue)
            {
                lpBuffer = new MEMORY_BASIC_INFORMATION64();
                return 0;   // Can't read upper memory of a 64-bit target process from a 32-bit host process
            }

            MEMORY_BASIC_INFORMATION info;
            int iResult = (int) VirtualQueryEx(hProcess, new UIntPtr(lpAddress), out info, new UIntPtr((uint) Marshal.SizeOf(typeof(NativeMethods.MEMORY_BASIC_INFORMATION))));
            lpBuffer.AllocationBase = (long) info.AllocationBase;
            lpBuffer.AllocationProtect = info.AllocationProtect;
            lpBuffer.BaseAddress = (long) info.BaseAddress;
            lpBuffer.Protect = info.Protect;
            lpBuffer.RegionSize = (long) info.RegionSize;
            lpBuffer.State = info.State;
            lpBuffer.Type = info.Type;
            return iResult;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumChildWindows(IntPtr hwndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [Flags()]
        public enum RedrawWindowFlags : uint
        {
            /// <summary>
            /// Invalidates the rectangle or region that you specify in lprcUpdate or hrgnUpdate.
            /// You can set only one of these parameters to a non-NULL value. If both are NULL, RDW_INVALIDATE invalidates the entire window.
            /// </summary>
            Invalidate = 0x1,

            /// <summary>Causes the OS to post a WM_PAINT message to the window regardless of whether a portion of the window is invalid.</summary>
            InternalPaint = 0x2,

            /// <summary>
            /// Causes the window to receive a WM_ERASEBKGND message when the window is repainted.
            /// Specify this value in combination with the RDW_INVALIDATE value; otherwise, RDW_ERASE has no effect.
            /// </summary>
            Erase = 0x4,

            /// <summary>
            /// Validates the rectangle or region that you specify in lprcUpdate or hrgnUpdate.
            /// You can set only one of these parameters to a non-NULL value. If both are NULL, RDW_VALIDATE validates the entire window.
            /// This value does not affect internal WM_PAINT messages.
            /// </summary>
            Validate = 0x8,

            NoInternalPaint = 0x10,

            /// <summary>Suppresses any pending WM_ERASEBKGND messages.</summary>
            NoErase = 0x20,

            /// <summary>Excludes child windows, if any, from the repainting operation.</summary>
            NoChildren = 0x40,

            /// <summary>Includes child windows, if any, in the repainting operation.</summary>
            AllChildren = 0x80,

            /// <summary>Causes the affected windows, which you specify by setting the RDW_ALLCHILDREN and RDW_NOCHILDREN values, to receive WM_ERASEBKGND and WM_PAINT messages before the RedrawWindow returns, if necessary.</summary>
            UpdateNow = 0x100,

            /// <summary>
            /// Causes the affected windows, which you specify by setting the RDW_ALLCHILDREN and RDW_NOCHILDREN values, to receive WM_ERASEBKGND messages before RedrawWindow returns, if necessary.
            /// The affected windows receive WM_PAINT messages at the ordinary time.
            /// </summary>
            EraseNow = 0x200,

            Frame = 0x400,

            NoFrame = 0x800
        }

        public enum DeferWindowPosCommands : uint
        {
            ///<Summary>Draws a frame (defined in the window's class description) around the window.</Summary>
            SWP_DRAWFRAME = 0x0020,

            ///<Summary>Sends a WM_NCCALCSIZE message to the window, even if the window's size is not being changed. If this flag is not specified, WM_NCCALCSIZE is sent only when the window's size is being changed.</Summary>
            SWP_FRAMECHANGED = 0x0020,

            ///<Summary>Hides the window.</Summary>
            SWP_HIDEWINDOW = 0x0080,

            ///<Summary>Does not activate the window. If this flag is not set, the window is activated and moved to the top of either the topmost or non-topmost group (depending on the setting of the hWndInsertAfter parameter).</Summary>
            SWP_NOACTIVATE = 0x0010,

            ///<Summary>Discards the entire contents of the client area. If this flag is not specified, the valid contents of the client area are saved and copied back into the client area after the window is sized or repositioned.</Summary>
            SWP_NOCOPYBITS = 0x0100,

            ///<Summary>Retains the current position (ignores the x and y parameters).</Summary>
            SWP_NOMOVE = 0x0002,

            ///<Summary>Does not change the owner window's position in the Z order.</Summary>
            SWP_NOOWNERZORDER = 0x0200,

            ///<Summary>Does not redraw changes. If this flag is set, no repainting of any kind occurs. This applies to the client area, the nonclient area (including the title bar and scroll bars), and any part of the parent window uncovered as a result of the window being moved. When this flag is set, the application must explicitly invalidate or redraw any parts of the window and parent window that need redrawing.</Summary>
            SWP_NOREDRAW = 0x0008,

            ///<Summary>Same as the SWP_NOOWNERZORDER flag.</Summary>
            SWP_NOREPOSITION = 0x0200,

            ///<Summary>Prevents the window from receiving the WM_WINDOWPOSCHANGING message.</Summary>
            SWP_NOSENDCHANGING = 0x0400,

            ///<Summary>Retains the current size (ignores the cx and cy parameters).</Summary>
            SWP_NOSIZE = 0x0001,

            ///<Summary>Retains the current Z order (ignores the hWndInsertAfter parameter).</Summary>
            SWP_NOZORDER = 0x0004,

            ///<Summary>Displays the window.</Summary>
            SWP_SHOWWINDOW = 0x0040
        };

        public static string GetWindowText(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, 512);
            return sb.ToString();
        }

        public static string GetClassName(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(512);
            GetClassName(hWnd, sb, 512);
            return sb.ToString();
        }

        public const int WM_SETREDRAW = 11;

        public static void SuspendDrawing(Control parent)
        {
            SendMessage(parent.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        }

        public static void SuspendDrawing(IntPtr hWnd)
        {
            SendMessage(hWnd, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        }

        public static void ResumeDrawing(Control parent)
        {
            SendMessage(parent.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            parent.Refresh();
        }

        [DllImport("user32.dll")]
        static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, RedrawWindowFlags flags);

        public static void ResumeDrawing(IntPtr hWnd, bool bRedraw = true)
        {
            SendMessage(hWnd, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
            RedrawWindow(hWnd, IntPtr.Zero, IntPtr.Zero, RedrawWindowFlags.Erase | RedrawWindowFlags.Frame | RedrawWindowFlags.Invalidate | RedrawWindowFlags.AllChildren);
        }

        [DllImport("user32.dll")]
        internal static extern IntPtr BeginDeferWindowPos(int nNumWindows);

        [DllImport("user32.dll")]
        internal static extern IntPtr DeferWindowPos(IntPtr hWinPosInfo, IntPtr hWnd,
           IntPtr hWndInsertAfter, int x, int y, int cx, int cy, [MarshalAs(UnmanagedType.U4)]DeferWindowPosCommands uFlags);

        [DllImport("user32.dll")]
        internal static extern bool EndDeferWindowPos(IntPtr hWinPosInfo);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        public const int GWL_EXSTYLE = (-20);
        const UInt32 WS_EX_TOPMOST = 0x0008;

        public static bool IsWindowTopmost(IntPtr hWnd)
        {
            return ((GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0);
        }

        [DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
        internal static extern int GetScrollPos(IntPtr hWnd, int nBar);

        [DllImport("user32.dll")]
        internal static extern int SetScrollPos(IntPtr hWnd, int nBar, int nPos, bool bRedraw);

        public const int SB_HORZ = 0x0;
        public const int SB_VERT = 0x1;

        public static bool IsMinimized(IntPtr hWnd)
        {
            WINDOWPLACEMENT wpl = WINDOWPLACEMENT.Default;
            if (GetWindowPlacement(hWnd, out wpl))
                if (wpl.ShowCmd == ShowWindowCommands.ShowMinimized)
                    return true;
            return false;
        }

        [DllImport("user32.dll")]
        internal static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetParent", SetLastError = true)]
        internal static extern IntPtr SetParent(IntPtr hWndChild, IntPtr hWndNewParent);

        public static void SetShowInTaskbar(IntPtr hWndMain, IntPtr hWnd, bool bShow)
        {
            int iLong = GetWindowLong(hWnd, GWL_EXSTYLE);
            if (bShow)
            {
                iLong |= WS_EX_APPWINDOW;
                SetParent(hWnd, IntPtr.Zero);
            }
            else
            {
                iLong &= ~WS_EX_APPWINDOW;
                SetParent(hWnd, hWndMain);
            }
            SetWindowLong(hWnd, GWL_EXSTYLE, iLong);
        }

        public enum DWMWINDOWATTRIBUTE : uint
        {
            NCRenderingEnabled = 1,
            NCRenderingPolicy,
            TransitionsForceDisabled,
            AllowNCPaint,
            CaptionButtonBounds,
            NonClientRtlLayout,
            ForceIconicRepresentation,
            Flip3DPolicy,
            ExtendedFrameBounds,
            HasIconicBitmap,
            DisallowPeek,
            ExceludedFromPeek,
            Cloak,
            Cloaked,
            FreezeRepresentation
        }

        [DllImport("dwmapi.dll")]
        internal static extern int DwmGetWindowAttribute(IntPtr hwnd, DWMWINDOWATTRIBUTE dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        internal static extern int DwmSetWindowAttribute(IntPtr hwnd, DWMWINDOWATTRIBUTE dwAttribute, ref RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        internal static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        public enum DEVICE_SCALE_FACTOR : uint
        {
            DEVICE_SCALE_FACTOR_INVALID = 0,
            SCALE_100_PERCENT = 100,
            SCALE_120_PERCENT = 120,
            SCALE_125_PERCENT = 125,
            SCALE_140_PERCENT = 140,
            SCALE_150_PERCENT = 150,
            SCALE_160_PERCENT = 160,
            SCALE_175_PERCENT = 175,
            SCALE_180_PERCENT = 180,
            SCALE_200_PERCENT = 200,
            SCALE_225_PERCENT = 225,
            SCALE_250_PERCENT = 250,
            SCALE_300_PERCENT = 300,
            SCALE_350_PERCENT = 350,
            SCALE_400_PERCENT = 400,
            SCALE_450_PERCENT = 450,
            SCALE_500_PERCENT = 500
        }

        public const uint MONITOR_DEFAULTTONULL = 0;
        public const uint MONITOR_DEFAULTTOPRIMARY = 1;
        public const uint MONITOR_DEFAULTTONEAREST = 2;

        [DllImport("user32.dll")]
        internal static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("Shcore.dll")]
        internal static extern int GetScaleFactorForMonitor(IntPtr hMon, out DEVICE_SCALE_FACTOR pScale);

        public static Rectangle GetClientRect(IntPtr hWnd)
        {
            RECT rc = new RECT();
            GetClientRect(hWnd, out rc);
            return new Rectangle(rc.Left, rc.Top, rc.Right - rc.Left, rc.Bottom - rc.Top);
        }

        public static Rectangle GetExtendedWindowRect(IntPtr hWnd)
        {
            NativeMethods.RECT rc = new RECT();
            try
            {
                if (DwmGetWindowAttribute(hWnd, DWMWINDOWATTRIBUTE.ExtendedFrameBounds, out rc, Marshal.SizeOf(rc)) != 0)
                    GetWindowRect(new HandleRef(null, hWnd), out rc);
                else
                {
                    // The extended frame bounds are used by the physical device (which ignores display scaling).
                    // We want the borders WITH the display scaling ... so... math.
                    IntPtr monitor = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
                    GetScaleFactorForMonitor(monitor, out DEVICE_SCALE_FACTOR scale);
                    rc.Left = rc.Left * 100 / (int)scale;
                    rc.Right = rc.Right * 100 / (int)scale;
                    rc.Top = rc.Top * 100 / (int)scale;
                    rc.Bottom = rc.Bottom * 100 / (int)scale;
                }
            }
            catch (DllNotFoundException)
            {
                GetWindowRect(new HandleRef(null, hWnd), out rc);
            }
            return new Rectangle(rc.Left, rc.Top, rc.Right - rc.Left, rc.Bottom - rc.Top);
        }
        public static void SetExtendedWindowPosition(IntPtr hWnd, Point pt)
        {
            NativeMethods.RECT rc = new RECT();
            rc.Left = pt.X;
            rc.Top = pt.Y;

            Rectangle rcExt = GetExtendedWindowRect(hWnd);
            rc.Right = rc.Left + rcExt.Width;
            rc.Bottom = rc.Top + rcExt.Height;

            SetWindowPosAsync(hWnd, IntPtr.Zero, pt.X, pt.Y, 0, 0, NativeMethods.SetWindowPosFlags.PosOnly);
            try
            {
                DwmSetWindowAttribute(hWnd, DWMWINDOWATTRIBUTE.ExtendedFrameBounds, ref rc, Marshal.SizeOf(rc));
            }
            catch (DllNotFoundException)
            {
            }
        }

        public static void SetExtendedWindowPosition(IntPtr hWnd, Rectangle rcSize)
        {
            NativeMethods.RECT rc = new RECT();
            rc.Left = rcSize.Left;
            rc.Top = rcSize.Top;
            rc.Right = rcSize.Right;
            rc.Bottom = rcSize.Bottom;

            SetWindowPosAsync(hWnd, IntPtr.Zero, rcSize.X, rcSize.Y, rcSize.Width, rcSize.Height, NativeMethods.SetWindowPosFlags.None);
            try
            {
                DwmSetWindowAttribute(hWnd, DWMWINDOWATTRIBUTE.ExtendedFrameBounds, ref rc, Marshal.SizeOf(rc));
            }
            catch (DllNotFoundException)
            {
            }
        }

        internal struct IconInfo
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetIconInfo(IntPtr hIcon, ref IconInfo pIconInfo);

        [DllImport("user32.dll")]
        internal static extern IntPtr CreateIconIndirect(ref IconInfo icon);

        public static Cursor CreateCursor(Icon icon, int xHotSpot, int yHotSpot)
        {
            IconInfo tmp = new IconInfo();
            GetIconInfo(icon.Handle, ref tmp);
            tmp.xHotspot = xHotSpot;
            tmp.yHotspot = yHotSpot;
            tmp.fIcon = false;
            return new Cursor(CreateIconIndirect(ref tmp));
        }

        [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Auto)]
        internal static extern IntPtr GetParent(IntPtr hWnd);

        // False positive; POINT is always 8 bytes
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Microsoft.Portability", "CA1901:PInvokeDeclarationsShouldBePortable", MessageId = "0"), DllImport("user32.dll")]
        internal static extern IntPtr WindowFromPoint(POINT Point);

        public static IntPtr WindowAtPoint(Point pt)
        {
            IntPtr hWnd = WindowFromPoint(new POINT(pt));
            IntPtr hOwner = IntPtr.Zero;
            do
            {
                hOwner = GetParent(hWnd);
                if (hOwner != IntPtr.Zero)
                    hWnd = hOwner;
            } while (hOwner != IntPtr.Zero);
            return hWnd;
        }

        public static void AddKeysForChar(List<NativeMethods.INPUT> list, char c)
        {
            if (c >= 'A' && c <= 'Z')
            {
                list.Add(CreateKeyInput(Keys.LShiftKey, true));
                list.Add(CreateKeyInput(Keys.A + (c - 'A'), true));
                list.Add(CreateKeyInput(Keys.A + (c - 'A'), false));
                list.Add(CreateKeyInput(Keys.LShiftKey, false));
            }
            else if (c >= 'a' && c <= 'z')
            {
                list.Add(CreateKeyInput(Keys.A + (c - 'a'), true));
                list.Add(CreateKeyInput(Keys.A + (c - 'a'), false));
            }
            else if (c >= '0' && c <= '9')
            {
                list.Add(CreateKeyInput(Keys.D0 + (c - '0'), true));
                list.Add(CreateKeyInput(Keys.D0 + (c - '0'), false));
            }
            else
            {
                switch (c)
                {
                    case '~':
                    case '!':
                    case '@':
                    case '#':
                    case '$':
                    case '%':
                    case '^':
                    case '&':
                    case '*':
                    case '(':
                    case ')':
                    case '_':
                    case '+':
                    case '[':
                    case ']':
                    case '{':
                    case '}':
                    case '|':
                    case ':':
                    case '\"':
                    case '<':
                    case '>':
                    case '?':
                        list.Add(CreateKeyInput(Keys.LShiftKey, true));
                        list.Add(CreateKeyInput(KeyForChar(c), true));
                        list.Add(CreateKeyInput(KeyForChar(c), false));
                        list.Add(CreateKeyInput(Keys.LShiftKey, false));
                        break;
                    case '`':
                    case '-':
                    case '=':
                    case '\\':
                    case ';':
                    case '\'':
                    case ',':
                    case '.':
                    case '/':
                    case ' ':
                        list.Add(CreateKeyInput(KeyForChar(c), true));
                        list.Add(CreateKeyInput(KeyForChar(c), false));
                        break;
                }
            }
        }

        public static Keys KeyForChar(char c)
        {
            switch(c)
            {
                case '`':
                case '~': return Keys.Oemtilde;
                case '!': return Keys.D1;
                case '@': return Keys.D2;
                case '#': return Keys.D3;
                case '$': return Keys.D4;
                case '%': return Keys.D5;
                case '^': return Keys.D6;
                case '&': return Keys.D7;
                case '*': return Keys.D8;
                case '(': return Keys.D9;
                case ')': return Keys.D0;
                case '-':
                case '_': return Keys.OemMinus;
                case '=':
                case '+': return Keys.Oemplus;
                case '{':
                case '[': return Keys.OemOpenBrackets;
                case '}':
                case ']': return Keys.OemCloseBrackets;
                case '|':
                case '\\': return Keys.OemPipe;
                case ':':
                case ';': return Keys.OemSemicolon;
                case '\'':
                case '\"': return Keys.OemQuotes;
                case ',':
                case '<': return Keys.Oemcomma;
                case '.':
                case '>': return Keys.OemPeriod;
                case '/':
                case '?': return Keys.OemQuestion;
                case ' ': return Keys.Space;
                default:
                    if (c >= 'A' && c <= 'Z')
                        return Keys.A + (c - 'A');
                    else if (c >= 'a' && c <= 'z')
                        return Keys.A + (c - 'a');
                    else if (c >= '0' && c <= '9')
                        return Keys.A + (c - '0');
                    return Keys.None;
            }
        }

        public static Keys KeyForSpecialString(string str, ref int index)
        {
            switch(Char.ToLower(str[index]))
            {
                case 'p': return Keys.Apps;
                case 'a': return Keys.LMenu;
                case 's': return Keys.LShiftKey;
                case 'c': return Keys.LControlKey;
                case 'w': return Keys.LWin;
                case 'u': return Keys.Up;
                case 'd': return Keys.Down;
                case 'l': return Keys.Left;
                case 'r': return Keys.Right;
                case 'b': return Keys.Back;
                case 'e': return Keys.Escape;
                case 't': return Keys.Tab;
                case 'n': return Keys.Enter;
                case '{':
                    int iEnd = str.IndexOf('}', index);
                    if (iEnd == -1)
                    {
                        index = str.Length;
                        return Keys.None;
                    }
                    if (iEnd == index + 1)
                        return Keys.None;
                    string strSpecial = str.Substring(index + 1, iEnd - index - 1);
                    index = iEnd;
                    switch (Char.ToLower(strSpecial[0]))
                    {
                        case 'n':
                            int iNumKey = strSpecial[1] - '0';
                            if (iNumKey >= 0 && iNumKey <= 9)
                                return Keys.NumPad0 + (iNumKey);
                            switch (strSpecial[1])
                            {
                                case '*': return Keys.Multiply;
                                case '+': return Keys.Add;
                                case '-': return Keys.Subtract;
                                case '/': return Keys.Divide;
                                case '.': return Keys.Decimal;
                                default: return Keys.None;
                            }
                        case 'f':
                            int iFKey = 0;
                            if (Int32.TryParse(strSpecial.Substring(1), out iFKey))
                                return Keys.F1 + iFKey - 1;
                            return Keys.None;
                        case 'p':
                            string strLower = strSpecial.ToLower();
                            if (strLower.Contains("d"))
                                return Keys.PageDown;
                            else if (strLower.Contains("u"))
                                return Keys.PageUp;
                            else if (strLower.Contains("r"))
                                return Keys.PrintScreen;
                            else if (strLower.Contains("a"))
                                return Keys.Pause;
                            return Keys.None;
                        case 'i': return Keys.Insert;
                        case 'h': return Keys.Home;
                        case 'e': return Keys.End;
                        case 'd': return Keys.Delete;
                        default: return Keys.None;
                    }
                default: return KeyForChar(str[index]);
            }
        }

        public static INPUT[] SpecialKeyInputs(string str, ref int index)
        {
            switch (str[index])
            {
                case 'p': return new INPUT[] { CreateKeyInput(Keys.Apps, true) };
                case 'P': return new INPUT[] { CreateKeyInput(Keys.Apps, false) };
                case 'a': return new INPUT[] { CreateKeyInput(Keys.LMenu, true) };
                case 'A': return new INPUT[] { CreateKeyInput(Keys.LMenu, false) };
                case 's': return new INPUT[] { CreateKeyInput(Keys.LShiftKey, true) };
                case 'S': return new INPUT[] { CreateKeyInput(Keys.LShiftKey, false) };
                case 'c': return new INPUT[] { CreateKeyInput(Keys.LControlKey, true) };
                case 'C': return new INPUT[] { CreateKeyInput(Keys.LControlKey, false) };
                case 'w': return new INPUT[] { CreateKeyInput(Keys.LWin, true) };
                case 'W': return new INPUT[] { CreateKeyInput(Keys.LWin, false) };
                default:
                    Keys key = KeyForSpecialString(str, ref index);
                    return new INPUT[] { CreateKeyInput(key, true), CreateKeyInput(key, false) };
            }
        }

        public static List<INPUT> InputsForSendString(string strSend)
        {
            List<INPUT> list = new List<INPUT>(strSend.Length);
            int i = 0;
            while (i < strSend.Length)
            {
                if (strSend[i] != '\\')
                    AddKeysForChar(list, strSend[i]);
                else
                {
                    i++;
                    list.AddRange(SpecialKeyInputs(strSend, ref i));
                }
                i++;
            }
            return list;
        }


        public static void MinimizeWindow(IntPtr hWnd)
        {
            PostMessage(hWnd, WM_SYSCOMMAND, (IntPtr)SC_MINIMIZE, IntPtr.Zero);
        }

        public static void MaximizeWindow(IntPtr hWnd)
        {
            PostMessage(hWnd, WM_SYSCOMMAND, (IntPtr)SC_MAXIMIZE, IntPtr.Zero);
        }

        public static void RestoreWindow(IntPtr hWnd)
        {
            PostMessage(hWnd, WM_SYSCOMMAND, (IntPtr)SC_RESTORE, IntPtr.Zero);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern IntPtr LoadLibrary(string lpFileName);

        [DllImport("msvcrt.dll", CallingConvention = CallingConvention.Cdecl)]
        internal static extern int memcmp(byte[] b1, byte[] b2, long count);

        public enum SystemMetric : int
        {
            SM_CXBORDER = 5,
            SM_CXEDGE = 45,
            SM_CXPADDEDBORDER = 92,
            SM_CYBORDER = 6,
            SM_CYFIXEDFRAME = 8
        }

        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(SystemMetric smIndex);
    }
}
