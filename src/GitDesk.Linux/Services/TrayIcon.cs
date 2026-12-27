using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;

namespace GitDesk.Windows.Services;

/// <summary>
/// 系统托盘图标。直接用 Shell_NotifyIcon，不引入 WinForms，避免和 WPF 的控件类型冲突。
/// 托盘消息挂在主窗口的 HWND 上：窗口隐藏后句柄仍然存在，消息不会丢。
/// </summary>
public sealed class TrayIcon : IDisposable
{
    /// <summary>WM_APP + 1，主窗口的 WndProc 会转交给 HandleMessage。</summary>
    public const int MessageId = 0x8000 + 1;

    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NiifInfo = 0x00000001;
    private const int WmLButtonUp = 0x0202;
    private const int WmLButtonDblClk = 0x0203;
    private const int WmRButtonUp = 0x0205;
    private const int WmContextMenu = 0x007B;

    private readonly IntPtr _owner;
    private readonly IntPtr _icon;
    private readonly bool _ownsIcon;
    private readonly ContextMenu _menu;
    private readonly MenuItem _showItem;
    private readonly MenuItem _exitItem;
    private NotifyIconData _data;
    private bool _tipShown;
    private bool _disposed;

    public event EventHandler? ShowRequested;
    public event EventHandler? ExitRequested;

    public TrayIcon(Window owner)
    {
        _owner = new WindowInteropHelper(owner).Handle;
        if (_owner == IntPtr.Zero) throw new InvalidOperationException("主窗口句柄尚未创建");

        _icon = LoadAppIcon(out _ownsIcon);
        _showItem = new MenuItem { Header = Loc.T("Tray_Show") };
        _exitItem = new MenuItem { Header = Loc.T("Tray_Exit") };
        _showItem.Click += (_, _) => ShowRequested?.Invoke(this, EventArgs.Empty);
        _exitItem.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        _menu = new ContextMenu { Placement = PlacementMode.MousePoint };
        _menu.Items.Add(_showItem);
        _menu.Items.Add(new Separator());
        _menu.Items.Add(_exitItem);

        _data = new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _owner,
            uID = 1,
            uFlags = NifMessage | NifIcon | NifTip,
            uCallbackMessage = MessageId,
            hIcon = _icon,
            szTip = "GitDesk",
            szInfo = string.Empty,
            szInfoTitle = string.Empty
        };

        if (!Shell_NotifyIcon(NimAdd, ref _data))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法创建系统托盘图标");
    }

    /// <summary>处理主窗口 HWND 收到的托盘回调消息。</summary>
    public void HandleMessage(IntPtr lParam)
    {
        if (_disposed) return;
        var code = lParam.ToInt32() & 0xFFFF;
        switch (code)
        {
            case WmLButtonUp:
            case WmLButtonDblClk:
                ShowRequested?.Invoke(this, EventArgs.Empty);
                break;
            case WmRButtonUp:
            case WmContextMenu:
                if (!_menu.IsOpen) _menu.IsOpen = true;
                break;
        }
    }

    /// <summary>第一次隐藏到后台时给一次系统通知，之后不再打扰。</summary>
    public void ShowBackgroundTip()
    {
        if (_tipShown || _disposed) return;
        _tipShown = true;
        _data.uFlags = NifInfo;
        _data.szInfoTitle = Loc.T("Tray_TipTitle");
        _data.szInfo = Loc.T("Tray_TipText");
        _data.dwInfoFlags = NiifInfo;
        _data.uTimeoutOrVersion = 4000;
        Shell_NotifyIcon(NimModify, ref _data);
    }

    public void RefreshLanguage()
    {
        if (_disposed) return;
        _showItem.Header = Loc.T("Tray_Show");
        _exitItem.Header = Loc.T("Tray_Exit");
    }

    private static IntPtr LoadAppIcon(out bool ownsIcon)
    {
        ownsIcon = false;
        var path = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            try
            {
                var count = ExtractIconEx(path, 0, out var large, out _, 1);
                if (count > 0 && large != IntPtr.Zero)
                {
                    ownsIcon = true;
                    return large;
                }
            }
            catch
            {
                // 退回系统默认图标
            }
        }
        return LoadIcon(IntPtr.Zero, new IntPtr(32512));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _menu.IsOpen = false;
        Shell_NotifyIcon(NimDelete, ref _data);
        if (_ownsIcon && _icon != IntPtr.Zero) DestroyIcon(_icon);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex,
        out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);
}
