using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("RixorTill")]
[assembly: System.Reflection.AssemblyProduct("RixorTill")]
[assembly: System.Reflection.AssemblyVersion("1.1.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.1.1.0")]

namespace RixorTillApp
{
    public enum TilingMode
    {
        Split,
        MasterStack,
        MasterRight,
        MasterTop,
        MasterBottom,
        CenteredMaster,
        Deck,
        ThreeColumn,
        Grid,
        Monocle,
        Columns,
        Rows,
        Dwindle,
        Bsp
    }

    public enum AnimationStyle
    {
        SmoothSpring,
        EaseOutCubic,
        SpringPop,
        ZoomFromCenter,
        SlideUp,
        LinearGlide
    }

    public enum CornerPreference
    {
        Default = 0,
        Sharp = 1,
        Rounded = 2,
        SmallRounded = 3
    }

    public static class ThemePalette
    {
        public static readonly string[] Names = new[]
        {
            "Cyan", "Lavender", "Emerald", "Amber", "Rose", "Sky"
        };

        public static Color GetAccent(string name)
        {
            switch (name)
            {
                case "Lavender": return Color.FromArgb(167, 139, 250);
                case "Emerald": return Color.FromArgb(52, 211, 153);
                case "Amber": return Color.FromArgb(251, 191, 36);
                case "Rose": return Color.FromArgb(251, 113, 133);
                case "Sky": return Color.FromArgb(56, 189, 248);
                default: return Color.FromArgb(34, 211, 238);
            }
        }

        public static Color InactiveBorder = Color.FromArgb(46, 58, 77);
    }

    public class ModeInfo
    {
        public TilingMode Mode;
        public string Id;
        public string Title;
        public string Description;
        public string HotkeyLabel;
        public Keys HotkeyKey;
        public int HotkeyId;

        public ModeInfo(TilingMode mode, string id, string title, string description, string hotkeyLabel, Keys hotkeyKey, int hotkeyId)
        {
            Mode = mode;
            Id = id;
            Title = title;
            Description = description;
            HotkeyLabel = hotkeyLabel;
            HotkeyKey = hotkeyKey;
            HotkeyId = hotkeyId;
        }
    }

    public class AppRule
    {
        public string ProcessName = "";
        public string Action = "Float"; // "Float", "Ignore", "Workspace"
        public int Workspace = 1;       // 1..9 when Action == "Workspace"

        public override string ToString()
        {
            if (string.Equals(Action, "Workspace", StringComparison.OrdinalIgnoreCase))
            {
                return string.Format("{0}   →   Open on Workspace {1}", ProcessName, Math.Max(1, Math.Min(9, Workspace)));
            }
            return string.Format("{0}   →   Always {1}", ProcessName, Action);
        }
    }

    public class AppConfig
    {
        public int ConfigVersion = 6;
        public string TilingMode = "master_stack";
        public double MasterRatio = 0.55;
        public int InnerGap = 10;
        public int OuterGap = 12;
        public bool AnimateWindows = true;
        public int AnimationDurationMs = 190;
        public int AnimationStaggerMs = 10;
        public string AnimationStyle = "SmoothSpring";
        public bool AutoTile = true;
        public bool IncludeSelf = false;
        public bool FocusedBorderEnabled = true;
        public string ThemeColor = "Cyan";
        public string CornerStyle = "SmallRounded";
        public bool DimUnfocused = false;
        public int UnfocusedOpacity = 96;
        public List<string> ExcludedProcesses = new List<string>();
        public List<AppRule> AppRules = new List<AppRule>();
    }

    public class WindowItem
    {
        public IntPtr Handle;
        public string Title;
        public string ProcessName;
        public string ClassName;
        public Rectangle OriginalRect;

        public override string ToString()
        {
            string label = string.IsNullOrWhiteSpace(Title) ? ProcessName : Title;
            if (label.Length > 52) label = label.Substring(0, 49) + "...";
            return string.Format("{0}  [{1}]", label, ProcessName);
        }
    }

    internal class ActiveAnimation
    {
        public IntPtr Handle;
        public Rectangle StartRect;
        public Rectangle TargetRect;
        public Rectangle MonitorArea;
        public Rectangle BorderDelta;
        public Rectangle LastAppliedRect;
        public double StartTickMs;
        public int DurationMs;
        public AnimationStyle Style;
        public bool IsNewWindow;
    }

    internal static class Native
    {
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPLACEMENT
        {
            public int length;
            public int flags;
            public int showCmd;
            public POINT ptMinPosition;
            public POINT ptMaxPosition;
            public RECT rcNormalPosition;
        }

        [DllImport("user32.dll")]
        public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll")]
        public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        public const uint MONITOR_DEFAULTTONEAREST = 2;
        public static readonly IntPtr HWND_TOP = IntPtr.Zero;

        public static Rectangle GetMonitorBounds(IntPtr hWnd)
        {
            try
            {
                IntPtr hMon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    var mi = new MONITORINFO();
                    mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(hMon, ref mi))
                    {
                        return Rectangle.FromLTRB(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right, mi.rcMonitor.Bottom);
                    }
                }
            }
            catch { }
            return Screen.FromHandle(hWnd).Bounds;
        }

        public static Rectangle GetMonitorWorkArea(IntPtr hWnd)
        {
            try
            {
                IntPtr hMon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    var mi = new MONITORINFO();
                    mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                    if (GetMonitorInfo(hMon, ref mi))
                    {
                        return Rectangle.FromLTRB(mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right, mi.rcWork.Bottom);
                    }
                }
            }
            catch { }
            return Screen.FromHandle(hWnd).WorkingArea;
        }

        public static string GetMonitorKey(IntPtr hWnd)
        {
            try
            {
                IntPtr hMon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero) return hMon.ToInt64().ToString();
            }
            catch { }
            return Screen.FromHandle(hWnd).DeviceName;
        }

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
            public SIZE(int x, int y) { cx = x; cy = y; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref uint pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern IntPtr BeginDeferWindowPos(int nNumWindows);

        [DllImport("user32.dll")]
        public static extern IntPtr DeferWindowPos(IntPtr hWinPosInfo, IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern bool EndDeferWindowPos(IntPtr hWinPosInfo);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint uPeriod);

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOCOPYBITS = 0x0100;
        public const uint SWP_NOOWNERZORDER = 0x0200;
        public const uint SWP_DEFERERASE = 0x2000;
        public const uint GW_HWNDPREV = 3;

        public const uint WM_CLOSE = 0x0010;
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;
        public const int HOTKEY_CYCLE_MODE = 9001;
        public const int HOTKEY_TILE_NOW = 9002;
        public const int HOTKEY_TOGGLE_PAUSE = 9003;
        public const int HOTKEY_SHOW_PANEL = 9004;
        public const int HOTKEY_CYCLE_PREV = 9005;

        public const int SW_HIDE = 0;
        public const int SW_MAXIMIZE = 3;
        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_MINIMIZE = 6;

        public const int GWL_STYLE = -16;
        public const int GWL_EXSTYLE = -20;
        public const int WS_THICKFRAME = 0x00040000;
        public const int WS_MAXIMIZEBOX = 0x00010000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const uint LWA_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const int ULW_ALPHA = 0x02;
        public const uint GW_OWNER = 4;
        public const int SW_SHOWNORMAL = 1;
        public const int SW_RESTORE = 9;
        public const int DWMWA_CLOAKED = 14;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        public const int DWMWA_BORDER_COLOR = 34;
        public const uint DWMWA_COLOR_DEFAULT = 0xFFFFFFFF;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;

        public static void ApplyBorderColor(IntPtr hWnd, Color? color)
        {
            try
            {
                uint colorRef = color.HasValue
                    ? (uint)(color.Value.R | (color.Value.G << 8) | (color.Value.B << 16))
                    : DWMWA_COLOR_DEFAULT;
                DwmSetWindowAttribute(hWnd, DWMWA_BORDER_COLOR, ref colorRef, Marshal.SizeOf(typeof(uint)));
            }
            catch { }
        }

        public static void ApplyCornerPreference(IntPtr hWnd, CornerPreference pref)
        {
            try
            {
                int val = (int)pref;
                DwmSetWindowAttribute(hWnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref val, Marshal.SizeOf(typeof(int)));
            }
            catch { }
        }

        public static void ApplyWindowOpacity(IntPtr hWnd, byte alpha)
        {
            try
            {
                int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
                if (alpha >= 255)
                {
                    if ((ex & WS_EX_LAYERED) != 0)
                    {
                        SetLayeredWindowAttributes(hWnd, 0, 255, LWA_ALPHA);
                        SetWindowLong(hWnd, GWL_EXSTYLE, ex & ~WS_EX_LAYERED);
                    }
                }
                else
                {
                    if ((ex & WS_EX_LAYERED) == 0)
                    {
                        SetWindowLong(hWnd, GWL_EXSTYLE, ex | WS_EX_LAYERED);
                    }
                    SetLayeredWindowAttributes(hWnd, 0, alpha, LWA_ALPHA);
                }
            }
            catch { }
        }

        public static void EnsureUnmaximized(IntPtr hWnd, Rectangle? targetHint)
        {
            if (!IsZoomed(hWnd)) return;

            var wp = new WINDOWPLACEMENT();
            wp.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT));
            if (GetWindowPlacement(hWnd, ref wp))
            {
                wp.showCmd = SW_SHOWNORMAL;
                if (targetHint.HasValue)
                {
                    Rectangle t = targetHint.Value;
                    Rectangle mon = GetMonitorBounds(hWnd);
                    Rectangle work = GetMonitorWorkArea(hWnd);
                    int offX = work.X - mon.X;
                    int offY = work.Y - mon.Y;
                    wp.rcNormalPosition = new RECT
                    {
                        Left = t.Left - offX,
                        Top = t.Top - offY,
                        Right = t.Right - offX,
                        Bottom = t.Bottom - offY
                    };
                }
                SetWindowPlacement(hWnd, ref wp);
            }
            else
            {
                ShowWindow(hWnd, SW_RESTORE);
            }
        }

        public static Rectangle GetVisualRect(IntPtr hWnd)
        {
            RECT r;
            try
            {
                int hr = DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT)));
                if (hr == 0)
                {
                    return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                }
            }
            catch { }
            if (GetWindowRect(hWnd, out r))
            {
                return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            }
            return Rectangle.Empty;
        }

        public static Rectangle GetBorderDelta(IntPtr hWnd)
        {
            RECT winRect;
            RECT frameRect;
            if (!GetWindowRect(hWnd, out winRect)) return Rectangle.Empty;
            try
            {
                int hr = DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out frameRect, Marshal.SizeOf(typeof(RECT)));
                if (hr == 0)
                {
                    int left = Math.Max(0, Math.Min(32, frameRect.Left - winRect.Left));
                    int top = Math.Max(0, Math.Min(32, frameRect.Top - winRect.Top));
                    int right = Math.Max(0, Math.Min(32, winRect.Right - frameRect.Right));
                    int bottom = Math.Max(0, Math.Min(32, winRect.Bottom - frameRect.Bottom));
                    return new Rectangle(left, top, right, bottom);
                }
            }
            catch { }
            return Rectangle.Empty;
        }

        public static Rectangle ComputeAdjustedFrame(Rectangle target, Rectangle delta)
        {
            return new Rectangle(
                target.X - delta.X,
                target.Y - delta.Y,
                Math.Max(120, target.Width + delta.X + delta.Width),
                Math.Max(80, target.Height + delta.Y + delta.Height)
            );
        }

        public static void SetVisualRect(IntPtr hWnd, Rectangle target)
        {
            if (IsZoomed(hWnd))
            {
                EnsureUnmaximized(hWnd, target);
            }
            Rectangle adj = ComputeAdjustedFrame(target, GetBorderDelta(hWnd));
            SetWindowPos(hWnd, IntPtr.Zero, adj.X, adj.Y, adj.Width, adj.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
        }

        public static bool IsCloaked(IntPtr hWnd)
        {
            try
            {
                int cloaked = 0;
                int hr = DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out cloaked, Marshal.SizeOf(typeof(int)));
                return hr == 0 && cloaked != 0;
            }
            catch
            {
                return false;
            }
        }
    }

    public static class TilingEngine
    {
        public static readonly List<ModeInfo> Modes = new List<ModeInfo>
        {
            new ModeInfo(TilingMode.MasterStack, "master_stack", "Master Stack", "Primary left, stack right", "Alt+Ctrl+1", Keys.D1, 9101),
            new ModeInfo(TilingMode.MasterRight, "master_right", "Master Right", "Primary right, stack left", "Alt+Ctrl+2", Keys.D2, 9102),
            new ModeInfo(TilingMode.MasterTop, "master_top", "Master Top", "Primary top, row bottom", "Alt+Ctrl+3", Keys.D3, 9103),
            new ModeInfo(TilingMode.MasterBottom, "master_bottom", "Master Bottom", "Row top, primary bottom", "Alt+Ctrl+4", Keys.D4, 9104),
            new ModeInfo(TilingMode.CenteredMaster, "centered_master", "Centered Master", "Center focus, side stacks", "Alt+Ctrl+5", Keys.D5, 9105),
            new ModeInfo(TilingMode.Deck, "deck", "Deck", "Primary left, stacked deck", "Alt+Ctrl+6", Keys.D6, 9106),
            new ModeInfo(TilingMode.ThreeColumn, "three_column", "Three Column", "3 balanced columns", "Alt+Ctrl+7", Keys.D7, 9107),
            new ModeInfo(TilingMode.Grid, "grid", "Grid", "Auto-balanced rows & cols", "Alt+Ctrl+8", Keys.D8, 9108),
            new ModeInfo(TilingMode.Monocle, "monocle", "Monocle", "Full workspace single view", "Alt+Ctrl+9", Keys.D9, 9109),
            new ModeInfo(TilingMode.Columns, "columns", "Columns", "Equal vertical columns", "Alt+Ctrl+0", Keys.D0, 9110),
            new ModeInfo(TilingMode.Rows, "rows", "Rows", "Equal horizontal rows", "Alt+Ctrl+R", Keys.R, 9111),
            new ModeInfo(TilingMode.Dwindle, "dwindle", "Dwindle", "Spiral alternating splits", "Alt+Ctrl+D", Keys.D, 9112),
            new ModeInfo(TilingMode.Bsp, "bsp", "BSP", "Splits largest pane", "Alt+Ctrl+B", Keys.B, 9113),
            new ModeInfo(TilingMode.Split, "split", "Split", "Classic side-by-side", "Alt+Ctrl+S", Keys.S, 9114)
        };

        public static TilingMode ParseMode(string id)
        {
            if (string.IsNullOrEmpty(id)) return TilingMode.MasterStack;
            string norm = id.Trim().ToLowerInvariant();
            foreach (var info in Modes)
            {
                if (info.Id == norm) return info.Mode;
            }
            return TilingMode.MasterStack;
        }

        public static string GetModeId(TilingMode mode)
        {
            foreach (var info in Modes)
            {
                if (info.Mode == mode) return info.Id;
            }
            return "master_stack";
        }

        public static double GetDpiScale()
        {
            try
            {
                using (var g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX > 0) return Math.Max(1.0, Math.Min(3.0, g.DpiX / 96.0));
                }
            }
            catch { }
            return 1.0;
        }

        public static List<Rectangle> ComputeRects(TilingMode mode, Rectangle area, int hGap, int vGap, int count, double masterRatio)
        {
            bool autoFitted;
            return ComputeRects(mode, area, hGap, vGap, count, masterRatio, false, out autoFitted);
        }

        public static List<Rectangle> ComputeRects(TilingMode mode, Rectangle area, int hGap, int vGap, int count, double masterRatio, bool autoFitMinSize, out bool autoFitted)
        {
            autoFitted = false;
            var result = new List<Rectangle>(Math.Max(0, count));
            if (count <= 0) return result;
            if (count == 1)
            {
                result.Add(area);
                return result;
            }

            double ratio = Math.Max(0.2, Math.Min(0.85, masterRatio));
            hGap = Math.Max(0, hGap);
            vGap = Math.Max(0, vGap);

            bool checkFit = autoFitMinSize
                && mode != TilingMode.Monocle
                && mode != TilingMode.Deck
                && count >= 3
                && area.Width >= 900
                && area.Height >= 600;

            double scale = checkFit ? GetDpiScale() : 1.0;
            int minW = (int)Math.Round(480 * scale);
            int minH = (int)Math.Round(250 * scale);

            if (mode == TilingMode.Bsp)
            {
                result = ComputeBsp(area, hGap, vGap, count);
            }
            else if (mode == TilingMode.Dwindle && checkFit)
            {
                var smart = ComputeSmartDwindle(area, hGap, vGap, count, minW, minH);
                if (smart != null)
                {
                    result = smart;
                    autoFitted = count >= 4;
                    return result;
                }
                autoFitted = true;
                return ComputeGridList(area, hGap, vGap, count);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    result.Add(ComputeRect(mode, area, hGap, vGap, i, count, ratio));
                }
            }

            if (checkFit && !FitsMinSize(result, minW, minH))
            {
                // For Master/Stack layouts, try wrapping only the secondary stack into a balanced grid first.
                List<Rectangle> wrapped = TryWrapSecondaryArea(mode, area, hGap, vGap, count, ratio, minW, minH);
                if (wrapped != null)
                {
                    autoFitted = true;
                    return wrapped;
                }

                // Otherwise pick Grid if it keeps panes significantly closer to apps' minimum sizes.
                var grid = ComputeGridList(area, hGap, vGap, count);
                if (LayoutFitScore(grid, minW, minH) > LayoutFitScore(result, minW, minH) + 0.02)
                {
                    autoFitted = true;
                    return grid;
                }
            }

            return result;
        }

        private static bool FitsMinSize(List<Rectangle> rects, int minW, int minH)
        {
            foreach (var r in rects)
            {
                if (r.Width < minW || r.Height < minH) return false;
            }
            return true;
        }

        private static double LayoutFitScore(List<Rectangle> rects, int minW, int minH)
        {
            if (rects == null || rects.Count == 0) return 0.0;
            double worst = double.MaxValue;
            double wDen = Math.Max(1.0, minW);
            double hDen = Math.Max(1.0, minH);
            foreach (var r in rects)
            {
                double s = Math.Min(r.Width / wDen, r.Height / hDen);
                if (s < worst) worst = s;
            }
            return worst;
        }

        private static List<Rectangle> ComputeGridList(Rectangle area, int hGap, int vGap, int count)
        {
            var list = new List<Rectangle>(count);
            for (int i = 0; i < count; i++)
            {
                list.Add(ComputeGrid(area, hGap, vGap, i, count));
            }
            return list;
        }

        private static List<Rectangle> TryWrapSecondaryArea(TilingMode mode, Rectangle area, int hGap, int vGap, int count, double ratio, int minW, int minH)
        {
            if (count < 4) return null;
            Rectangle master;
            Rectangle secondary;

            if (mode == TilingMode.MasterStack || mode == TilingMode.MasterRight)
            {
                int avail = Math.Max(2, area.Width - hGap);
                int cMinW = Math.Min(avail / 3, 420);
                int mw = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, cMinW), Math.Max(1, cMinW));
                int sw = avail - mw;
                if (mode == TilingMode.MasterStack)
                {
                    master = new Rectangle(area.X, area.Y, mw, area.Height);
                    secondary = new Rectangle(area.X + mw + hGap, area.Y, sw, area.Height);
                }
                else
                {
                    secondary = new Rectangle(area.X, area.Y, sw, area.Height);
                    master = new Rectangle(area.X + sw + hGap, area.Y, mw, area.Height);
                }
            }
            else if (mode == TilingMode.MasterTop || mode == TilingMode.MasterBottom)
            {
                int avail = Math.Max(2, area.Height - vGap);
                int cMinH = Math.Min(avail / 3, 340);
                int mh = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, cMinH), Math.Max(1, cMinH));
                int rh = avail - mh;
                if (mode == TilingMode.MasterTop)
                {
                    master = new Rectangle(area.X, area.Y, area.Width, mh);
                    secondary = new Rectangle(area.X, area.Y + mh + vGap, area.Width, rh);
                }
                else
                {
                    secondary = new Rectangle(area.X, area.Y, area.Width, rh);
                    master = new Rectangle(area.X, area.Y + rh + vGap, area.Width, mh);
                }
            }
            else
            {
                return null;
            }

            var list = new List<Rectangle>(count) { master };
            list.AddRange(ComputeGridList(secondary, hGap, vGap, count - 1));
            return FitsMinSize(list, minW, minH) ? list : null;
        }

        private static List<Rectangle> ComputeSmartDwindle(Rectangle area, int hGap, int vGap, int count, int minW, int minH)
        {
            var panes = new List<Rectangle>(count) { area };
            int step = 0;
            while (panes.Count < count)
            {
                Rectangle last = panes[panes.Count - 1];
                bool canH = (last.Width - hGap) / 2 >= minW && last.Height >= minH;
                bool canV = (last.Height - vGap) / 2 >= minH && last.Width >= minW;
                int idx = -1;
                bool splitVert = true;

                if ((step % 2) == 0 && canH)
                {
                    idx = panes.Count - 1;
                    splitVert = true;
                }
                else if ((step % 2) == 1 && canV)
                {
                    idx = panes.Count - 1;
                    splitVert = false;
                }
                else
                {
                    long bestArea = -1;
                    for (int i = 0; i < panes.Count; i++)
                    {
                        Rectangle pr = panes[i];
                        bool ch = (pr.Width - hGap) / 2 >= minW && pr.Height >= minH;
                        bool cv = (pr.Height - vGap) / 2 >= minH && pr.Width >= minW;
                        if (ch || cv)
                        {
                            long a = (long)pr.Width * pr.Height;
                            if (a > bestArea)
                            {
                                bestArea = a;
                                idx = i;
                                splitVert = ch && (!cv || pr.Width >= pr.Height * 1.15);
                            }
                        }
                    }
                    if (idx < 0) return null;
                }

                Rectangle p = panes[idx];
                panes.RemoveAt(idx);
                if (splitVert)
                {
                    int avail = Math.Max(2, p.Width - hGap);
                    int fw = avail / 2;
                    int sw = avail - fw;
                    panes.Insert(idx, new Rectangle(p.X + fw + hGap, p.Y, sw, p.Height));
                    panes.Insert(idx, new Rectangle(p.X, p.Y, fw, p.Height));
                }
                else
                {
                    int avail = Math.Max(2, p.Height - vGap);
                    int fh = avail / 2;
                    int sh = avail - fh;
                    panes.Insert(idx, new Rectangle(p.X, p.Y + fh + vGap, p.Width, sh));
                    panes.Insert(idx, new Rectangle(p.X, p.Y, p.Width, fh));
                }
                step++;
            }
            return panes;
        }

        private static Rectangle ComputeRect(TilingMode mode, Rectangle area, int hGap, int vGap, int index, int count, double ratio)
        {
            switch (mode)
            {
                case TilingMode.Monocle:
                    return area;
                case TilingMode.Split:
                case TilingMode.Columns:
                    return ComputeColumns(area, hGap, index, count);
                case TilingMode.Rows:
                    return ComputeRows(area, vGap, index, count);
                case TilingMode.MasterStack:
                    return ComputeMasterStack(area, hGap, vGap, index, count, ratio);
                case TilingMode.MasterRight:
                    return ComputeMasterRight(area, hGap, vGap, index, count, ratio);
                case TilingMode.MasterTop:
                    return ComputeMasterTop(area, hGap, vGap, index, count, ratio);
                case TilingMode.MasterBottom:
                    return ComputeMasterBottom(area, hGap, vGap, index, count, ratio);
                case TilingMode.CenteredMaster:
                    return ComputeCenteredMaster(area, hGap, vGap, index, count, ratio);
                case TilingMode.Deck:
                    return ComputeDeck(area, hGap, index, count, ratio);
                case TilingMode.ThreeColumn:
                    return ComputeThreeColumn(area, hGap, vGap, index, count);
                case TilingMode.Grid:
                    return ComputeGrid(area, hGap, vGap, index, count);
                case TilingMode.Dwindle:
                    return ComputeDwindle(area, hGap, vGap, index, count);
                default:
                    return ComputeMasterStack(area, hGap, vGap, index, count, ratio);
            }
        }

        private static void DivideSpan(int total, int gap, int index, int count, out int offset, out int size)
        {
            int c = Math.Max(1, count);
            int avail = Math.Max(c, total - gap * (c - 1));
            int b = avail / c;
            int rem = avail % c;
            offset = index * (b + gap) + Math.Min(index, rem);
            size = b + (index < rem ? 1 : 0);
        }

        private static Rectangle ComputeColumns(Rectangle area, int hGap, int index, int count)
        {
            int dx, w;
            DivideSpan(area.Width, hGap, index, count, out dx, out w);
            return new Rectangle(area.X + dx, area.Y, w, area.Height);
        }

        private static Rectangle ComputeRows(Rectangle area, int vGap, int index, int count)
        {
            int dy, h;
            DivideSpan(area.Height, vGap, index, count, out dy, out h);
            return new Rectangle(area.X, area.Y + dy, area.Width, h);
        }

        private static int ClampMasterSpan(int avail, int desired, int minMaster, int minSecondary)
        {
            int maxMaster = Math.Max(minMaster, avail - minSecondary);
            if (maxMaster < minMaster) return Math.Max(1, avail / 2);
            return Math.Max(minMaster, Math.Min(maxMaster, desired));
        }

        private static Rectangle ComputeMasterStack(Rectangle area, int hGap, int vGap, int index, int count, double ratio)
        {
            int avail = Math.Max(2, area.Width - hGap);
            int minW = Math.Min(avail / 3, 420);
            int mw = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, minW), Math.Max(1, minW));
            int sw = avail - mw;
            if (index == 0) return new Rectangle(area.X, area.Y, mw, area.Height);
            int dy, h;
            DivideSpan(area.Height, vGap, index - 1, count - 1, out dy, out h);
            return new Rectangle(area.X + mw + hGap, area.Y + dy, sw, h);
        }

        private static Rectangle ComputeMasterRight(Rectangle area, int hGap, int vGap, int index, int count, double ratio)
        {
            int avail = Math.Max(2, area.Width - hGap);
            int minW = Math.Min(avail / 3, 420);
            int mw = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, minW), Math.Max(1, minW));
            int sw = avail - mw;
            if (index == 0) return new Rectangle(area.X + sw + hGap, area.Y, mw, area.Height);
            int dy, h;
            DivideSpan(area.Height, vGap, index - 1, count - 1, out dy, out h);
            return new Rectangle(area.X, area.Y + dy, sw, h);
        }

        private static Rectangle ComputeMasterTop(Rectangle area, int hGap, int vGap, int index, int count, double ratio)
        {
            int avail = Math.Max(2, area.Height - vGap);
            int minH = Math.Min(avail / 3, 340);
            int mh = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, minH), Math.Max(1, minH));
            int rh = avail - mh;
            if (index == 0) return new Rectangle(area.X, area.Y, area.Width, mh);
            int dx, w;
            DivideSpan(area.Width, hGap, index - 1, count - 1, out dx, out w);
            return new Rectangle(area.X + dx, area.Y + mh + vGap, w, rh);
        }

        private static Rectangle ComputeMasterBottom(Rectangle area, int hGap, int vGap, int index, int count, double ratio)
        {
            int avail = Math.Max(2, area.Height - vGap);
            int minH = Math.Min(avail / 3, 340);
            int mh = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, minH), Math.Max(1, minH));
            int rh = avail - mh;
            if (index == 0) return new Rectangle(area.X, area.Y + rh + vGap, area.Width, mh);
            int dx, w;
            DivideSpan(area.Width, hGap, index - 1, count - 1, out dx, out w);
            return new Rectangle(area.X + dx, area.Y, w, rh);
        }

        private static Rectangle ComputeCenteredMaster(Rectangle area, int hGap, int vGap, int index, int count, double ratio)
        {
            if (count == 2) return ComputeMasterStack(area, hGap, vGap, index, count, ratio);
            int avail = Math.Max(3, area.Width - hGap * 2);
            int minSideEach = Math.Min(avail / 4, 340);
            int minMaster = Math.Min(avail / 3, 420);
            int mw = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, minMaster), Math.Max(2, minSideEach * 2));
            int side = avail - mw;
            int lw = side / 2;
            int rw = side - lw;
            int mx = area.X + lw + hGap;
            if (index == 0) return new Rectangle(mx, area.Y, mw, area.Height);

            int sec = index - 1;
            int totalSec = count - 1;
            bool isRight = (sec % 2) == 0;
            int sIdx = sec / 2;
            if (isRight)
            {
                int rCount = (totalSec + 1) / 2;
                int dy, h;
                DivideSpan(area.Height, vGap, sIdx, rCount, out dy, out h);
                return new Rectangle(mx + mw + hGap, area.Y + dy, rw, h);
            }
            else
            {
                int lCount = totalSec / 2;
                int dy, h;
                DivideSpan(area.Height, vGap, sIdx, lCount, out dy, out h);
                return new Rectangle(area.X, area.Y + dy, lw, h);
            }
        }

        private static Rectangle ComputeDeck(Rectangle area, int hGap, int index, int count, double ratio)
        {
            int avail = Math.Max(2, area.Width - hGap);
            int minW = Math.Min(avail / 3, 420);
            int mw = ClampMasterSpan(avail, (int)Math.Round(avail * ratio), Math.Max(1, minW), Math.Max(1, minW));
            int dw = avail - mw;
            if (index == 0) return new Rectangle(area.X, area.Y, mw, area.Height);
            return new Rectangle(area.X + mw + hGap, area.Y, dw, area.Height);
        }

        private static Rectangle ComputeThreeColumn(Rectangle area, int hGap, int vGap, int index, int count)
        {
            int cols = Math.Min(3, count);
            int col = index % cols;
            int row = index / cols;
            int rowsInCol = (count + cols - 1 - col) / cols;
            int dx, w, dy, h;
            DivideSpan(area.Width, hGap, col, cols, out dx, out w);
            DivideSpan(area.Height, vGap, row, rowsInCol, out dy, out h);
            return new Rectangle(area.X + dx, area.Y + dy, w, h);
        }

        private static Rectangle ComputeGrid(Rectangle area, int hGap, int vGap, int index, int count)
        {
            int cols = (int)Math.Ceiling(Math.Sqrt(count));
            int rows = (count + cols - 1) / cols;
            int row = index / cols;
            int col = index % cols;
            int itemsInRow = (row == rows - 1) ? (count - row * cols) : cols;
            int dx, w, dy, h;
            DivideSpan(area.Width, hGap, col, itemsInRow, out dx, out w);
            DivideSpan(area.Height, vGap, row, rows, out dy, out h);
            return new Rectangle(area.X + dx, area.Y + dy, w, h);
        }

        private static Rectangle ComputeDwindle(Rectangle area, int hGap, int vGap, int index, int count)
        {
            Rectangle rem = area;
            for (int step = 0; step <= index; step++)
            {
                if (step == count - 1) return rem;
                if ((step % 2) == 0)
                {
                    int avail = Math.Max(2, rem.Width - hGap);
                    int fw = avail / 2;
                    int sw = avail - fw;
                    if (step == index) return new Rectangle(rem.X, rem.Y, fw, rem.Height);
                    rem = new Rectangle(rem.X + fw + hGap, rem.Y, sw, rem.Height);
                }
                else
                {
                    int avail = Math.Max(2, rem.Height - vGap);
                    int fh = avail / 2;
                    int sh = avail - fh;
                    if (step == index) return new Rectangle(rem.X, rem.Y, rem.Width, fh);
                    rem = new Rectangle(rem.X, rem.Y + fh + vGap, rem.Width, sh);
                }
            }
            return rem;
        }

        private static List<Rectangle> ComputeBsp(Rectangle area, int hGap, int vGap, int count)
        {
            var panes = new List<Rectangle>(count) { area };
            while (panes.Count < count)
            {
                int best = 0;
                long bestArea = -1;
                for (int i = 0; i < panes.Count; i++)
                {
                    long a = (long)Math.Max(0, panes[i].Width) * Math.Max(0, panes[i].Height);
                    if (a > bestArea)
                    {
                        bestArea = a;
                        best = i;
                    }
                }

                Rectangle p = panes[best];
                panes.RemoveAt(best);
                if (p.Width >= p.Height)
                {
                    int avail = Math.Max(2, p.Width - hGap);
                    int fw = avail / 2;
                    int sw = avail - fw;
                    panes.Insert(best, new Rectangle(p.X + fw + hGap, p.Y, sw, p.Height));
                    panes.Insert(best, new Rectangle(p.X, p.Y, fw, p.Height));
                }
                else
                {
                    int avail = Math.Max(2, p.Height - vGap);
                    int fh = avail / 2;
                    int sh = avail - fh;
                    panes.Insert(best, new Rectangle(p.X, p.Y + fh + vGap, p.Width, sh));
                    panes.Insert(best, new Rectangle(p.X, p.Y, p.Width, fh));
                }
            }
            return panes;
        }

        public static double Ease(AnimationStyle style, double t)
        {
            t = Math.Max(0.0, Math.Min(1.0, t));
            switch (style)
            {
                case AnimationStyle.SmoothSpring:
                    if (t >= 1.0) return 1.0;
                    // Fast, silky damped spring: snappy launch with minimal overshoot.
                    return 1.0 - Math.Exp(-8.2 * t) * Math.Cos(5.8 * t);
                case AnimationStyle.EaseOutCubic:
                    double inv = 1.0 - t;
                    return 1.0 - inv * inv * inv;
                case AnimationStyle.SpringPop:
                    const double c1 = 1.55;
                    const double c3 = c1 + 1.0;
                    double u = t - 1.0;
                    return 1.0 + c3 * u * u * u + c1 * u * u;
                case AnimationStyle.ZoomFromCenter:
                    double z = 1.0 - t;
                    return 1.0 - z * z * z * z;
                case AnimationStyle.SlideUp:
                    return 1.0 - Math.Pow(1.0 - t, 3);
                default:
                    return t;
            }
        }
    }

    public class GlowBorderOverlay : Form
    {
        private Rectangle _lastRect;
        private Color _lastColor;
        private int _lastRadius = -1;
        private const int GlowPad = 8;

        public GlowBorderOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = false;
            Enabled = false;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void UpdateOverlay(Rectangle targetRect, Color accent, CornerPreference corner)
        {
            UpdateOverlay(targetRect, accent, corner, IntPtr.Zero);
        }

        public void UpdateOverlay(Rectangle targetRect, Color accent, CornerPreference corner, IntPtr targetHwnd)
        {
            if (targetRect.Width < 20 || targetRect.Height < 20)
            {
                HideOverlay();
                return;
            }

            int radius = corner == CornerPreference.Sharp ? 1 : (corner == CornerPreference.Rounded ? 10 : 6);
            int w = targetRect.Width + GlowPad * 2;
            int h = targetRect.Height + GlowPad * 2;
            int x = targetRect.X - GlowPad;
            int y = targetRect.Y - GlowPad;

            if (Visible && targetRect == _lastRect && accent == _lastColor && radius == _lastRadius)
            {
                PositionAboveTarget(targetHwnd, x, y);
                return;
            }

            bool sizeAndStyleSame = Visible && targetRect.Width == _lastRect.Width && targetRect.Height == _lastRect.Height
                && accent == _lastColor && radius == _lastRadius;

            _lastRect = targetRect;
            _lastColor = accent;
            _lastRadius = radius;

            if (!Visible) Show();

            if (sizeAndStyleSame)
            {
                // Fast path: move existing layered bitmap without reallocating GDI resources.
                PositionAboveTarget(targetHwnd, x, y);
                return;
            }

            RenderGlowBitmap(x, y, w, h, accent, radius);
            PositionAboveTarget(targetHwnd, x, y);
        }

        private void PositionAboveTarget(IntPtr targetHwnd, int x, int y)
        {
            IntPtr insertAfter = IntPtr.Zero; // HWND_TOP fallback
            if (targetHwnd != IntPtr.Zero && Native.IsWindow(targetHwnd))
            {
                IntPtr prev = Native.GetWindow(targetHwnd, Native.GW_HWNDPREV);
                if (prev == Handle)
                {
                    Native.SetWindowPos(Handle, IntPtr.Zero, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                    return;
                }
                insertAfter = prev;
            }
            Native.SetWindowPos(Handle, insertAfter, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
        }

        public void HideOverlay()
        {
            if (Visible) Hide();
            _lastRect = Rectangle.Empty;
        }

        private void RenderGlowBitmap(int x, int y, int w, int h, Color accent, int radius)
        {
            using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    // Soft outer glow rings
                    int[] alphas = new[] { 22, 46, 85 };
                    float[] widths = new[] { 7f, 4.5f, 2.6f };
                    for (int i = 0; i < alphas.Length; i++)
                    {
                        var r = new Rectangle(GlowPad - 1, GlowPad - 1, w - GlowPad * 2 + 1, h - GlowPad * 2 + 1);
                        using (var p = ModeCard.RoundRect(r, radius + 1))
                        using (var pen = new Pen(Color.FromArgb(alphas[i], accent.R, accent.G, accent.B), widths[i]))
                        {
                            pen.LineJoin = LineJoin.Round;
                            g.DrawPath(pen, p);
                        }
                    }

                    // Crisp inner accent border
                    var inner = new Rectangle(GlowPad, GlowPad, w - GlowPad * 2 - 1, h - GlowPad * 2 - 1);
                    using (var p = ModeCard.RoundRect(inner, radius))
                    using (var pen = new Pen(Color.FromArgb(240, accent.R, accent.G, accent.B), 2f))
                    {
                        pen.LineJoin = LineJoin.Round;
                        g.DrawPath(pen, p);
                    }
                }

                IntPtr screenDc = Native.GetDC(IntPtr.Zero);
                IntPtr memDc = Native.CreateCompatibleDC(screenDc);
                IntPtr hBitmap = IntPtr.Zero;
                IntPtr oldBitmap = IntPtr.Zero;
                try
                {
                    hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                    oldBitmap = Native.SelectObject(memDc, hBitmap);
                    var size = new Native.SIZE(w, h);
                    var pointSrc = new Native.POINT { X = 0, Y = 0 };
                    var topPos = new Native.POINT { X = x, Y = y };
                    var blend = new Native.BLENDFUNCTION
                    {
                        BlendOp = Native.AC_SRC_OVER,
                        BlendFlags = 0,
                        SourceConstantAlpha = 255,
                        AlphaFormat = Native.AC_SRC_ALPHA
                    };
                    Native.UpdateLayeredWindow(Handle, screenDc, ref topPos, ref size, memDc, ref pointSrc, 0, ref blend, Native.ULW_ALPHA);
                }
                finally
                {
                    Native.ReleaseDC(IntPtr.Zero, screenDc);
                    if (hBitmap != IntPtr.Zero)
                    {
                        Native.SelectObject(memDc, oldBitmap);
                        Native.DeleteObject(hBitmap);
                    }
                    Native.DeleteDC(memDc);
                }
            }
        }
    }

    internal class OsdPillOverlay : Form
    {
        private readonly System.Windows.Forms.Timer _fadeTimer;
        private readonly Stopwatch _sw = new Stopwatch();
        private string _text = "";
        private string _sub = "";
        private Color _accent = Color.FromArgb(34, 211, 238);
        private const int HoldMs = 680;
        private const int FadeMs = 240;

        public OsdPillOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Enabled = false;

            _fadeTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _fadeTimer.Tick += FadeTimer_Tick;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void ShowMessage(string title, string subtitle, Color accent, IntPtr contextHwnd)
        {
            _text = title ?? "";
            _sub = subtitle ?? "";
            _accent = accent;
            _sw.Restart();
            if (!Visible) Show();
            Render(255, contextHwnd);
            if (!_fadeTimer.Enabled) _fadeTimer.Start();
        }

        private void FadeTimer_Tick(object sender, EventArgs e)
        {
            long elapsed = _sw.ElapsedMilliseconds;
            if (elapsed < HoldMs) return;
            if (elapsed >= HoldMs + FadeMs)
            {
                _fadeTimer.Stop();
                if (Visible) Hide();
                return;
            }
            double frac = 1.0 - (elapsed - HoldMs) / (double)FadeMs;
            byte alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(frac * 255.0)));
            Render(alpha, Native.GetForegroundWindow());
        }

        private void Render(byte alpha, IntPtr contextHwnd)
        {
            using (var titleFont = new Font("Segoe UI", 11.5f, FontStyle.Bold))
            using (var subFont = new Font("Segoe UI", 8.8f, FontStyle.Regular))
            using (var measureBmp = new Bitmap(4, 4))
            using (var mg = Graphics.FromImage(measureBmp))
            {
                SizeF ts = mg.MeasureString(_text, titleFont);
                SizeF ss = string.IsNullOrEmpty(_sub) ? SizeF.Empty : mg.MeasureString(_sub, subFont);
                int padX = 22;
                int w = Math.Max(180, (int)Math.Ceiling(Math.Max(ts.Width, ss.Width)) + padX * 2 + 16);
                int h = string.IsNullOrEmpty(_sub) ? 46 : 62;

                Rectangle work = (contextHwnd != IntPtr.Zero && Native.IsWindow(contextHwnd))
                    ? Native.GetMonitorWorkArea(contextHwnd)
                    : Screen.PrimaryScreen.WorkingArea;
                int x = work.X + (work.Width - w) / 2;
                int y = work.Bottom - h - 42;

                using (var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);

                    var box = new Rectangle(1, 1, w - 3, h - 3);
                    using (var path = ModeCard.RoundRect(box, h / 2 - 2))
                    using (var bg = new SolidBrush(Color.FromArgb(236, 13, 20, 34)))
                    using (var border = new Pen(Color.FromArgb(210, _accent.R, _accent.G, _accent.B), 1.8f))
                    {
                        g.FillPath(bg, path);
                        g.DrawPath(border, path);
                    }

                    // Accent dot
                    int dotY = (h - 10) / 2;
                    using (var dotBrush = new SolidBrush(_accent))
                    {
                        g.FillEllipse(dotBrush, padX - 8, dotY, 10, 10);
                    }

                    int textX = padX + 10;
                    if (string.IsNullOrEmpty(_sub))
                    {
                        g.DrawString(_text, titleFont, Brushes.White, textX, (h - ts.Height) / 2f);
                    }
                    else
                    {
                        g.DrawString(_text, titleFont, Brushes.White, textX, 10f);
                        using (var subBrush = new SolidBrush(Color.FromArgb(165, 180, 202)))
                        {
                            g.DrawString(_sub, subFont, subBrush, textX, 34f);
                        }
                    }

                    IntPtr screenDc = Native.GetDC(IntPtr.Zero);
                    IntPtr memDc = Native.CreateCompatibleDC(screenDc);
                    IntPtr hBitmap = IntPtr.Zero;
                    IntPtr oldBitmap = IntPtr.Zero;
                    try
                    {
                        hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                        oldBitmap = Native.SelectObject(memDc, hBitmap);
                        var size = new Native.SIZE(w, h);
                        var pointSrc = new Native.POINT { X = 0, Y = 0 };
                        var topPos = new Native.POINT { X = x, Y = y };
                        var blend = new Native.BLENDFUNCTION
                        {
                            BlendOp = Native.AC_SRC_OVER,
                            BlendFlags = 0,
                            SourceConstantAlpha = alpha,
                            AlphaFormat = Native.AC_SRC_ALPHA
                        };
                        Native.UpdateLayeredWindow(Handle, screenDc, ref topPos, ref size, memDc, ref pointSrc, 0, ref blend, Native.ULW_ALPHA);
                    }
                    finally
                    {
                        Native.ReleaseDC(IntPtr.Zero, screenDc);
                        if (hBitmap != IntPtr.Zero)
                        {
                            Native.SelectObject(memDc, oldBitmap);
                            Native.DeleteObject(hBitmap);
                        }
                        Native.DeleteDC(memDc);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _fadeTimer.Stop();
                _fadeTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal class AppRulesDialog : Form
    {
        private readonly List<AppRule> _rules;
        private readonly ListBox _list;
        private readonly ComboBox _procBox;
        private readonly ComboBox _actionBox;
        private readonly NumericUpDown _wsNum;
        private readonly Label _wsLbl;

        public AppRulesDialog(List<AppRule> rules, IEnumerable<string> runningProcesses)
        {
            _rules = rules ?? new List<AppRule>();

            Text = "RixorTill — Custom App Rules";
            Size = new Size(520, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(12, 16, 23);
            ForeColor = Color.FromArgb(238, 242, 247);
            Font = new Font("Segoe UI", 9f);

            var hdr = new Label
            {
                Text = "ALWAYS FLOAT, IGNORE, OR PIN APPS TO A WORKSPACE",
                Location = new Point(18, 16),
                AutoSize = true,
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(34, 211, 238)
            };
            Controls.Add(hdr);

            _list = new ListBox
            {
                Location = new Point(18, 42),
                Size = new Size(468, 175),
                BackColor = Color.FromArgb(17, 23, 33),
                ForeColor = Color.FromArgb(226, 232, 240),
                BorderStyle = BorderStyle.FixedSingle
            };
            _list.SelectedIndexChanged += List_SelectedIndexChanged;
            Controls.Add(_list);

            var procLbl = new Label { Text = "Process name (e.g. calc, obs64, brave)", Location = new Point(18, 228), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8f) };
            _procBox = new ComboBox
            {
                Location = new Point(18, 248),
                Size = new Size(196, 26),
                BackColor = Color.FromArgb(17, 23, 33),
                ForeColor = Color.FromArgb(238, 242, 247),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            if (runningProcesses != null)
            {
                foreach (var p in runningProcesses.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n))
                {
                    _procBox.Items.Add(p);
                }
            }
            Controls.Add(procLbl);
            Controls.Add(_procBox);

            var actLbl = new Label { Text = "Action", Location = new Point(226, 228), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8f) };
            _actionBox = new ComboBox
            {
                Location = new Point(226, 248),
                Size = new Size(132, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(17, 23, 33),
                ForeColor = Color.FromArgb(238, 242, 247)
            };
            _actionBox.Items.AddRange(new object[] { "Float", "Ignore", "Workspace" });
            _actionBox.SelectedIndex = 0;
            _actionBox.SelectedIndexChanged += (s, e) => UpdateWsVisibility();
            Controls.Add(actLbl);
            Controls.Add(_actionBox);

            _wsLbl = new Label { Text = "Workspace", Location = new Point(370, 228), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8f) };
            _wsNum = new NumericUpDown
            {
                Location = new Point(370, 248),
                Size = new Size(116, 26),
                Minimum = 1,
                Maximum = 9,
                Value = 1,
                BackColor = Color.FromArgb(17, 23, 33),
                ForeColor = Color.FromArgb(238, 242, 247)
            };
            Controls.Add(_wsLbl);
            Controls.Add(_wsNum);

            var addBtn = MakeDialogBtn("Add / Update", Color.FromArgb(34, 211, 238), Color.FromArgb(6, 19, 31), new Point(18, 294), new Size(140, 34));
            addBtn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            addBtn.Click += AddBtn_Click;

            var removeBtn = MakeDialogBtn("Remove Selected", Color.FromArgb(46, 22, 30), Color.FromArgb(251, 113, 133), new Point(170, 294), new Size(140, 34));
            removeBtn.Click += RemoveBtn_Click;

            var doneBtn = MakeDialogBtn("Done", Color.FromArgb(30, 41, 59), Color.FromArgb(226, 232, 240), new Point(376, 294), new Size(110, 34));
            doneBtn.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };

            Controls.Add(addBtn);
            Controls.Add(removeBtn);
            Controls.Add(doneBtn);

            UpdateWsVisibility();
            RefreshList();
        }

        private static Button MakeDialogBtn(string text, Color bg, Color fg, Point loc, Size size)
        {
            var b = new Button
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Location = loc,
                Size = size,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void UpdateWsVisibility()
        {
            bool isWs = string.Equals(Convert.ToString(_actionBox.SelectedItem), "Workspace", StringComparison.OrdinalIgnoreCase);
            _wsLbl.Visible = isWs;
            _wsNum.Visible = isWs;
        }

        private void RefreshList()
        {
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var r in _rules) _list.Items.Add(r);
            _list.EndUpdate();
        }

        private void List_SelectedIndexChanged(object sender, EventArgs e)
        {
            var sel = _list.SelectedItem as AppRule;
            if (sel == null) return;
            _procBox.Text = sel.ProcessName;
            int idx = _actionBox.Items.IndexOf(sel.Action);
            _actionBox.SelectedIndex = idx >= 0 ? idx : 0;
            _wsNum.Value = Math.Max(1, Math.Min(9, sel.Workspace));
            UpdateWsVisibility();
        }

        private void AddBtn_Click(object sender, EventArgs e)
        {
            string proc = (_procBox.Text ?? "").Trim();
            if (proc.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                proc = proc.Substring(0, proc.Length - 4).Trim();
            }
            if (string.IsNullOrEmpty(proc)) return;

            string action = Convert.ToString(_actionBox.SelectedItem) ?? "Float";
            int ws = (int)_wsNum.Value;

            var existing = _rules.FirstOrDefault(r => string.Equals(r.ProcessName, proc, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.ProcessName = proc;
                existing.Action = action;
                existing.Workspace = ws;
            }
            else
            {
                _rules.Add(new AppRule { ProcessName = proc, Action = action, Workspace = ws });
            }
            RefreshList();
        }

        private void RemoveBtn_Click(object sender, EventArgs e)
        {
            var sel = _list.SelectedItem as AppRule;
            if (sel == null) return;
            _rules.Remove(sel);
            RefreshList();
        }
    }

    public class ModeCard : Control
    {
        public ModeInfo Info { get; private set; }
        public bool Selected { get; set; }
        public double MasterRatio { get; set; }
        public Color AccentColor { get; set; }
        private bool _hover;

        public ModeCard(ModeInfo info)
        {
            Info = info;
            MasterRatio = 0.55;
            AccentColor = Color.FromArgb(34, 211, 238);
            Size = new Size(152, 114);
            Margin = new Padding(5);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);

            Color selectedBg = Color.FromArgb(Math.Min(255, 16 + AccentColor.R / 10), Math.Min(255, 22 + AccentColor.G / 10), Math.Min(255, 32 + AccentColor.B / 10));
            Color bg = Selected ? selectedBg : (_hover ? Color.FromArgb(28, 37, 52) : Color.FromArgb(21, 28, 39));
            Color border = Selected ? AccentColor : (_hover ? Color.FromArgb(71, 85, 105) : Color.FromArgb(38, 49, 68));

            using (var path = RoundRect(bounds, 10))
            using (var brush = new SolidBrush(bg))
            using (var pen = new Pen(border, Selected ? 2f : 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }

            // Mini live layout preview
            var previewArea = new Rectangle(12, 10, Width - 24, 46);
            int sampleCount = Info.Mode == TilingMode.Monocle ? 1 : (Info.Mode == TilingMode.CenteredMaster || Info.Mode == TilingMode.ThreeColumn || Info.Mode == TilingMode.Dwindle || Info.Mode == TilingMode.Bsp ? 4 : 3);
            var rects = TilingEngine.ComputeRects(Info.Mode, previewArea, 3, 3, sampleCount, MasterRatio);
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                Color fill = i == 0
                    ? (Selected ? AccentColor : Color.FromArgb(180, AccentColor.R, AccentColor.G, AccentColor.B))
                    : Color.FromArgb(51, 65, 85);
                if (Info.Mode == TilingMode.Deck && i > 1)
                {
                    r = new Rectangle(r.X + 2, r.Y + 2, Math.Max(4, r.Width - 2), Math.Max(4, r.Height - 2));
                }
                using (var p = RoundRect(r, 3))
                using (var b = new SolidBrush(fill))
                {
                    g.FillPath(b, p);
                }
            }

            using (var titleFont = new Font("Segoe UI", 8.8f, FontStyle.Bold))
            using (var subFont = new Font("Segoe UI", 7.1f, FontStyle.Regular))
            using (var keyFont = new Font("Consolas", 6.9f, FontStyle.Bold))
            using (var titleBrush = new SolidBrush(Selected ? Color.FromArgb(224, 247, 250) : Color.FromArgb(226, 232, 240)))
            using (var subBrush = new SolidBrush(Color.FromArgb(148, 163, 184)))
            {
                var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
                g.DrawString(Info.Title, titleFont, titleBrush, new RectangleF(4, 58, Width - 8, 17), fmt);
                g.DrawString(Info.Description, subFont, subBrush, new RectangleF(4, 74, Width - 8, 15), fmt);

                var badgeRect = new Rectangle(24, 92, Width - 48, 16);
                Color badgeBg = Selected ? Color.FromArgb(55, AccentColor.R, AccentColor.G, AccentColor.B) : Color.FromArgb(13, 18, 26);
                Color badgeFg = Selected ? AccentColor : Color.FromArgb(148, 163, 184);
                using (var bp = RoundRect(badgeRect, 5))
                using (var bb = new SolidBrush(badgeBg))
                using (var bpen = new Pen(Selected ? AccentColor : Color.FromArgb(51, 65, 85), 1f))
                using (var kb = new SolidBrush(badgeFg))
                {
                    g.FillPath(bb, bp);
                    g.DrawPath(bpen, bp);
                    g.DrawString(Info.HotkeyLabel, keyFont, kb, badgeRect, fmt);
                }
            }
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            if (r.Width < d || r.Height < d)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class LivePreviewPanel : Panel
    {
        public TilingMode Mode { get; set; }
        public double MasterRatio { get; set; }
        public int InnerGap { get; set; }
        public int OuterGap { get; set; }
        public AnimationStyle AnimStyle { get; set; }
        public int DurationMs { get; set; }
        public int StaggerMs { get; set; }
        public bool AnimateEnabled { get; set; }
        public Color AccentColor { get; set; }
        public CornerPreference CornerStyle { get; set; }
        public bool DimUnfocused { get; set; }
        public int UnfocusedOpacity { get; set; }

        private int _previewCount = 4;
        private readonly Dictionary<int, RectangleF> _starts = new Dictionary<int, RectangleF>();
        private readonly Dictionary<int, RectangleF> _targets = new Dictionary<int, RectangleF>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _animStartTick;
        private bool _animating;
        private readonly System.Windows.Forms.Timer _timer;

        public LivePreviewPanel()
        {
            Mode = TilingMode.MasterStack;
            MasterRatio = 0.55;
            InnerGap = 10;
            OuterGap = 12;
            AnimStyle = AnimationStyle.SmoothSpring;
            DurationMs = 320;
            StaggerMs = 24;
            AnimateEnabled = true;
            AccentColor = Color.FromArgb(34, 211, 238);
            CornerStyle = CornerPreference.SmallRounded;
            DimUnfocused = true;
            UnfocusedOpacity = 90;
            DoubleBuffered = true;
            BackColor = Color.FromArgb(13, 18, 26);

            _timer = new System.Windows.Forms.Timer { Interval = 16 };
            _timer.Tick += (s, e) =>
            {
                if (_animating) Invalidate();
            };
            _timer.Start();
            TriggerLayout(false);
        }

        public void TriggerLayout(bool spawnNew)
        {
            if (spawnNew)
            {
                _previewCount = (_previewCount >= 6) ? 2 : _previewCount + 1;
            }

            Rectangle area = new Rectangle(
                Math.Max(6, OuterGap / 2),
                Math.Max(6, OuterGap / 2),
                Math.Max(40, Width - Math.Max(12, OuterGap)),
                Math.Max(40, Height - Math.Max(12, OuterGap))
            );
            var rects = TilingEngine.ComputeRects(Mode, area, Math.Max(2, InnerGap / 2), Math.Max(2, InnerGap / 2), _previewCount, MasterRatio);

            for (int i = 0; i < rects.Count; i++)
            {
                RectangleF target = rects[i];
                if (spawnNew && i == rects.Count - 1)
                {
                    _starts[i] = CreateSpawnStartRect(target, AnimStyle);
                }
                else if (_targets.ContainsKey(i))
                {
                    _starts[i] = CurrentRect(i);
                }
                else
                {
                    _starts[i] = CreateSpawnStartRect(target, AnimStyle);
                }
                _targets[i] = target;
            }

            foreach (int key in _targets.Keys.Where(k => k >= rects.Count).ToList())
            {
                _targets.Remove(key);
                _starts.Remove(key);
            }

            _animStartTick = _clock.ElapsedMilliseconds;
            _animating = AnimateEnabled;
            Invalidate();
        }

        private RectangleF CreateSpawnStartRect(RectangleF target, AnimationStyle style)
        {
            switch (style)
            {
                case AnimationStyle.SlideUp:
                    return new RectangleF(target.X, target.Y + 45, target.Width, target.Height);
                case AnimationStyle.SpringPop:
                case AnimationStyle.ZoomFromCenter:
                    float cx = target.X + target.Width / 2f;
                    float cy = target.Y + target.Height / 2f;
                    float w = Math.Max(16, target.Width * 0.25f);
                    float h = Math.Max(16, target.Height * 0.25f);
                    return new RectangleF(cx - w / 2f, cy - h / 2f, w, h);
                default:
                    return new RectangleF(target.X + target.Width * 0.12f, target.Y + target.Height * 0.12f, target.Width * 0.76f, target.Height * 0.76f);
            }
        }

        private RectangleF CurrentRect(int i)
        {
            if (!_targets.ContainsKey(i)) return RectangleF.Empty;
            if (!_animating || !_starts.ContainsKey(i)) return _targets[i];
            long elapsed = _clock.ElapsedMilliseconds - _animStartTick - (i * Math.Max(0, StaggerMs));
            if (elapsed <= 0) return _starts[i];
            double rawT = (double)elapsed / Math.Max(50, DurationMs);
            if (rawT >= 1.0)
            {
                return _targets[i];
            }
            double e = TilingEngine.Ease(AnimStyle, rawT);
            RectangleF s = _starts[i];
            RectangleF t = _targets[i];
            return new RectangleF(
                (float)(s.X + (t.X - s.X) * e),
                (float)(s.Y + (t.Y - s.Y) * e),
                (float)(s.Width + (t.Width - s.Width) * e),
                (float)(s.Height + (t.Height - s.Height) * e)
            );
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 30 && Height > 30) TriggerLayout(false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var outer = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bg = new SolidBrush(Color.FromArgb(13, 18, 26)))
            using (var border = new Pen(Color.FromArgb(37, 49, 69), 1f))
            using (var path = ModeCard.RoundRect(outer, 10))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            if (_animating)
            {
                long totalMs = Math.Max(50, DurationMs) + Math.Max(0, _previewCount - 1) * Math.Max(0, StaggerMs);
                if (_clock.ElapsedMilliseconds - _animStartTick >= totalMs) _animating = false;
            }

            int cornerR = CornerStyle == CornerPreference.Sharp ? 1 : (CornerStyle == CornerPreference.Rounded ? 10 : 6);
            int dimAlpha = DimUnfocused ? Math.Max(120, Math.Min(255, (int)Math.Round(UnfocusedOpacity * 2.55))) : 255;

            for (int i = 0; i < _previewCount; i++)
            {
                RectangleF rf = CurrentRect(i);
                Rectangle r = Rectangle.Round(rf);
                if (r.Width < 2 || r.Height < 2) continue;

                Color fill = i == 0
                    ? Color.FromArgb(24 + AccentColor.R / 9, 28 + AccentColor.G / 9, 36 + AccentColor.B / 9)
                    : Color.FromArgb(dimAlpha, 26, 35, 49);
                Color stroke = i == 0 ? AccentColor : Color.FromArgb(dimAlpha, 71, 85, 105);

                if (i == 0)
                {
                    using (var gp = ModeCard.RoundRect(r, cornerR))
                    using (var gpen = new Pen(Color.FromArgb(65, AccentColor.R, AccentColor.G, AccentColor.B), 4f))
                    {
                        g.DrawPath(gpen, gp);
                    }
                }

                using (var path = ModeCard.RoundRect(r, cornerR))
                using (var b = new SolidBrush(fill))
                using (var p = new Pen(stroke, i == 0 ? 1.8f : 1f))
                {
                    g.FillPath(b, path);
                    g.DrawPath(p, path);
                }

                using (var font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
                using (var tb = new SolidBrush(i == 0 ? Color.FromArgb(224, 247, 250) : Color.FromArgb(dimAlpha, 148, 163, 184)))
                {
                    var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(string.Format("Win {0}", i + 1), font, tb, r, fmt);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }
    }

    public class MainForm : Form
    {
        private AppConfig _config;
        private readonly string _configPath;
        private readonly List<ModeCard> _modeCards = new List<ModeCard>();
        private readonly Dictionary<IntPtr, Rectangle> _savedRects = new Dictionary<IntPtr, Rectangle>();
        private readonly Dictionary<IntPtr, Native.WINDOWPLACEMENT> _savedPlacements = new Dictionary<IntPtr, Native.WINDOWPLACEMENT>();
        private readonly Dictionary<IntPtr, Rectangle> _lastTargets = new Dictionary<IntPtr, Rectangle>();
        private readonly Dictionary<IntPtr, long> _enforceUntil = new Dictionary<IntPtr, long>();
        private readonly Dictionary<IntPtr, int> _enforceRetries = new Dictionary<IntPtr, int>();
        private readonly HashSet<IntPtr> _knownWindows = new HashSet<IntPtr>();
        private readonly string _hiddenLogPath;
        private int _failedHotkeys;
        private Icon _appIcon;
        private Bitmap _logoBitmap;
        private readonly List<ActiveAnimation> _animations = new List<ActiveAnimation>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private LivePreviewPanel _preview;
        private TrackBar _ratioBar;
        private Label _ratioVal;
        private TrackBar _innerGapBar;
        private Label _innerGapVal;
        private TrackBar _outerGapBar;
        private Label _outerGapVal;
        private CheckBox _animateChk;
        private ComboBox _animStyleBox;
        private TrackBar _durationBar;
        private Label _durationVal;
        private TrackBar _staggerBar;
        private Label _staggerVal;
        private CheckBox _borderChk;
        private ComboBox _themeBox;
        private ComboBox _cornerBox;
        private CheckBox _dimChk;
        private TrackBar _opacityBar;
        private Label _opacityVal;
        private CheckBox _autoTileChk;
        private CheckBox _includeSelfChk;
        private CheckBox _startupChk;
        private Label _titleLbl;
        private Button _tileBtn;
        private Label _statusLbl;
        private ListBox _windowList;
        private NotifyIcon _tray;
        private GlowBorderOverlay _glowOverlay;
        private OsdPillOverlay _osd;
        private IntPtr _dragHwnd = IntPtr.Zero;
        private Rectangle _dragStartRect = Rectangle.Empty;
        private bool _wasLeftDown;
        private readonly HashSet<IntPtr> _styledWindows = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> _floatingWindows = new HashSet<IntPtr>();
        private readonly List<IntPtr> _windowOrder = new List<IntPtr>();
        private readonly Dictionary<IntPtr, int> _windowWorkspaces = new Dictionary<IntPtr, int>();
        private readonly Dictionary<int, string> _workspaceModes = new Dictionary<int, string>();
        private readonly List<int> _registeredHotkeys = new List<int>();
        private readonly List<string> _failedHotkeyNames = new List<string>();
        private bool _hotkeysRegistered;
        private int _activeWorkspace = 1;
        private int _recentWorkspace = 1;
        private IntPtr _lastForeground = IntPtr.Zero;
        private System.Windows.Forms.Timer _watchTimer;
        private System.Windows.Forms.Timer _animTimer;
        private System.Windows.Forms.Timer _effectsTimer;
        private System.Windows.Forms.Timer _ipcTimer;
        private bool _highResTimerActive;
        private EventWaitHandle _showEvent;
        private bool _forceExit;
        private bool _startHidden;
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "RixorTill";

        public MainForm(bool startHidden, EventWaitHandle showEvent)
        {
            _startHidden = startHidden;
            _showEvent = showEvent;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".rixortill");
            _configPath = Path.Combine(dir, "gui-config.json");
            _hiddenLogPath = Path.Combine(dir, "hidden-windows.txt");
            _config = LoadConfig();
            RecoverHiddenWindowsFromPreviousCrash();

            Text = "RixorTill v1.1.1 — Multi-Mode Tiling Manager";
            Size = new Size(1060, 720);
            MinimumSize = new Size(920, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(12, 16, 23);
            ForeColor = Color.FromArgb(238, 242, 247);
            Font = new Font("Segoe UI", 9f);
            _appIcon = CreateAppIcon();
            Icon = _appIcon;

            _glowOverlay = new GlowBorderOverlay();
            _osd = new OsdPillOverlay();

            BuildUi();
            BuildTray();
            SyncControlsFromConfig();
            RefreshWindowList();

            foreach (var w in GetManageableWindows()) _knownWindows.Add(w.Handle);

            _watchTimer = new System.Windows.Forms.Timer { Interval = 120 };
            _watchTimer.Tick += WatchTimer_Tick;
            _watchTimer.Start();

            _animTimer = new System.Windows.Forms.Timer { Interval = 8 };
            _animTimer.Tick += AnimTimer_Tick;
            _animTimer.Start();

            _effectsTimer = new System.Windows.Forms.Timer { Interval = 50 };
            _effectsTimer.Tick += (s, e) => SyncVisualEffects();
            _effectsTimer.Start();

            _ipcTimer = new System.Windows.Forms.Timer { Interval = 250 };
            _ipcTimer.Tick += (s, e) =>
            {
                if (_showEvent != null && _showEvent.WaitOne(0))
                {
                    ShowAndActivate();
                }
            };
            _ipcTimer.Start();

            Shown += (s, e) =>
            {
                if (!_hotkeysRegistered)
                {
                    RegisterGlobalHotkeys();
                }
                if (_config.AutoTile && !_startHidden)
                {
                    TileWindowsNow(null);
                }
                if (_startHidden)
                {
                    Hide();
                }
            };
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden && !IsHandleCreated)
            {
                CreateHandle();
                RegisterGlobalHotkeys();
                if (_config.AutoTile)
                {
                    TileWindowsNow(null);
                }
                value = false;
            }
            base.SetVisibleCore(value);
        }

        private const int HK_FOCUS_LEFT = 9201;
        private const int HK_FOCUS_RIGHT = 9202;
        private const int HK_FOCUS_UP = 9203;
        private const int HK_FOCUS_DOWN = 9204;
        private const int HK_FOCUS_LEFT_ALT = 9205;
        private const int HK_FOCUS_RIGHT_ALT = 9206;
        private const int HK_FOCUS_UP_ALT = 9207;
        private const int HK_FOCUS_DOWN_ALT = 9208;
        private const int HK_FOCUS_CYCLE = 9209;
        private const int HK_MOVE_LEFT = 9211;
        private const int HK_MOVE_RIGHT = 9212;
        private const int HK_MOVE_UP = 9213;
        private const int HK_MOVE_DOWN = 9214;
        private const int HK_MOVE_LEFT_ALT = 9215;
        private const int HK_MOVE_RIGHT_ALT = 9216;
        private const int HK_MOVE_UP_ALT = 9217;
        private const int HK_MOVE_DOWN_ALT = 9218;
        private const int HK_RESIZE_W_MINUS = 9221;
        private const int HK_RESIZE_W_PLUS = 9222;
        private const int HK_RESIZE_H_MINUS = 9223;
        private const int HK_RESIZE_H_PLUS = 9224;
        private const int HK_TOGGLE_DIR = 9231;
        private const int HK_TOGGLE_FLOAT = 9232;
        private const int HK_TOGGLE_TILING = 9233;
        private const int HK_TOGGLE_FULLSCREEN = 9234;
        private const int HK_TOGGLE_MINIMIZED = 9235;
        private const int HK_CLOSE_WIN = 9236;
        private const int HK_EXIT = 9237;
        private const int HK_RELOAD = 9238;
        private const int HK_REDRAW = 9239;
        private const int HK_LAUNCH_TERM = 9240;
        private const int HK_WS_NEXT = 9241;
        private const int HK_WS_PREV = 9242;
        private const int HK_WS_RECENT = 9243;
        private const int HK_WS_FOCUS_BASE = 9300; // 9301..9309
        private const int HK_WS_MOVE_BASE = 9320;  // 9321..9329

        private void RegisterKey(int id, uint mods, Keys key, string label)
        {
            try
            {
                if (Native.RegisterHotKey(Handle, id, mods | Native.MOD_NOREPEAT, (uint)key))
                {
                    _registeredHotkeys.Add(id);
                }
                else
                {
                    _failedHotkeys++;
                    _failedHotkeyNames.Add(label);
                }
            }
            catch
            {
                _failedHotkeys++;
                _failedHotkeyNames.Add(label);
            }
        }

        private void RegisterGlobalHotkeys()
        {
            if (_registeredHotkeys.Count > 0)
            {
                UnregisterGlobalHotkeys();
            }
            _failedHotkeys = 0;
            _failedHotkeyNames.Clear();

            uint alt = Native.MOD_ALT;
            uint altShift = Native.MOD_ALT | Native.MOD_SHIFT;
            uint altCtrl = Native.MOD_ALT | Native.MOD_CONTROL;

            // 14 layout shortcuts (UNCHANGED: Alt+Ctrl+1..0 / R,D,B,S)
            foreach (var info in TilingEngine.Modes)
            {
                RegisterKey(info.HotkeyId, altCtrl, info.HotkeyKey, info.HotkeyLabel);
            }

            // RixorTill panel & control shortcuts
            RegisterKey(Native.HOTKEY_CYCLE_MODE, altShift, Keys.G, "Alt+Shift+G");
            RegisterKey(Native.HOTKEY_TILE_NOW, altShift, Keys.T, "Alt+Shift+T");
            RegisterKey(Native.HOTKEY_TOGGLE_PAUSE, altShift, Keys.P, "Alt+Shift+P");
            RegisterKey(Native.HOTKEY_SHOW_PANEL, altShift, Keys.O, "Alt+Shift+O");

            // Real GlazeWM Focus shortcuts
            RegisterKey(HK_FOCUS_LEFT, alt, Keys.H, "Alt+H");
            RegisterKey(HK_FOCUS_RIGHT, alt, Keys.L, "Alt+L");
            RegisterKey(HK_FOCUS_UP, alt, Keys.K, "Alt+K");
            RegisterKey(HK_FOCUS_DOWN, alt, Keys.J, "Alt+J");
            RegisterKey(HK_FOCUS_LEFT_ALT, alt, Keys.Left, "Alt+Left");
            RegisterKey(HK_FOCUS_RIGHT_ALT, alt, Keys.Right, "Alt+Right");
            RegisterKey(HK_FOCUS_UP_ALT, alt, Keys.Up, "Alt+Up");
            RegisterKey(HK_FOCUS_DOWN_ALT, alt, Keys.Down, "Alt+Down");
            RegisterKey(HK_FOCUS_CYCLE, alt, Keys.Space, "Alt+Space");

            // Real GlazeWM Move/Swap shortcuts
            RegisterKey(HK_MOVE_LEFT, altShift, Keys.H, "Alt+Shift+H");
            RegisterKey(HK_MOVE_RIGHT, altShift, Keys.L, "Alt+Shift+L");
            RegisterKey(HK_MOVE_UP, altShift, Keys.K, "Alt+Shift+K");
            RegisterKey(HK_MOVE_DOWN, altShift, Keys.J, "Alt+Shift+J");
            RegisterKey(HK_MOVE_LEFT_ALT, altShift, Keys.Left, "Alt+Shift+Left");
            RegisterKey(HK_MOVE_RIGHT_ALT, altShift, Keys.Right, "Alt+Shift+Right");
            RegisterKey(HK_MOVE_UP_ALT, altShift, Keys.Up, "Alt+Shift+Up");
            RegisterKey(HK_MOVE_DOWN_ALT, altShift, Keys.Down, "Alt+Shift+Down");

            // Real GlazeWM Resize shortcuts (ratio & gap adjustments)
            RegisterKey(HK_RESIZE_W_MINUS, alt, Keys.U, "Alt+U");
            RegisterKey(HK_RESIZE_W_PLUS, alt, Keys.P, "Alt+P");
            RegisterKey(HK_RESIZE_H_MINUS, alt, Keys.I, "Alt+I");
            RegisterKey(HK_RESIZE_H_PLUS, alt, Keys.O, "Alt+O");

            // Real GlazeWM Window State shortcuts
            RegisterKey(HK_TOGGLE_DIR, alt, Keys.V, "Alt+V");
            RegisterKey(HK_TOGGLE_FLOAT, altShift, Keys.Space, "Alt+Shift+Space");
            RegisterKey(HK_TOGGLE_TILING, alt, Keys.T, "Alt+T");
            RegisterKey(HK_TOGGLE_FULLSCREEN, alt, Keys.F, "Alt+F");
            RegisterKey(HK_TOGGLE_MINIMIZED, alt, Keys.M, "Alt+M");
            RegisterKey(HK_CLOSE_WIN, altShift, Keys.Q, "Alt+Shift+Q");
            RegisterKey(HK_LAUNCH_TERM, alt, Keys.Enter, "Alt+Enter");

            // Real GlazeWM WM Control shortcuts
            RegisterKey(HK_EXIT, altShift, Keys.E, "Alt+Shift+E");
            RegisterKey(HK_RELOAD, altShift, Keys.R, "Alt+Shift+R");
            RegisterKey(HK_REDRAW, altShift, Keys.W, "Alt+Shift+W");

            // Real GlazeWM Workspaces (1..9) & cycling
            RegisterKey(HK_WS_NEXT, alt, Keys.S, "Alt+S");
            RegisterKey(HK_WS_PREV, alt, Keys.A, "Alt+A");
            RegisterKey(HK_WS_RECENT, alt, Keys.D, "Alt+D");
            for (int ws = 1; ws <= 9; ws++)
            {
                Keys digit = (Keys)((int)Keys.D0 + ws);
                RegisterKey(HK_WS_FOCUS_BASE + ws, alt, digit, "Alt+" + ws);
                RegisterKey(HK_WS_MOVE_BASE + ws, altShift, digit, "Alt+Shift+" + ws);
            }

            _hotkeysRegistered = true;

            if (_failedHotkeys > 0)
            {
                string sample = string.Join(", ", _failedHotkeyNames.Take(4));
                SetStatus(string.Format("Hotkey conflict ({0}): {1}{2}", _failedHotkeys, sample, _failedHotkeyNames.Count > 4 ? "…" : ""), false);
            }
        }

        private void UnregisterGlobalHotkeys()
        {
            foreach (int id in _registeredHotkeys)
            {
                try { Native.UnregisterHotKey(Handle, id); } catch { }
            }
            _registeredHotkeys.Clear();
            _hotkeysRegistered = false;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                HandleHotkey(m.WParam.ToInt32());
            }
            base.WndProc(ref m);
        }

        private void ShowOsd(string title, string subtitle)
        {
            try
            {
                if (_osd != null)
                {
                    _osd.ShowMessage(title, subtitle, ThemePalette.GetAccent(_config.ThemeColor), Native.GetForegroundWindow());
                }
            }
            catch { }
        }

        private void HandleHotkey(int id)
        {
            // 14 Layout shortcuts (Alt+Ctrl+...)
            foreach (var info in TilingEngine.Modes)
            {
                if (info.HotkeyId == id)
                {
                    SelectMode(info.Mode, true);
                    ShowOsd(info.Title, "Workspace " + _activeWorkspace + "  •  " + info.HotkeyLabel);
                    return;
                }
            }

            if (id >= HK_WS_FOCUS_BASE + 1 && id <= HK_WS_FOCUS_BASE + 9)
            {
                SwitchWorkspace(id - HK_WS_FOCUS_BASE);
                return;
            }
            if (id >= HK_WS_MOVE_BASE + 1 && id <= HK_WS_MOVE_BASE + 9)
            {
                MoveFocusedWindowToWorkspace(id - HK_WS_MOVE_BASE);
                return;
            }

            switch (id)
            {
                case Native.HOTKEY_CYCLE_MODE:
                    int idx = LayoutEngineIndex(_config.TilingMode);
                    var next = TilingEngine.Modes[(idx + 1) % TilingEngine.Modes.Count];
                    SelectMode(next.Mode, true);
                    ShowOsd(next.Title, "Workspace " + _activeWorkspace + "  •  " + next.HotkeyLabel);
                    break;
                case Native.HOTKEY_TILE_NOW:
                case HK_REDRAW:
                    TileWindowsNow(null);
                    ShowOsd("Tiled Windows", "Workspace " + _activeWorkspace + "  •  " + _config.TilingMode);
                    break;
                case Native.HOTKEY_TOGGLE_PAUSE:
                    _config.AutoTile = !_config.AutoTile;
                    _autoTileChk.Checked = _config.AutoTile;
                    SaveConfig();
                    string msg = _config.AutoTile ? "Auto-tiling resumed" : "Auto-tiling paused";
                    SetStatus(msg, _config.AutoTile);
                    ShowOsd(msg, _config.AutoTile ? "New windows will auto-tile" : "Press Alt+Shift+P to resume");
                    break;
                case Native.HOTKEY_SHOW_PANEL:
                    if (Visible) Hide();
                    else ShowAndActivate();
                    break;
                case HK_FOCUS_LEFT:
                case HK_FOCUS_LEFT_ALT:
                    FocusInDirection(-1, 0);
                    break;
                case HK_FOCUS_RIGHT:
                case HK_FOCUS_RIGHT_ALT:
                    FocusInDirection(1, 0);
                    break;
                case HK_FOCUS_UP:
                case HK_FOCUS_UP_ALT:
                    FocusInDirection(0, -1);
                    break;
                case HK_FOCUS_DOWN:
                case HK_FOCUS_DOWN_ALT:
                    FocusInDirection(0, 1);
                    break;
                case HK_FOCUS_CYCLE:
                    CycleFocusedWindow();
                    break;
                case HK_MOVE_LEFT:
                case HK_MOVE_LEFT_ALT:
                    MoveFocusedInDirection(-1, 0);
                    break;
                case HK_MOVE_RIGHT:
                case HK_MOVE_RIGHT_ALT:
                    MoveFocusedInDirection(1, 0);
                    break;
                case HK_MOVE_UP:
                case HK_MOVE_UP_ALT:
                    MoveFocusedInDirection(0, -1);
                    break;
                case HK_MOVE_DOWN:
                case HK_MOVE_DOWN_ALT:
                    MoveFocusedInDirection(0, 1);
                    break;
                case HK_RESIZE_W_MINUS:
                    AdjustMasterRatio(-0.05);
                    break;
                case HK_RESIZE_W_PLUS:
                    AdjustMasterRatio(0.05);
                    break;
                case HK_RESIZE_H_MINUS:
                    AdjustInnerGap(-2);
                    break;
                case HK_RESIZE_H_PLUS:
                    AdjustInnerGap(2);
                    break;
                case HK_TOGGLE_DIR:
                    ToggleOrientationMode();
                    break;
                case HK_TOGGLE_FLOAT:
                    ToggleFocusedFloating(true);
                    break;
                case HK_TOGGLE_TILING:
                    ToggleFocusedFloating(false);
                    break;
                case HK_TOGGLE_FULLSCREEN:
                    ToggleFocusedFullscreen();
                    break;
                case HK_TOGGLE_MINIMIZED:
                    MinimizeFocusedWindow();
                    break;
                case HK_CLOSE_WIN:
                    CloseFocusedWindow();
                    break;
                case HK_LAUNCH_TERM:
                    LaunchTerminal();
                    break;
                case HK_WS_NEXT:
                    SwitchWorkspace((_activeWorkspace % 9) + 1);
                    break;
                case HK_WS_PREV:
                    SwitchWorkspace(((_activeWorkspace + 7) % 9) + 1);
                    break;
                case HK_WS_RECENT:
                    SwitchWorkspace(_recentWorkspace);
                    break;
                case HK_RELOAD:
                    _config = LoadConfig();
                    SyncControlsFromConfig();
                    TileWindowsNow(null);
                    _tray.ShowBalloonTip(800, "RixorTill", "Config reloaded", ToolTipIcon.Info);
                    break;
                case HK_EXIT:
                    _forceExit = true;
                    _tray.Visible = false;
                    Close();
                    break;
            }
        }

        private void FocusInDirection(int dx, int dy)
        {
            var windows = GetManageableWindows();
            if (windows.Count < 2) return;
            IntPtr fg = Native.GetForegroundWindow();
            var current = windows.FirstOrDefault(w => w.Handle == fg);
            if (current == null)
            {
                Native.SetForegroundWindow(windows[0].Handle);
                return;
            }

            Rectangle cr = Native.GetVisualRect(current.Handle);
            int cx = cr.X + cr.Width / 2;
            int cy = cr.Y + cr.Height / 2;
            WindowItem best = null;
            double bestScore = double.MaxValue;

            foreach (var w in windows)
            {
                if (w.Handle == fg) continue;
                Rectangle r = Native.GetVisualRect(w.Handle);
                int vx = (r.X + r.Width / 2) - cx;
                int vy = (r.Y + r.Height / 2) - cy;
                int primary = dx != 0 ? vx * dx : vy * dy;
                int secondary = dx != 0 ? Math.Abs(vy) : Math.Abs(vx);
                if (primary <= 10) continue;
                double score = primary + secondary * 2.0;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = w;
                }
            }

            if (best != null)
            {
                var mode = TilingEngine.ParseMode(_config.TilingMode);
                if (mode == TilingMode.Monocle || mode == TilingMode.Deck)
                {
                    Native.SetWindowPos(best.Handle, Native.HWND_TOP, 0, 0, 0, 0,
                        Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                }
                Native.SetForegroundWindow(best.Handle);
            }
        }

        private void CycleFocusedWindow()
        {
            var windows = GetManageableWindows();
            if (windows.Count == 0) return;
            IntPtr fg = Native.GetForegroundWindow();
            int idx = windows.FindIndex(w => w.Handle == fg);
            var next = windows[(idx + 1) % windows.Count];
            var mode = TilingEngine.ParseMode(_config.TilingMode);
            if (mode == TilingMode.Monocle || mode == TilingMode.Deck)
            {
                Native.SetWindowPos(next.Handle, Native.HWND_TOP, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            }
            Native.SetForegroundWindow(next.Handle);
        }

        private void MoveFocusedInDirection(int dx, int dy)
        {
            var windows = GetManageableWindows();
            if (windows.Count < 2) return;
            IntPtr fg = Native.GetForegroundWindow();
            int fromIdx = windows.FindIndex(w => w.Handle == fg);
            if (fromIdx < 0) return;

            Rectangle cr = Native.GetVisualRect(fg);
            int cx = cr.X + cr.Width / 2;
            int cy = cr.Y + cr.Height / 2;
            int bestIdx = -1;
            double bestScore = double.MaxValue;

            for (int i = 0; i < windows.Count; i++)
            {
                if (i == fromIdx) continue;
                Rectangle r = Native.GetVisualRect(windows[i].Handle);
                int vx = (r.X + r.Width / 2) - cx;
                int vy = (r.Y + r.Height / 2) - cy;
                int primary = dx != 0 ? vx * dx : vy * dy;
                int secondary = dx != 0 ? Math.Abs(vy) : Math.Abs(vx);
                if (primary <= 10) continue;
                double score = primary + secondary * 2.0;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            if (bestIdx < 0)
            {
                bestIdx = (dx + dy > 0)
                    ? (fromIdx + 1) % windows.Count
                    : (fromIdx + windows.Count - 1) % windows.Count;
            }

            SyncWindowOrder(windows);
            int orderA = _windowOrder.IndexOf(windows[fromIdx].Handle);
            int orderB = _windowOrder.IndexOf(windows[bestIdx].Handle);
            if (orderA >= 0 && orderB >= 0)
            {
                IntPtr tmp = _windowOrder[orderA];
                _windowOrder[orderA] = _windowOrder[orderB];
                _windowOrder[orderB] = tmp;
                TileWindowsNow(null);
            }
        }

        private void AdjustMasterRatio(double delta)
        {
            _config.MasterRatio = Math.Max(0.2, Math.Min(0.85, Math.Round(_config.MasterRatio + delta, 2)));
            int pct = (int)Math.Round(_config.MasterRatio * 100);
            _ratioBar.Value = Math.Max(20, Math.Min(85, pct));
            _ratioVal.Text = pct + "%";
            _preview.MasterRatio = _config.MasterRatio;
            foreach (var c in _modeCards) { c.MasterRatio = _config.MasterRatio; c.Invalidate(); }
            _preview.TriggerLayout(false);
            SaveConfig();
            TileWindowsNow(null);
        }

        private void AdjustInnerGap(int delta)
        {
            _config.InnerGap = Math.Max(0, Math.Min(32, _config.InnerGap + delta));
            _innerGapBar.Value = _config.InnerGap;
            _innerGapVal.Text = _config.InnerGap + " px";
            _preview.InnerGap = _config.InnerGap;
            _preview.TriggerLayout(false);
            SaveConfig();
            TileWindowsNow(null);
        }

        private void ToggleOrientationMode()
        {
            var mode = TilingEngine.ParseMode(_config.TilingMode);
            TilingMode next;
            if (mode == TilingMode.MasterStack) next = TilingMode.MasterTop;
            else if (mode == TilingMode.MasterTop) next = TilingMode.MasterRight;
            else if (mode == TilingMode.MasterRight) next = TilingMode.MasterBottom;
            else if (mode == TilingMode.MasterBottom) next = TilingMode.MasterStack;
            else if (mode == TilingMode.Columns) next = TilingMode.Rows;
            else if (mode == TilingMode.Rows) next = TilingMode.Columns;
            else next = TilingMode.MasterStack;
            SelectMode(next, true);
            ShowOsd(next.ToString(), "Rotated orientation");
        }

        private void ToggleFocusedFloating(bool centerWhenFloating)
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || !Native.IsWindow(fg)) return;

            if (_floatingWindows.Contains(fg))
            {
                _floatingWindows.Remove(fg);
                SetStatus("Window set to tiling", true);
                TileWindowsNow(null);
            }
            else
            {
                _floatingWindows.Add(fg);
                if (centerWhenFloating)
                {
                    if (Native.IsZoomed(fg)) Native.EnsureUnmaximized(fg, null);
                    Rectangle work = Screen.FromHandle(fg).WorkingArea;
                    int fw = Math.Min(work.Width - 120, Math.Max(640, (int)(work.Width * 0.65)));
                    int fh = Math.Min(work.Height - 100, Math.Max(420, (int)(work.Height * 0.7)));
                    Native.SetVisualRect(fg, new Rectangle(work.X + (work.Width - fw) / 2, work.Y + (work.Height - fh) / 2, fw, fh));
                }
                SetStatus("Window set to floating", true);
                TileWindowsNow(null, true);
            }
        }

        private void ToggleFocusedFullscreen()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || !Native.IsWindow(fg)) return;

            if (Native.IsZoomed(fg))
            {
                Native.EnsureUnmaximized(fg, null);
                _enforceUntil.Remove(fg);
                TileWindowsNow(null, true);
            }
            else
            {
                _enforceUntil.Remove(fg);
                Native.ShowWindow(fg, Native.SW_MAXIMIZE);
                _glowOverlay.HideOverlay();
            }
        }

        private void MinimizeFocusedWindow()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || !Native.IsWindow(fg)) return;
            Native.ShowWindow(fg, Native.SW_MINIMIZE);
            TileWindowsNow(null, true);
        }

        private void CloseFocusedWindow()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || !Native.IsWindow(fg)) return;
            Native.PostMessage(fg, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        private void LaunchTerminal()
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "wt.exe", UseShellExecute = true });
            }
            catch
            {
                try { Process.Start(new ProcessStartInfo { FileName = "cmd.exe", UseShellExecute = true }); } catch { }
            }
        }

        private void SwitchWorkspace(int targetWs)
        {
            if (targetWs < 1 || targetWs > 9 || targetWs == _activeWorkspace) return;

            // Remember mode for current workspace
            _workspaceModes[_activeWorkspace] = _config.TilingMode;

            // Tag any currently visible manageable windows into the active workspace
            foreach (var w in GetManageableWindows())
            {
                if (!_windowWorkspaces.ContainsKey(w.Handle))
                {
                    _windowWorkspaces[w.Handle] = _activeWorkspace;
                }
            }

            // Clean up closed window handles
            foreach (var stale in _windowWorkspaces.Keys.Where(h => !Native.IsWindow(h)).ToList())
            {
                _windowWorkspaces.Remove(stale);
                _floatingWindows.Remove(stale);
            }

            _recentWorkspace = _activeWorkspace;
            _activeWorkspace = targetWs;

            foreach (var kv in _windowWorkspaces.ToList())
            {
                if (!Native.IsWindow(kv.Key)) continue;
                if (kv.Value == _activeWorkspace)
                {
                    Native.ShowWindow(kv.Key, Native.SW_SHOWNOACTIVATE);
                }
                else
                {
                    Native.ShowWindow(kv.Key, Native.SW_HIDE);
                }
            }
            PersistHiddenWindows();

            string wsMode;
            if (_workspaceModes.TryGetValue(_activeWorkspace, out wsMode))
            {
                _config.TilingMode = wsMode;
                SyncControlsFromConfig();
            }

            SetStatus("Workspace " + _activeWorkspace + " — " + _config.TilingMode, true);
            ShowOsd("Workspace " + _activeWorkspace, _config.TilingMode);

            var visible = GetManageableWindows();
            if (visible.Count > 0)
            {
                Native.SetForegroundWindow(visible[0].Handle);
                TileWindowsNow(null, true);
            }
            else
            {
                _glowOverlay.HideOverlay();
                RefreshWindowList();
            }
        }

        private void MoveFocusedWindowToWorkspace(int targetWs)
        {
            if (targetWs < 1 || targetWs > 9) return;
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == Handle || !Native.IsWindow(fg)) return;

            _windowWorkspaces[fg] = targetWs;
            if (targetWs != _activeWorkspace)
            {
                SwitchWorkspace(targetWs);
                Native.SetForegroundWindow(fg);
            }
        }

        private void ShowAllWorkspaceWindows()
        {
            foreach (var kv in _windowWorkspaces.ToList())
            {
                if (Native.IsWindow(kv.Key))
                {
                    Native.ShowWindow(kv.Key, Native.SW_SHOWNOACTIVATE);
                }
            }
            ClearHiddenWindowsLog();
        }

        private void PersistHiddenWindows()
        {
            try
            {
                var hidden = _windowWorkspaces
                    .Where(kv => kv.Value != _activeWorkspace && Native.IsWindow(kv.Key))
                    .Select(kv => kv.Key.ToInt64().ToString())
                    .ToArray();
                string dir = Path.GetDirectoryName(_hiddenLogPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllLines(_hiddenLogPath, hidden);
            }
            catch { }
        }

        private void ClearHiddenWindowsLog()
        {
            try
            {
                if (File.Exists(_hiddenLogPath)) File.Delete(_hiddenLogPath);
            }
            catch { }
        }

        private void RecoverHiddenWindowsFromPreviousCrash()
        {
            try
            {
                if (!File.Exists(_hiddenLogPath)) return;
                foreach (string line in File.ReadAllLines(_hiddenLogPath))
                {
                    long raw;
                    if (long.TryParse(line.Trim(), out raw))
                    {
                        IntPtr hWnd = new IntPtr(raw);
                        if (Native.IsWindow(hWnd))
                        {
                            Native.ShowWindow(hWnd, Native.SW_SHOWNOACTIVATE);
                        }
                    }
                }
                File.Delete(_hiddenLogPath);
            }
            catch { }
        }

        private void SyncWindowOrder(List<WindowItem> windows)
        {
            var alive = new HashSet<IntPtr>(windows.Select(w => w.Handle));
            _windowOrder.RemoveAll(h => !alive.Contains(h));
            foreach (var w in windows)
            {
                if (!_windowOrder.Contains(w.Handle))
                {
                    _windowOrder.Add(w.Handle);
                }
            }
        }

        private static int LayoutEngineIndex(string id)
        {
            for (int i = 0; i < TilingEngine.Modes.Count; i++)
            {
                if (string.Equals(TilingEngine.Modes[i].Id, id, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return 0;
        }

        private Icon CreateAppIcon()
        {
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null) return extracted;
            }
            catch { }
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(12, 16, 23));
                using (var accent = new SolidBrush(Color.FromArgb(34, 211, 238)))
                using (var slate = new SolidBrush(Color.FromArgb(56, 75, 102)))
                {
                    g.FillRectangle(accent, 3, 3, 14, 26);
                    g.FillRectangle(slate, 19, 3, 10, 12);
                    g.FillRectangle(slate, 19, 17, 10, 12);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(14)
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65f));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58f));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            Controls.Add(root);

            // Header
            var header = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(20, 27, 38), Padding = new Padding(16, 8, 16, 8), Margin = new Padding(0, 0, 0, 10) };
            root.SetColumnSpan(header, 2);
            root.Controls.Add(header, 0, 0);

            _logoBitmap = Icon.ToBitmap();
            var logoBox = new PictureBox
            {
                Image = _logoBitmap,
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(34, 34),
                Location = new Point(12, 7),
                BackColor = Color.Transparent
            };
            header.Controls.Add(logoBox);

            var title = new Label
            {
                Text = "RixorTill",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.FromArgb(34, 211, 238),
                AutoSize = true,
                Location = new Point(54, 9)
            };
            _titleLbl = title;
            var subtitle = new Label
            {
                Text = "14 Tiling Modes  •  Animated Window Open & Relayout",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(158, 16)
            };
            _statusLbl = new Label
            {
                Text = "Ready",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(52, 211, 153),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Size = new Size(300, 24),
                Location = new Point(header.Width - 318, 12)
            };
            header.Resize += (s, e) => { _statusLbl.Left = header.Width - _statusLbl.Width - 16; };
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            header.Controls.Add(_statusLbl);

            // Left column: Mode grid
            var leftCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(17, 23, 33), Padding = new Padding(12), Margin = new Padding(0, 0, 10, 0) };
            root.Controls.Add(leftCard, 0, 1);

            var modesHdr = new Label
            {
                Text = "SELECT TILING MODE",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Dock = DockStyle.Top,
                Height = 24
            };
            var grid = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                BackColor = Color.Transparent
            };
            foreach (var info in TilingEngine.Modes)
            {
                var card = new ModeCard(info);
                card.Click += (s, e) => SelectMode(info.Mode, true);
                _modeCards.Add(card);
                grid.Controls.Add(card);
            }
            leftCard.Controls.Add(grid);
            leftCard.Controls.Add(modesHdr);

            // Right column: preview + settings + actions
            var rightCard = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(17, 23, 33), Padding = new Padding(14), AutoScroll = true };
            root.Controls.Add(rightCard, 1, 1);

            int y = 8;
            var prevHdr = new Label { Text = "LIVE ANIMATION PREVIEW", Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = Color.FromArgb(148, 163, 184), Location = new Point(12, y), AutoSize = true };
            rightCard.Controls.Add(prevHdr);
            y += 20;

            _preview = new LivePreviewPanel { Location = new Point(12, y), Size = new Size(300, 138), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            rightCard.Controls.Add(_preview);
            y += 146;

            var simBtn = MakeButton("Animate New Window Preview", Color.FromArgb(30, 41, 59), Color.FromArgb(224, 242, 254), new Point(12, y), new Size(300, 30));
            simBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            simBtn.Click += (s, e) => { _preview.TriggerLayout(true); };
            rightCard.Controls.Add(simBtn);
            y += 40;

            // Sliders
            y = AddSliderRow(rightCard, y, "Master Ratio", 20, 85, 55, out _ratioBar, out _ratioVal);
            _ratioBar.Scroll += (s, e) =>
            {
                _config.MasterRatio = _ratioBar.Value / 100.0;
                _ratioVal.Text = _ratioBar.Value + "%";
                _preview.MasterRatio = _config.MasterRatio;
                foreach (var c in _modeCards) { c.MasterRatio = _config.MasterRatio; c.Invalidate(); }
                _preview.TriggerLayout(false);
                SaveConfig();
            };

            _ratioBar.MouseUp += (s, e) => { if (_config.AutoTile) TileWindowsNow(null, true); };

            y = AddSliderRow(rightCard, y, "Inner Gap", 0, 32, 10, out _innerGapBar, out _innerGapVal);
            _innerGapBar.Scroll += (s, e) =>
            {
                _config.InnerGap = _innerGapBar.Value;
                _innerGapVal.Text = _innerGapBar.Value + " px";
                _preview.InnerGap = _config.InnerGap;
                _preview.TriggerLayout(false);
                SaveConfig();
            };
            _innerGapBar.MouseUp += (s, e) => { if (_config.AutoTile) TileWindowsNow(null, true); };

            y = AddSliderRow(rightCard, y, "Outer Gap", 0, 40, 12, out _outerGapBar, out _outerGapVal);
            _outerGapBar.Scroll += (s, e) =>
            {
                _config.OuterGap = _outerGapBar.Value;
                _outerGapVal.Text = _outerGapBar.Value + " px";
                _preview.OuterGap = _config.OuterGap;
                _preview.TriggerLayout(false);
                SaveConfig();
            };
            _outerGapBar.MouseUp += (s, e) => { if (_config.AutoTile) TileWindowsNow(null, true); };

            // Animation controls
            _animateChk = new CheckBox
            {
                Text = "Animate new windows & layout changes",
                Location = new Point(12, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            _animateChk.CheckedChanged += (s, e) =>
            {
                _config.AnimateWindows = _animateChk.Checked;
                _preview.AnimateEnabled = _config.AnimateWindows;
                SaveConfig();
            };
            rightCard.Controls.Add(_animateChk);
            y += 26;

            var styleLbl = new Label { Text = "Animation Style", Location = new Point(12, y + 3), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8.2f) };
            _animStyleBox = new ComboBox
            {
                Location = new Point(112, y),
                Size = new Size(200, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(13, 18, 26),
                ForeColor = Color.FromArgb(238, 242, 247),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            _animStyleBox.Items.AddRange(Enum.GetNames(typeof(AnimationStyle)));
            _animStyleBox.SelectedIndexChanged += (s, e) =>
            {
                _config.AnimationStyle = Convert.ToString(_animStyleBox.SelectedItem);
                _preview.AnimStyle = ParseAnimStyle(_config.AnimationStyle);
                _preview.TriggerLayout(true);
                SaveConfig();
            };
            rightCard.Controls.Add(styleLbl);
            rightCard.Controls.Add(_animStyleBox);
            y += 32;

            y = AddSliderRow(rightCard, y, "Duration", 80, 700, 320, out _durationBar, out _durationVal);
            _durationBar.TickFrequency = 40;
            _durationBar.Scroll += (s, e) =>
            {
                _config.AnimationDurationMs = _durationBar.Value;
                _durationVal.Text = _durationBar.Value + " ms";
                _preview.DurationMs = _config.AnimationDurationMs;
                SaveConfig();
            };

            y = AddSliderRow(rightCard, y, "Stagger", 0, 60, 24, out _staggerBar, out _staggerVal);
            _staggerBar.Scroll += (s, e) =>
            {
                _config.AnimationStaggerMs = _staggerBar.Value;
                _staggerVal.Text = _staggerBar.Value + " ms";
                _preview.StaggerMs = _config.AnimationStaggerMs;
                _preview.TriggerLayout(true);
                SaveConfig();
            };

            // Appearance & visual effects controls
            var fxHdr = new Label
            {
                Text = "VISUAL EFFECTS",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(12, y + 2),
                AutoSize = true
            };
            rightCard.Controls.Add(fxHdr);
            y += 22;

            _borderChk = new CheckBox
            {
                Text = "Glowing focused window border",
                Location = new Point(12, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            _borderChk.CheckedChanged += (s, e) =>
            {
                _config.FocusedBorderEnabled = _borderChk.Checked;
                if (!_config.FocusedBorderEnabled) _glowOverlay.HideOverlay();
                SyncVisualEffects(true);
                SaveConfig();
            };
            rightCard.Controls.Add(_borderChk);
            y += 26;

            var themeLbl = new Label { Text = "Accent Theme", Location = new Point(12, y + 3), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8.2f) };
            _themeBox = new ComboBox
            {
                Location = new Point(112, y),
                Size = new Size(200, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(13, 18, 26),
                ForeColor = Color.FromArgb(238, 242, 247),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            _themeBox.Items.AddRange(ThemePalette.Names);
            _themeBox.SelectedIndexChanged += (s, e) =>
            {
                _config.ThemeColor = Convert.ToString(_themeBox.SelectedItem);
                ApplyThemeColor();
                SyncVisualEffects(true);
                SaveConfig();
            };
            rightCard.Controls.Add(themeLbl);
            rightCard.Controls.Add(_themeBox);
            y += 30;

            var cornerLbl = new Label { Text = "Corner Style", Location = new Point(12, y + 3), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8.2f) };
            _cornerBox = new ComboBox
            {
                Location = new Point(112, y),
                Size = new Size(200, 24),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(13, 18, 26),
                ForeColor = Color.FromArgb(238, 242, 247),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            _cornerBox.Items.AddRange(Enum.GetNames(typeof(CornerPreference)));
            _cornerBox.SelectedIndexChanged += (s, e) =>
            {
                _config.CornerStyle = Convert.ToString(_cornerBox.SelectedItem);
                _preview.CornerStyle = ParseCornerStyle(_config.CornerStyle);
                _preview.Invalidate();
                SyncVisualEffects(true);
                SaveConfig();
            };
            rightCard.Controls.Add(cornerLbl);
            rightCard.Controls.Add(_cornerBox);
            y += 30;

            _dimChk = new CheckBox
            {
                Text = "Dim unfocused windows (transparency)",
                Location = new Point(12, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            _dimChk.CheckedChanged += (s, e) =>
            {
                _config.DimUnfocused = _dimChk.Checked;
                _preview.DimUnfocused = _config.DimUnfocused;
                _preview.Invalidate();
                SyncVisualEffects(true);
                SaveConfig();
            };
            rightCard.Controls.Add(_dimChk);
            y += 24;

            y = AddSliderRow(rightCard, y, "Unfocused Opacity", 60, 100, 90, out _opacityBar, out _opacityVal);
            _opacityBar.Scroll += (s, e) =>
            {
                _config.UnfocusedOpacity = _opacityBar.Value;
                _opacityVal.Text = _opacityBar.Value + "%";
                _preview.UnfocusedOpacity = _config.UnfocusedOpacity;
                _preview.Invalidate();
                SyncVisualEffects(true);
                SaveConfig();
            };

            _autoTileChk = new CheckBox
            {
                Text = "Auto-tile newly opened windows",
                Location = new Point(12, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(56, 189, 248)
            };
            _autoTileChk.CheckedChanged += (s, e) =>
            {
                _config.AutoTile = _autoTileChk.Checked;
                SetStatus(_config.AutoTile ? "Auto-tiling ON" : "Auto-tiling paused", _config.AutoTile);
                SaveConfig();
            };
            rightCard.Controls.Add(_autoTileChk);
            y += 24;

            _includeSelfChk = new CheckBox
            {
                Text = "Include RixorTill window when tiling",
                Location = new Point(12, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            _includeSelfChk.CheckedChanged += (s, e) =>
            {
                _config.IncludeSelf = _includeSelfChk.Checked;
                SaveConfig();
                RefreshWindowList();
            };
            rightCard.Controls.Add(_includeSelfChk);
            y += 24;

            _startupChk = new CheckBox
            {
                Text = "Run in background on Windows startup",
                Location = new Point(12, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            _startupChk.Checked = IsStartupEnabled();
            _startupChk.CheckedChanged += (s, e) => SetStartupEnabled(_startupChk.Checked);
            rightCard.Controls.Add(_startupChk);
            y += 24;

            var hkLbl = new Label
            {
                Text = "Alt+Ctrl+1..0/R,D,B,S Layouts • Alt+H/J/K/L Focus • Alt+Shift+H/J/K/L Move • Alt+1..9 WS",
                Location = new Point(12, y),
                Size = new Size(300, 26),
                Font = new Font("Segoe UI", 7.1f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            rightCard.Controls.Add(hkLbl);
            y += 28;

            // Primary action buttons
            var tileBtn = MakeButton("Tile Now", Color.FromArgb(34, 211, 238), Color.FromArgb(6, 19, 31), new Point(12, y), new Size(146, 36));
            tileBtn.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            tileBtn.Click += (s, e) => TileWindowsNow(null);
            _tileBtn = tileBtn;

            var restoreBtn = MakeButton("Restore Windows", Color.FromArgb(30, 41, 59), Color.FromArgb(226, 232, 240), new Point(166, y), new Size(146, 36));
            restoreBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            restoreBtn.Click += (s, e) => RestoreWindows();
            rightCard.Controls.Add(tileBtn);
            rightCard.Controls.Add(restoreBtn);
            y += 46;

            // Open windows list
            var winHdr = new Label { Text = "DETECTED WINDOWS", Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = Color.FromArgb(148, 163, 184), Location = new Point(12, y), AutoSize = true };
            var rulesBtn = new LinkLabel { Text = "App Rules…", Location = new Point(182, y), AutoSize = true, LinkColor = Color.FromArgb(34, 211, 238), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            rulesBtn.Click += (s, e) => OpenAppRulesDialog();
            var refreshBtn = new LinkLabel { Text = "Refresh", Location = new Point(262, y), AutoSize = true, LinkColor = Color.FromArgb(56, 189, 248), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            refreshBtn.Click += (s, e) => RefreshWindowList();
            rightCard.Controls.Add(winHdr);
            rightCard.Controls.Add(rulesBtn);
            rightCard.Controls.Add(refreshBtn);
            y += 20;

            _windowList = new ListBox
            {
                Location = new Point(12, y),
                Size = new Size(300, 96),
                BackColor = Color.FromArgb(13, 18, 26),
                ForeColor = Color.FromArgb(203, 213, 225),
                BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            rightCard.Controls.Add(_windowList);
            y += 106;

            var uninstallBtn = MakeButton("Uninstall RixorTill", Color.FromArgb(46, 22, 30), Color.FromArgb(251, 113, 133), new Point(12, y), new Size(300, 32));
            uninstallBtn.FlatAppearance.BorderColor = Color.FromArgb(127, 29, 45);
            uninstallBtn.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            uninstallBtn.Click += (s, e) => PromptAndUninstall();
            rightCard.Controls.Add(uninstallBtn);
        }

        private int AddSliderRow(Control parent, int y, string label, int min, int max, int val, out TrackBar bar, out Label valLbl)
        {
            var lbl = new Label { Text = label, Location = new Point(12, y), AutoSize = true, ForeColor = Color.FromArgb(148, 163, 184), Font = new Font("Segoe UI", 8.2f) };
            valLbl = new Label { Text = val.ToString(), Location = new Point(250, y), Size = new Size(62, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = Color.FromArgb(224, 242, 254), Anchor = AnchorStyles.Top | AnchorStyles.Right, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold) };
            bar = new TrackBar
            {
                Minimum = min,
                Maximum = max,
                Value = Math.Max(min, Math.Min(max, val)),
                TickStyle = TickStyle.None,
                AutoSize = false,
                Size = new Size(300, 24),
                Location = new Point(12, y + 18),
                BackColor = Color.FromArgb(17, 23, 33),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            parent.Controls.Add(lbl);
            parent.Controls.Add(valLbl);
            parent.Controls.Add(bar);
            return y + 46;
        }

        private Button MakeButton(string text, Color bg, Color fg, Point loc, Size size)
        {
            var b = new Button
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Location = loc,
                Size = size,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void BuildTray()
        {
            var menu = new ContextMenuStrip();
            var showItem = new ToolStripMenuItem("Open RixorTill");
            showItem.Click += (s, e) => ShowAndActivate();
            menu.Items.Add(showItem);

            var tileNow = new ToolStripMenuItem("Tile Now");
            tileNow.Click += (s, e) => TileWindowsNow(null);
            menu.Items.Add(tileNow);

            var modeMenu = new ToolStripMenuItem("Tiling Mode");
            foreach (var info in TilingEngine.Modes)
            {
                var captured = info;
                var item = new ToolStripMenuItem(captured.Title + "    " + captured.HotkeyLabel);
                item.Click += (s, e) => SelectMode(captured.Mode, true);
                modeMenu.DropDownItems.Add(item);
            }
            menu.Items.Add(modeMenu);
            menu.Items.Add(new ToolStripSeparator());

            var uninstallItem = new ToolStripMenuItem("Uninstall RixorTill...");
            uninstallItem.Click += (s, e) => PromptAndUninstall();
            menu.Items.Add(uninstallItem);

            var exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += (s, e) =>
            {
                _forceExit = true;
                _tray.Visible = false;
                Close();
            };
            menu.Items.Add(exitItem);

            _tray = new NotifyIcon
            {
                Icon = Icon,
                Text = "RixorTill — Multi-Mode Tiling",
                ContextMenuStrip = menu,
                Visible = true
            };
            _tray.DoubleClick += (s, e) => ShowAndActivate();
        }

        private void ShowAndActivate()
        {
            _startHidden = false;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                _tray.ShowBalloonTip(1500, "RixorTill", "Running in the background. Press Alt+Shift+O or double-click the tray icon to reopen.", ToolTipIcon.Info);
                return;
            }
            UnregisterGlobalHotkeys();
            SetHighResTimer(false);
            ShowAllWorkspaceWindows();
            ResetAllVisualEffects();
            if (_effectsTimer != null) _effectsTimer.Stop();
            if (_ipcTimer != null) _ipcTimer.Stop();
            if (_glowOverlay != null)
            {
                _glowOverlay.HideOverlay();
                _glowOverlay.Dispose();
            }
            if (_osd != null)
            {
                _osd.Dispose();
                _osd = null;
            }
            if (_logoBitmap != null) { _logoBitmap.Dispose(); _logoBitmap = null; }
            if (_appIcon != null) { _appIcon.Dispose(); _appIcon = null; }
            _tray.Visible = false;
            _tray.Dispose();
            base.OnFormClosing(e);
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(RunValueName) != null;
                }
            }
            catch { return false; }
        }

        private static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exe = Application.ExecutablePath;
                        key.SetValue(RunValueName, "\"" + exe + "\" --background");
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch { }
        }

        private void SyncControlsFromConfig()
        {
            var mode = TilingEngine.ParseMode(_config.TilingMode);
            _ratioBar.Value = Math.Max(20, Math.Min(85, (int)Math.Round(_config.MasterRatio * 100)));
            _ratioVal.Text = _ratioBar.Value + "%";
            _innerGapBar.Value = Math.Max(0, Math.Min(32, _config.InnerGap));
            _innerGapVal.Text = _innerGapBar.Value + " px";
            _outerGapBar.Value = Math.Max(0, Math.Min(40, _config.OuterGap));
            _outerGapVal.Text = _outerGapBar.Value + " px";
            _animateChk.Checked = _config.AnimateWindows;
            _durationBar.Value = Math.Max(80, Math.Min(700, _config.AnimationDurationMs));
            _durationVal.Text = _durationBar.Value + " ms";
            _staggerBar.Value = Math.Max(0, Math.Min(60, _config.AnimationStaggerMs));
            _staggerVal.Text = _staggerBar.Value + " ms";
            _borderChk.Checked = _config.FocusedBorderEnabled;
            _dimChk.Checked = _config.DimUnfocused;
            _opacityBar.Value = Math.Max(60, Math.Min(100, _config.UnfocusedOpacity));
            _opacityVal.Text = _opacityBar.Value + "%";
            _autoTileChk.Checked = _config.AutoTile;
            _includeSelfChk.Checked = _config.IncludeSelf;

            int idx = _animStyleBox.Items.IndexOf(_config.AnimationStyle);
            _animStyleBox.SelectedIndex = idx >= 0 ? idx : 0;

            int themeIdx = _themeBox.Items.IndexOf(_config.ThemeColor);
            _themeBox.SelectedIndex = themeIdx >= 0 ? themeIdx : 0;

            int cornerIdx = _cornerBox.Items.IndexOf(_config.CornerStyle);
            _cornerBox.SelectedIndex = cornerIdx >= 0 ? cornerIdx : 0;

            _preview.Mode = mode;
            _preview.MasterRatio = _config.MasterRatio;
            _preview.InnerGap = _config.InnerGap;
            _preview.OuterGap = _config.OuterGap;
            _preview.AnimateEnabled = _config.AnimateWindows;
            _preview.DurationMs = _config.AnimationDurationMs;
            _preview.StaggerMs = _config.AnimationStaggerMs;
            _preview.AnimStyle = ParseAnimStyle(_config.AnimationStyle);
            _preview.CornerStyle = ParseCornerStyle(_config.CornerStyle);
            _preview.DimUnfocused = _config.DimUnfocused;
            _preview.UnfocusedOpacity = _config.UnfocusedOpacity;

            foreach (var c in _modeCards)
            {
                c.Selected = c.Info.Mode == mode;
                c.MasterRatio = _config.MasterRatio;
                c.Invalidate();
            }

            ApplyThemeColor();
            SyncVisualEffects(true);
        }

        private void ApplyThemeColor()
        {
            Color accent = ThemePalette.GetAccent(_config.ThemeColor);
            if (_titleLbl != null) _titleLbl.ForeColor = accent;
            if (_tileBtn != null) _tileBtn.BackColor = accent;
            if (_preview != null)
            {
                _preview.AccentColor = accent;
                _preview.Invalidate();
            }
            foreach (var c in _modeCards)
            {
                c.AccentColor = accent;
                c.Invalidate();
            }
        }

        private CornerPreference ParseCornerStyle(string name)
        {
            CornerPreference parsed;
            if (Enum.TryParse(name, true, out parsed)) return parsed;
            return CornerPreference.SmallRounded;
        }

        private void SyncVisualEffects()
        {
            SyncVisualEffects(false);
        }

        private void SyncVisualEffects(bool force)
        {
            if (_glowOverlay == null) return;

            IntPtr fg = Native.GetForegroundWindow();
            var windows = GetManageableWindows();
            var activeSet = new HashSet<IntPtr>(windows.Select(w => w.Handle));
            Color accent = ThemePalette.GetAccent(_config.ThemeColor);
            CornerPreference corner = ParseCornerStyle(_config.CornerStyle);
            byte dimAlpha = _config.DimUnfocused
                ? (byte)Math.Max(153, Math.Min(255, (int)Math.Round(_config.UnfocusedOpacity * 2.55)))
                : (byte)255;

            bool fgChanged = fg != _lastForeground;
            _lastForeground = fg;

            // Clean up handles for closed windows.
            foreach (var stale in _styledWindows.Where(h => !Native.IsWindow(h)).ToList())
            {
                _styledWindows.Remove(stale);
            }

            foreach (var w in windows)
            {
                bool isFocused = (w.Handle == fg);
                bool isFloating = _floatingWindows.Contains(w.Handle);
                if (force || fgChanged || !_styledWindows.Contains(w.Handle))
                {
                    if (_config.FocusedBorderEnabled && !isFloating)
                    {
                        Native.ApplyBorderColor(w.Handle, isFocused ? (Color?)accent : ThemePalette.InactiveBorder);
                    }
                    else
                    {
                        Native.ApplyBorderColor(w.Handle, null);
                    }
                    Native.ApplyCornerPreference(w.Handle, corner);
                    Native.ApplyWindowOpacity(w.Handle, (isFocused || isFloating) ? (byte)255 : dimAlpha);
                    _styledWindows.Add(w.Handle);
                }
            }

            // Update glowing border overlay around the focused manageable non-floating window.
            if (_config.FocusedBorderEnabled && activeSet.Contains(fg) && !_floatingWindows.Contains(fg) && !Native.IsIconic(fg) && !Native.IsZoomed(fg))
            {
                Rectangle r = Native.GetVisualRect(fg);
                var screen = Native.GetMonitorBounds(fg);
                bool isTrueFullscreen = r.Width >= screen.Width && r.Height >= screen.Height;
                if (!isTrueFullscreen && r.Width > 80 && r.Height > 60)
                {
                    _glowOverlay.UpdateOverlay(r, accent, corner, fg);
                }
                else
                {
                    _glowOverlay.HideOverlay();
                }
            }
            else
            {
                _glowOverlay.HideOverlay();
            }
        }

        private void ResetAllVisualEffects()
        {
            if (_glowOverlay != null) _glowOverlay.HideOverlay();
            var handles = _styledWindows.ToList();
            foreach (var w in GetManageableWindows())
            {
                if (!handles.Contains(w.Handle)) handles.Add(w.Handle);
            }
            foreach (var h in handles)
            {
                if (Native.IsWindow(h))
                {
                    Native.ApplyBorderColor(h, null);
                    Native.ApplyCornerPreference(h, CornerPreference.Default);
                    Native.ApplyWindowOpacity(h, 255);
                }
            }
            _styledWindows.Clear();
        }

        private void SelectMode(TilingMode mode, bool relayoutIfAuto)
        {
            _config.TilingMode = TilingEngine.GetModeId(mode);
            foreach (var c in _modeCards)
            {
                c.Selected = c.Info.Mode == mode;
                c.Invalidate();
            }
            _preview.Mode = mode;
            _preview.TriggerLayout(false);
            SaveConfig();
            SetStatus("Mode: " + _config.TilingMode, true);

            if (relayoutIfAuto)
            {
                TileWindowsNow(null);
            }
        }

        private AnimationStyle ParseAnimStyle(string name)
        {
            AnimationStyle parsed;
            if (Enum.TryParse(name, true, out parsed)) return parsed;
            return AnimationStyle.EaseOutCubic;
        }

        private void OpenAppRulesDialog()
        {
            if (_config.AppRules == null) _config.AppRules = new List<AppRule>();
            var running = new List<string>();
            foreach (var w in GetManageableWindows())
            {
                if (!string.IsNullOrEmpty(w.ProcessName)) running.Add(w.ProcessName);
            }
            // Also include currently running titled processes so floated/ignored apps can be picked easily.
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    if (p.MainWindowHandle != IntPtr.Zero && !string.IsNullOrEmpty(p.ProcessName))
                    {
                        running.Add(p.ProcessName);
                    }
                }
            }
            catch { }

            using (var dlg = new AppRulesDialog(_config.AppRules, running))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    SaveConfig();
                    RefreshWindowList();
                    if (_config.AutoTile) TileWindowsNow(null, true);
                    SyncVisualEffects(true);
                    SetStatus(string.Format("Saved {0} app rule(s)", _config.AppRules.Count), true);
                }
            }
        }

        private AppRule FindAppRule(string procName)
        {
            if (_config.AppRules == null || string.IsNullOrEmpty(procName)) return null;
            return _config.AppRules.FirstOrDefault(r => string.Equals(r.ProcessName, procName, StringComparison.OrdinalIgnoreCase));
        }

        private bool TryHandleDragSwap(bool leftMouseDown, List<WindowItem> current)
        {
            if (leftMouseDown && !_wasLeftDown)
            {
                _wasLeftDown = true;
                IntPtr fg = Native.GetForegroundWindow();
                var item = current.FirstOrDefault(w => w.Handle == fg);
                if (item != null && !Native.IsZoomed(fg) && !Native.IsIconic(fg))
                {
                    _dragHwnd = fg;
                    _dragStartRect = Native.GetVisualRect(fg);
                }
                else
                {
                    _dragHwnd = IntPtr.Zero;
                    _dragStartRect = Rectangle.Empty;
                }
                return false;
            }

            if (!leftMouseDown && _wasLeftDown)
            {
                _wasLeftDown = false;
                IntPtr dragged = _dragHwnd;
                Rectangle start = _dragStartRect;
                _dragHwnd = IntPtr.Zero;
                _dragStartRect = Rectangle.Empty;

                if (dragged == IntPtr.Zero || !Native.IsWindow(dragged) || Native.IsZoomed(dragged) || Native.IsIconic(dragged))
                    return false;

                Rectangle actual = Native.GetVisualRect(dragged);
                if (start.IsEmpty || actual.IsEmpty) return false;

                // Ignore edge resizes — only swap when the window was actually dragged/moved.
                bool sizeUnchanged = Math.Abs(actual.Width - start.Width) <= 18 && Math.Abs(actual.Height - start.Height) <= 18;
                int dist = Math.Abs(actual.X - start.X) + Math.Abs(actual.Y - start.Y);
                if (!sizeUnchanged || dist < 40) return false;

                Point dropPt = Cursor.Position;
                IntPtr targetHwnd = IntPtr.Zero;
                foreach (var kv in _lastTargets)
                {
                    if (kv.Key == dragged) continue;
                    if (!current.Any(w => w.Handle == kv.Key)) continue;
                    if (kv.Value.Contains(dropPt))
                    {
                        targetHwnd = kv.Key;
                        break;
                    }
                }

                if (targetHwnd != IntPtr.Zero)
                {
                    SyncWindowOrder(current);
                    int idxA = _windowOrder.IndexOf(dragged);
                    int idxB = _windowOrder.IndexOf(targetHwnd);
                    if (idxA >= 0 && idxB >= 0)
                    {
                        IntPtr tmp = _windowOrder[idxA];
                        _windowOrder[idxA] = _windowOrder[idxB];
                        _windowOrder[idxB] = tmp;
                        TileWindowsNow(null);
                        ShowOsd("Swapped Windows", "Workspace " + _activeWorkspace);
                        return true;
                    }
                }
            }
            return false;
        }

        private void WatchTimer_Tick(object sender, EventArgs e)
        {
            if (!_config.AutoTile) return;

            var current = GetManageableWindows()
                .Where(w => !_floatingWindows.Contains(w.Handle))
                .ToList();
            bool leftMouseDown = (Control.MouseButtons & MouseButtons.Left) != 0;

            if (TryHandleDragSwap(leftMouseDown, current)) return;

            var currentHandles = new HashSet<IntPtr>(current.Select(w => w.Handle));
            var newlyOpened = new HashSet<IntPtr>();
            var routedAway = new List<IntPtr>();
            bool hasZoomedOrDrifted = false;
            long now = _clock.ElapsedMilliseconds;

            foreach (var w in current)
            {
                if (!_knownWindows.Contains(w.Handle))
                {
                    var rule = FindAppRule(w.ProcessName);
                    if (rule != null && string.Equals(rule.Action, "Workspace", StringComparison.OrdinalIgnoreCase))
                    {
                        int targetWs = Math.Max(1, Math.Min(9, rule.Workspace));
                        _windowWorkspaces[w.Handle] = targetWs;
                        if (targetWs != _activeWorkspace)
                        {
                            Native.ShowWindow(w.Handle, Native.SW_HIDE);
                            routedAway.Add(w.Handle);
                            ShowOsd(w.ProcessName + " → WS " + targetWs, "Pinned by App Rule");
                            continue;
                        }
                    }

                    newlyOpened.Add(w.Handle);
                    _enforceUntil[w.Handle] = now + 2200;
                    _enforceRetries[w.Handle] = 0;
                    if (!_windowWorkspaces.ContainsKey(w.Handle))
                    {
                        _windowWorkspaces[w.Handle] = _activeWorkspace;
                    }
                }
                else if (!leftMouseDown && _animations.Count == 0)
                {
                    long until;
                    int retries = 0;
                    _enforceRetries.TryGetValue(w.Handle, out retries);
                    if (retries < 2 && _enforceUntil.TryGetValue(w.Handle, out until) && now <= until)
                    {
                        if (Native.IsZoomed(w.Handle))
                        {
                            // Only unmaximize windows that maximize themselves right after launch.
                            hasZoomedOrDrifted = true;
                            _enforceRetries[w.Handle] = retries + 1;
                        }
                        else if (_lastTargets.ContainsKey(w.Handle))
                        {
                            Rectangle expected = _lastTargets[w.Handle];
                            Rectangle actual = Native.GetVisualRect(w.Handle);
                            if (Math.Abs(actual.X - expected.X) > 24 ||
                                Math.Abs(actual.Y - expected.Y) > 24 ||
                                Math.Abs(actual.Width - expected.Width) > 24 ||
                                Math.Abs(actual.Height - expected.Height) > 24)
                            {
                                hasZoomedOrDrifted = true;
                                _enforceRetries[w.Handle] = retries + 1;
                            }
                        }
                    }
                }
            }

            if (routedAway.Count > 0)
            {
                foreach (var h in routedAway)
                {
                    currentHandles.Remove(h);
                    current.RemoveAll(w => w.Handle == h);
                }
                PersistHiddenWindows();
            }

            foreach (var stale in _enforceUntil.Keys.Where(k => !currentHandles.Contains(k)).ToList())
            {
                _enforceUntil.Remove(stale);
                _enforceRetries.Remove(stale);
                _lastTargets.Remove(stale);
            }

            bool countChanged = currentHandles.Count != _knownWindows.Count || newlyOpened.Count > 0;
            _knownWindows.Clear();
            foreach (var h in currentHandles) _knownWindows.Add(h);

            if ((countChanged || hasZoomedOrDrifted) && current.Count > 0)
            {
                if (Visible) RefreshWindowList();
                TileWindowsNow(newlyOpened.Count > 0 ? newlyOpened : null, true);
            }
        }

        private void SetHighResTimer(bool enable)
        {
            if (enable == _highResTimerActive) return;
            _highResTimerActive = enable;
            try
            {
                if (enable) Native.timeBeginPeriod(1);
                else Native.timeEndPeriod(1);
            }
            catch { }
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            if (_animations.Count == 0)
            {
                SetHighResTimer(false);
                return;
            }

            double nowMs = _clock.Elapsed.TotalMilliseconds;
            IntPtr fg = Native.GetForegroundWindow();
            bool fgMoved = false;
            Rectangle fgTarget = Rectangle.Empty;

            // Collect intermediate moves to apply atomically in one composite frame.
            var midMoves = new List<KeyValuePair<IntPtr, Rectangle>>(_animations.Count);
            var finalMoves = new List<ActiveAnimation>();

            for (int i = _animations.Count - 1; i >= 0; i--)
            {
                var anim = _animations[i];
                if (!Native.IsWindow(anim.Handle))
                {
                    _animations.RemoveAt(i);
                    continue;
                }

                if (nowMs < anim.StartTickMs) continue;

                double t = (nowMs - anim.StartTickMs) / Math.Max(40.0, anim.DurationMs);
                if (t >= 1.0)
                {
                    finalMoves.Add(anim);
                    if (anim.Handle == fg)
                    {
                        fgMoved = true;
                        fgTarget = anim.TargetRect;
                    }
                    _animations.RemoveAt(i);
                }
                else
                {
                    double eVal = TilingEngine.Ease(anim.Style, t);
                    int x = (int)Math.Round(anim.StartRect.X + (anim.TargetRect.X - anim.StartRect.X) * eVal);
                    int y = (int)Math.Round(anim.StartRect.Y + (anim.TargetRect.Y - anim.StartRect.Y) * eVal);
                    int w = (int)Math.Round(anim.StartRect.Width + (anim.TargetRect.Width - anim.StartRect.Width) * eVal);
                    int h = (int)Math.Round(anim.StartRect.Height + (anim.TargetRect.Height - anim.StartRect.Height) * eVal);
                    var nextVisual = new Rectangle(x, y, Math.Max(120, w), Math.Max(80, h));

                    if (nextVisual == anim.LastAppliedRect) continue;
                    anim.LastAppliedRect = nextVisual;

                    midMoves.Add(new KeyValuePair<IntPtr, Rectangle>(
                        anim.Handle,
                        Native.ComputeAdjustedFrame(nextVisual, anim.BorderDelta)
                    ));
                    if (anim.Handle == fg)
                    {
                        fgMoved = true;
                        fgTarget = nextVisual;
                    }
                }
            }

            // Apply all mid-frame moves in a single atomic DeferWindowPos pass (NO SWP_FRAMECHANGED!).
            if (midMoves.Count > 0)
            {
                const uint midFlags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_NOCOPYBITS | Native.SWP_DEFERERASE;
                IntPtr hdwp = Native.BeginDeferWindowPos(midMoves.Count);
                if (hdwp != IntPtr.Zero)
                {
                    foreach (var mv in midMoves)
                    {
                        if (hdwp == IntPtr.Zero) break;
                        hdwp = Native.DeferWindowPos(hdwp, mv.Key, IntPtr.Zero, mv.Value.X, mv.Value.Y, mv.Value.Width, mv.Value.Height, midFlags);
                    }
                    if (hdwp != IntPtr.Zero) Native.EndDeferWindowPos(hdwp);
                }
                else
                {
                    foreach (var mv in midMoves)
                    {
                        Native.SetWindowPos(mv.Key, IntPtr.Zero, mv.Value.X, mv.Value.Y, mv.Value.Width, mv.Value.Height, midFlags);
                    }
                }
            }

            // Final settle frame applies exact target bounds with SWP_FRAMECHANGED once,
            // and clamps windows that enforce a minimum size so they never clip off-screen.
            if (finalMoves.Count > 0)
            {
                const uint endFlags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_FRAMECHANGED;
                foreach (var anim in finalMoves)
                {
                    Rectangle adj = Native.ComputeAdjustedFrame(anim.TargetRect, anim.BorderDelta);
                    Native.SetWindowPos(anim.Handle, IntPtr.Zero, adj.X, adj.Y, adj.Width, adj.Height, endFlags);
                    if (!anim.MonitorArea.IsEmpty)
                    {
                        ClampWindowInsideArea(anim.Handle, anim.MonitorArea);
                    }
                    if (anim.Handle == fg)
                    {
                        fgMoved = true;
                        fgTarget = Native.GetVisualRect(anim.Handle);
                    }
                }
            }

            // Keep the focused glow border locked onto the moving window without 50ms lag.
            if (fgMoved && _config.FocusedBorderEnabled && _glowOverlay != null && !Native.IsZoomed(fg) && !Native.IsIconic(fg))
            {
                _glowOverlay.UpdateOverlay(fgTarget, ThemePalette.GetAccent(_config.ThemeColor), ParseCornerStyle(_config.CornerStyle), fg);
            }

            if (_animations.Count == 0)
            {
                SetHighResTimer(false);
            }
        }

        private void ClampWindowInsideArea(IntPtr hWnd, Rectangle area)
        {
            if (Native.IsZoomed(hWnd) || Native.IsIconic(hWnd)) return;
            Rectangle actual = Native.GetVisualRect(hWnd);
            if (actual.IsEmpty) return;

            int newX = actual.X;
            int newY = actual.Y;
            if (actual.Right > area.Right) newX = Math.Max(area.X, area.Right - actual.Width);
            if (actual.Bottom > area.Bottom) newY = Math.Max(area.Y, area.Bottom - actual.Height);
            if (newX < area.X) newX = area.X;
            if (newY < area.Y) newY = area.Y;

            if (newX != actual.X || newY != actual.Y)
            {
                Rectangle delta = Native.GetBorderDelta(hWnd);
                Rectangle shifted = new Rectangle(newX, newY, actual.Width, actual.Height);
                Rectangle adj = Native.ComputeAdjustedFrame(shifted, delta);
                Native.SetWindowPos(hWnd, IntPtr.Zero, adj.X, adj.Y, adj.Width, adj.Height,
                    Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                _lastTargets[hWnd] = shifted;
            }
            else if (_lastTargets.ContainsKey(hWnd))
            {
                // Sync actual clamped size so WatchTimer_Tick doesn't thrash-retile apps with hard MINTRACKSIZE.
                Rectangle expected = _lastTargets[hWnd];
                if (actual.Width > expected.Width + 16 || actual.Height > expected.Height + 16)
                {
                    _lastTargets[hWnd] = actual;
                }
            }
        }

        private void RaiseStackedWindow(TilingMode mode, List<WindowItem> groupWins)
        {
            if (groupWins.Count < 2) return;
            if (mode != TilingMode.Monocle && mode != TilingMode.Deck) return;

            IntPtr fg = Native.GetForegroundWindow();
            IntPtr toRaise = IntPtr.Zero;
            if (mode == TilingMode.Monocle)
            {
                toRaise = groupWins.Any(w => w.Handle == fg) ? fg : groupWins[0].Handle;
            }
            else if (mode == TilingMode.Deck)
            {
                var deck = groupWins.Skip(1).ToList();
                if (deck.Count == 0) return;
                toRaise = deck.Any(w => w.Handle == fg) ? fg : deck[0].Handle;
            }

            if (toRaise != IntPtr.Zero && Native.IsWindow(toRaise))
            {
                Native.SetWindowPos(toRaise, Native.HWND_TOP, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            }
        }

        private void TileWindowsNow(HashSet<IntPtr> newlyOpened)
        {
            TileWindowsNow(newlyOpened, false);
        }

        private void TileWindowsNow(HashSet<IntPtr> newlyOpened, bool respectUserFullscreen)
        {
            var windows = GetManageableWindows()
                .Where(w => !_floatingWindows.Contains(w.Handle))
                .ToList();
            SyncWindowOrder(windows);
            windows.Sort((a, b) => _windowOrder.IndexOf(a.Handle).CompareTo(_windowOrder.IndexOf(b.Handle)));
            if (Visible) RefreshWindowList();
            long now = _clock.ElapsedMilliseconds;

            if (respectUserFullscreen)
            {
                windows = windows.Where(w =>
                {
                    long until;
                    bool inLaunchGrace = (newlyOpened != null && newlyOpened.Contains(w.Handle))
                        || (_enforceUntil.TryGetValue(w.Handle, out until) && now <= until);
                    if (inLaunchGrace) return true;

                    if (Native.IsZoomed(w.Handle)) return false;
                    Rectangle r = Native.GetVisualRect(w.Handle);
                    var screen = Native.GetMonitorBounds(w.Handle);
                    bool isTrueFullscreen = r.Width >= screen.Width && r.Height >= screen.Height;
                    return !isTrueFullscreen;
                }).ToList();
            }

            if (windows.Count == 0)
            {
                SetStatus("No windows to tile", false);
                return;
            }

            var mode = TilingEngine.ParseMode(_config.TilingMode);
            var style = ParseAnimStyle(_config.AnimationStyle);
            _animations.Clear();
            _lastTargets.Clear();

            // Multi-monitor tiling: arrange each monitor's windows independently inside its exact physical work area.
            var byMonitor = windows.GroupBy(w => Native.GetMonitorKey(w.Handle));
            int globalIndex = 0;
            bool anyAutoFitted = false;

            foreach (var group in byMonitor)
            {
                var groupWins = group.ToList();
                Rectangle work = Native.GetMonitorWorkArea(groupWins[0].Handle);
                int topBarHeight = DetectTopBarHeight(work);
                int topStart = topBarHeight > 0
                    ? Math.Max(work.Y + _config.OuterGap, work.Y + topBarHeight + Math.Max(6, _config.OuterGap / 2))
                    : work.Y + _config.OuterGap;
                Rectangle area = new Rectangle(
                    work.X + _config.OuterGap,
                    topStart,
                    Math.Max(200, work.Width - _config.OuterGap * 2),
                    Math.Max(150, work.Bottom - topStart - _config.OuterGap)
                );

                bool groupAutoFitted;
                var targets = TilingEngine.ComputeRects(mode, area, _config.InnerGap, _config.InnerGap, groupWins.Count, _config.MasterRatio, true, out groupAutoFitted);
                if (groupAutoFitted) anyAutoFitted = true;
                for (int i = 0; i < groupWins.Count; i++)
                {
                    var w = groupWins[i];
                    Rectangle target = targets[i];
                    _lastTargets[w.Handle] = target;

                    if (!_savedRects.ContainsKey(w.Handle))
                    {
                        _savedRects[w.Handle] = w.OriginalRect;
                    }
                    if (!_savedPlacements.ContainsKey(w.Handle))
                    {
                        var wp = new Native.WINDOWPLACEMENT();
                        wp.length = Marshal.SizeOf(typeof(Native.WINDOWPLACEMENT));
                        if (Native.GetWindowPlacement(w.Handle, ref wp))
                        {
                            _savedPlacements[w.Handle] = wp;
                        }
                    }

                    bool isNew = newlyOpened != null && newlyOpened.Contains(w.Handle);
                    bool wasZoomed = Native.IsZoomed(w.Handle);
                    if (wasZoomed)
                    {
                        Rectangle initialHint = (_config.AnimateWindows && isNew)
                            ? BuildNewWindowStartRect(target, style)
                            : target;
                        Native.EnsureUnmaximized(w.Handle, initialHint);
                    }

                    if (_config.AnimateWindows)
                    {
                        Rectangle borderDelta = Native.GetBorderDelta(w.Handle);
                        Rectangle start = isNew ? BuildNewWindowStartRect(target, style) : Native.GetVisualRect(w.Handle);
                        if (isNew)
                        {
                            Rectangle adjStart = Native.ComputeAdjustedFrame(start, borderDelta);
                            Native.SetWindowPos(w.Handle, IntPtr.Zero, adjStart.X, adjStart.Y, adjStart.Width, adjStart.Height,
                                Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
                        }
                        _animations.Add(new ActiveAnimation
                        {
                            Handle = w.Handle,
                            StartRect = start,
                            TargetRect = target,
                            MonitorArea = area,
                            BorderDelta = borderDelta,
                            LastAppliedRect = start,
                            StartTickMs = _clock.Elapsed.TotalMilliseconds + (globalIndex * Math.Max(0, _config.AnimationStaggerMs)),
                            DurationMs = _config.AnimationDurationMs,
                            Style = style,
                            IsNewWindow = isNew
                        });
                    }
                    else
                    {
                        Native.SetVisualRect(w.Handle, target);
                        ClampWindowInsideArea(w.Handle, area);
                    }
                    globalIndex++;
                }

                RaiseStackedWindow(mode, groupWins);
            }

            if (_animations.Count > 0)
            {
                SetHighResTimer(true);
            }

            SetStatus(
                string.Format(
                    anyAutoFitted ? "Tiled {0} window(s) — {1} (auto-fit)" : "Tiled {0} window(s) — {1}",
                    windows.Count,
                    _config.TilingMode
                ),
                true
            );
        }

        private Rectangle BuildNewWindowStartRect(Rectangle target, AnimationStyle style)
        {
            switch (style)
            {
                case AnimationStyle.SlideUp:
                    return new Rectangle(target.X, target.Y + 90, target.Width, target.Height);
                case AnimationStyle.SpringPop:
                case AnimationStyle.ZoomFromCenter:
                    int cx = target.X + target.Width / 2;
                    int cy = target.Y + target.Height / 2;
                    int sw = Math.Max(140, (int)(target.Width * 0.45));
                    int sh = Math.Max(90, (int)(target.Height * 0.45));
                    return new Rectangle(cx - sw / 2, cy - sh / 2, sw, sh);
                default:
                    return new Rectangle(target.X + 40, target.Y + 40, Math.Max(160, target.Width - 80), Math.Max(100, target.Height - 80));
            }
        }

        private void RestoreWindows()
        {
            _animations.Clear();
            SetHighResTimer(false);
            ShowAllWorkspaceWindows();
            _floatingWindows.Clear();
            ResetAllVisualEffects();
            int restored = 0;
            var allHandles = _savedPlacements.Keys.Union(_savedRects.Keys).ToList();
            foreach (var hWnd in allHandles)
            {
                if (!Native.IsWindow(hWnd)) continue;
                Native.WINDOWPLACEMENT wp;
                if (_savedPlacements.TryGetValue(hWnd, out wp))
                {
                    Native.SetWindowPlacement(hWnd, ref wp);
                    restored++;
                }
                else if (_savedRects.ContainsKey(hWnd))
                {
                    Native.SetVisualRect(hWnd, _savedRects[hWnd]);
                    restored++;
                }
            }
            _savedPlacements.Clear();
            _savedRects.Clear();
            SetStatus(string.Format("Restored {0} window(s)", restored), true);
        }

        private void RefreshWindowList()
        {
            var windows = GetManageableWindows();
            _windowList.BeginUpdate();
            _windowList.Items.Clear();
            foreach (var w in windows) _windowList.Items.Add(w);
            _windowList.EndUpdate();
        }

        private static readonly HashSet<string> SystemIgnoredProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "yasb", "zebar", "rainmeter", "SearchHost", "SearchApp",
            "StartMenuExperienceHost", "ShellExperienceHost",
            "ScreenClippingHost", "LockApp", "TextInputHost", "PowerToys.Peek.UI"
        };

        private int DetectTopBarHeight(Rectangle work)
        {
            int maxTopBar = 0;
            uint selfPid = (uint)Process.GetCurrentProcess().Id;

            Native.EnumWindows((hWnd, lParam) =>
            {
                if (!Native.IsWindowVisible(hWnd) || Native.IsCloaked(hWnd)) return true;
                uint pid;
                Native.GetWindowThreadProcessId(hWnd, out pid);
                if (pid == selfPid) return true;

                Rectangle r = Native.GetVisualRect(hWnd);
                if (r.Width < (int)(work.Width * 0.65)) return true;
                if (r.Height < 18 || r.Height > 72) return true;
                if (r.Top > work.Top + 6 || r.Bottom <= work.Top) return true;

                var clsSb = new StringBuilder(64);
                Native.GetClassName(hWnd, clsSb, clsSb.Capacity);
                string cls = clsSb.ToString();
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return true;

                int barBottom = r.Bottom - work.Top;
                if (barBottom > maxTopBar) maxTopBar = barBottom;
                return true;
            }, IntPtr.Zero);

            return maxTopBar;
        }

        private List<WindowItem> GetManageableWindows()
        {
            var list = new List<WindowItem>();
            uint selfPid = (uint)Process.GetCurrentProcess().Id;
            IntPtr selfHandle = Handle;
            var screenBounds = Screen.PrimaryScreen.Bounds;

            Native.EnumWindows((hWnd, lParam) =>
            {
                if (!Native.IsWindowVisible(hWnd) || Native.IsIconic(hWnd)) return true;
                if (Native.IsCloaked(hWnd)) return true;
                if (Native.GetWindow(hWnd, Native.GW_OWNER) != IntPtr.Zero) return true;

                int exStyle = Native.GetWindowLong(hWnd, Native.GWL_EXSTYLE);
                if ((exStyle & Native.WS_EX_TOOLWINDOW) != 0) return true;
                if ((exStyle & Native.WS_EX_NOACTIVATE) != 0) return true;

                int style = Native.GetWindowLong(hWnd, Native.GWL_STYLE);
                if ((style & Native.WS_THICKFRAME) == 0) return true;
                // Skip non-maximizable dialogs, profile pickers, splash windows, and utility popups.
                if ((style & Native.WS_MAXIMIZEBOX) == 0) return true;

                int titleLen = Native.GetWindowTextLength(hWnd);
                if (titleLen <= 0) return true;

                var clsSb = new StringBuilder(128);
                Native.GetClassName(hWnd, clsSb, clsSb.Capacity);
                string cls = clsSb.ToString();
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Windows.UI.Core.CoreWindow" || cls == "#32770")
                    return true;

                uint pid;
                Native.GetWindowThreadProcessId(hWnd, out pid);
                if (pid == selfPid && !_config.IncludeSelf) return true;
                if (hWnd == selfHandle && !_config.IncludeSelf) return true;

                Rectangle rect = Native.GetVisualRect(hWnd);
                if (rect.Width < 160 || rect.Height < 100) return true;
                if (!Screen.AllScreens.Any(s => s.Bounds.IntersectsWith(rect))) return true;

                string procName = "app";
                try { procName = Process.GetProcessById((int)pid).ProcessName; } catch { }
                if (SystemIgnoredProcesses.Contains(procName)) return true;
                if (_config.ExcludedProcesses != null && _config.ExcludedProcesses.Contains(procName, StringComparer.OrdinalIgnoreCase))
                    return true;
                var appRule = FindAppRule(procName);
                if (appRule != null && (string.Equals(appRule.Action, "Ignore", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(appRule.Action, "Float", StringComparison.OrdinalIgnoreCase)))
                    return true;

                var titleSb = new StringBuilder(titleLen + 2);
                Native.GetWindowText(hWnd, titleSb, titleSb.Capacity);
                string title = titleSb.ToString();

                // Auto-float browser profile pickers (Chrome, Brave, Edge) so they never overflow/overlap.
                if (title.StartsWith("Who's using ", StringComparison.OrdinalIgnoreCase)) return true;

                list.Add(new WindowItem
                {
                    Handle = hWnd,
                    Title = title,
                    ProcessName = procName,
                    ClassName = cls,
                    OriginalRect = rect
                });
                return true;
            }, IntPtr.Zero);

            return list;
        }

        private void PromptAndUninstall()
        {
            var choice = MessageBox.Show(
                "Uninstall RixorTill from your computer?\n\nThis will stop RixorTill, restore window styles, remove startup entry, Desktop/Start Menu shortcuts, and delete the installed folder.",
                "Uninstall RixorTill",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );
            if (choice != DialogResult.Yes) return;

            _forceExit = true;
            ShowAllWorkspaceWindows();
            ResetAllVisualEffects();
            Program.PerformUninstall();
            _tray.Visible = false;
            Close();
        }

        private void SetStatus(string text, bool ok)
        {
            _statusLbl.Text = text;
            _statusLbl.ForeColor = ok ? Color.FromArgb(52, 211, 153) : Color.FromArgb(251, 191, 36);
        }

        private AppConfig LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    string raw = File.ReadAllText(_configPath);
                    var cfg = _json.Deserialize<AppConfig>(raw);
                    if (cfg != null)
                    {
                        if (cfg.ConfigVersion < 2)
                        {
                            cfg.AutoTile = true;
                            cfg.ConfigVersion = 2;
                        }
                        if (cfg.ConfigVersion < 3)
                        {
                            cfg.FocusedBorderEnabled = true;
                            if (string.IsNullOrEmpty(cfg.ThemeColor)) cfg.ThemeColor = "Cyan";
                            if (string.IsNullOrEmpty(cfg.CornerStyle)) cfg.CornerStyle = "SmallRounded";
                            cfg.DimUnfocused = true;
                            cfg.UnfocusedOpacity = 90;
                            cfg.AnimationStaggerMs = 24;
                            cfg.AnimationDurationMs = 320;
                            cfg.AnimationStyle = "SmoothSpring";
                            cfg.ConfigVersion = 3;
                        }
                        if (cfg.ConfigVersion < 4)
                        {
                            cfg.AnimationDurationMs = 190;
                            cfg.AnimationStaggerMs = 10;
                            cfg.AnimationStyle = "SmoothSpring";
                            cfg.ConfigVersion = 4;
                        }
                        if (cfg.ConfigVersion < 5)
                        {
                            cfg.DimUnfocused = false;
                            cfg.UnfocusedOpacity = 96;
                            cfg.ConfigVersion = 5;
                        }
                        if (cfg.ConfigVersion < 6)
                        {
                            if (cfg.AppRules == null) cfg.AppRules = new List<AppRule>();
                            cfg.ConfigVersion = 6;
                        }
                        if (cfg.AppRules == null) cfg.AppRules = new List<AppRule>();
                        return cfg;
                    }
                }
            }
            catch { }
            return new AppConfig();
        }

        private void SaveConfig()
        {
            try
            {
                string dir = Path.GetDirectoryName(_configPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_configPath, _json.Serialize(_config));
            }
            catch { }
        }
    }

    internal static class Program
    {
        public static void PerformUninstall()
        {
            string installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RixorTill");
            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "RixorTill.lnk");
            string startMenuLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "RixorTill.lnk");
            string configDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".rixortill");

            int selfPid = Process.GetCurrentProcess().Id;
            foreach (var proc in Process.GetProcessesByName("RixorTill"))
            {
                if (proc.Id == selfPid) continue;
                try
                {
                    proc.Kill();
                    proc.WaitForExit(2000);
                }
                catch { }
            }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key != null) key.DeleteValue("RixorTill", false);
                }
            }
            catch { }

            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RixorTill", false);
            }
            catch { }

            try { if (File.Exists(desktopLnk)) File.Delete(desktopLnk); } catch { }
            try { if (File.Exists(startMenuLnk)) File.Delete(startMenuLnk); } catch { }
            try { if (Directory.Exists(configDir)) Directory.Delete(configDir, true); } catch { }

            // Delete the installed binary directory after this process exits.
            try
            {
                if (Directory.Exists(installDir))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "cmd.exe",
                        Arguments = string.Format("/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{0}\"", installDir),
                        WindowStyle = ProcessWindowStyle.Hidden,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
            }
            catch { }
        }

        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Any(a => string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)))
            {
                var res = MessageBox.Show(
                    "Uninstall RixorTill from your computer?",
                    "Uninstall RixorTill",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning
                );
                if (res == DialogResult.Yes)
                {
                    PerformUninstall();
                }
                return;
            }

            bool startHidden = args != null && args.Any(a =>
                string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));

            bool createdNew;
            using (var mutex = new Mutex(true, @"Local\RixorTillSingleInstance", out createdNew))
            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\RixorTillShowWindow"))
            {
                if (!createdNew)
                {
                    if (!startHidden)
                    {
                        showEvent.Set();
                    }
                    return;
                }

                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(startHidden, showEvent));
            }
        }
    }
}
