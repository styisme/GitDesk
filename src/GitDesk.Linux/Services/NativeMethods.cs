using System.Runtime.InteropServices;

namespace GitDesk.Windows.Services;

/// <summary>
/// 只保留后台常驻用到的两个 User32 调用：
/// 1. 单实例：第二个进程广播自定义消息，让已经隐藏到托盘的窗口自己出来；
/// 2. 广播消息不需要枚举窗口，避免依赖进程/窗口标题。
/// </summary>
internal static class NativeMethods
{
    private const uint WmUser = 0x0400;
    private static readonly uint ShowWindowMessageId = RegisterWindowMessage(
        "GitDesk.ShowWindow.{154A3E54-7AB9-4886-9E2C-44342F4D831C");

    public static readonly uint ShowWindowMessage = ShowWindowMessageId;

    public static readonly IntPtr HwndBroadcast = new(0xffff);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessage(string message);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    /// <summary>通知已有实例显示窗口；失败时由调用方决定是否忽略。</summary>
    public static void RequestExistingInstanceShow() =>
        PostMessage(HwndBroadcast, ShowWindowMessage, IntPtr.Zero, IntPtr.Zero);
}
