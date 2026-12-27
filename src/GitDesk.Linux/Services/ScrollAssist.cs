using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace GitDesk.Windows.Services;

/// <summary>
/// Windows 设置风格的触控板滚动：
/// 1. 把一格滚轮换算成像素并做短时缓动，避免逐行跳；
/// 2. 指针在列表上时先把列表滚到底，再继续滚外层页面，避免滚动被列表截住；
/// 3. 支持 Shift+滚轮横向滚动，以及精密触控板的 WM_MOUSEHWHEEL 横向手势；
/// 4. 系统关闭“显示动画”时直接按像素滚动，不做缓动。
/// </summary>
public static class ScrollAssist
{
    private const double PixelsPerNotch = 56;
    private const double Ease = 0.28;
    private const int WM_MOUSEHWHEEL = 0x020E;
    private static bool _registered;
    private static readonly ConditionalWeakTable<ScrollViewer, ScrollState> States = new();
    private static readonly ConditionalWeakTable<Window, HwndSource> HookedWindows = new();

    public static void Register()
    {
        if (_registered) return;
        _registered = true;

        // 窗口级预览：在列表自己的 ScrollViewer 之前决定滚谁，才能做“到底后滚外层”。
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnPreviewMouseWheel));
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnWindowLoaded));
    }

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled) return;
        // Ctrl/Alt 组合留给缩放或系统快捷操作，不抢。
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return;

        var viewer = FindViewer(Mouse.DirectlyOver as DependencyObject);
        if (viewer is null) return;

        var horizontal = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        var handled = horizontal
            ? ScrollHorizontal(viewer, -e.Delta)
            : ScrollVertical(viewer, e.Delta);
        if (handled) e.Handled = true;
    }

    private static ScrollViewer? FindViewer(DependencyObject? current)
    {
        while (current is not null)
        {
            if (current is ScrollViewer viewer) return viewer;
            current = ParentOf(current);
        }
        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject current)
    {
        if (current is FrameworkContentElement content) return content.Parent;
        if (VisualTreeHelper.GetChildrenCount(current) > 0 || current is Visual)
            return VisualTreeHelper.GetParent(current);
        return null;
    }

    private static ScrollViewer? ParentViewer(ScrollViewer viewer)
    {
        var current = ParentOf(viewer);
        while (current is not null)
        {
            if (current is ScrollViewer parent) return parent;
            current = ParentOf(current);
        }
        return null;
    }

    private static bool ScrollVertical(ScrollViewer start, int delta)
    {
        var direction = delta > 0 ? -1 : 1;
        var viewer = start;
        while (viewer is not null)
        {
            if (CanScrollVertical(viewer, direction))
            {
                // 列表自身按项滚动时保留 WPF 默认行为，手感更接近系统列表；
                // 只有它到边界、需要接力给外层时才由这里手动滚。
                if (viewer.CanContentScroll && ReferenceEquals(viewer, start)) return false;
                if (viewer.CanContentScroll)
                    ScrollItemVertical(viewer, direction);
                else
                    Animate(viewer, 0, direction * NotchPixels(delta));
                return true;
            }
            viewer = ParentViewer(viewer);
        }
        return false;
    }

    private static bool ScrollHorizontal(ScrollViewer start, int delta)
    {
        var direction = delta > 0 ? 1 : -1;
        var viewer = start;
        while (viewer is not null)
        {
            if (CanScrollHorizontal(viewer, direction))
            {
                if (viewer.CanContentScroll)
                    viewer.ScrollToHorizontalOffset(viewer.HorizontalOffset + direction);
                else
                    Animate(viewer, direction * NotchPixels(delta), 0);
                return true;
            }
            viewer = ParentViewer(viewer);
        }
        return false;
    }

    private static bool CanScrollVertical(ScrollViewer viewer, int direction)
        => direction < 0
            ? viewer.VerticalOffset > 0.5
            : viewer.VerticalOffset < viewer.ScrollableHeight - 0.5;

    private static bool CanScrollHorizontal(ScrollViewer viewer, int direction)
        => direction < 0
            ? viewer.HorizontalOffset > 0.5
            : viewer.HorizontalOffset < viewer.ScrollableWidth - 0.5;

    private static void ScrollItemVertical(ScrollViewer viewer, int direction)
    {
        var lines = SystemParameters.WheelScrollLines;
        var step = lines == -1 ? Math.Max(1, viewer.ViewportHeight) : Math.Max(1, lines);
        viewer.ScrollToVerticalOffset(viewer.VerticalOffset + direction * step);
    }

    private static double NotchPixels(int delta)
        => Math.Abs(delta) / 120.0 * PixelsPerNotch;

    private static void Animate(ScrollViewer viewer, double dx, double dy)
    {
        if (!Anim.Enabled)
        {
            if (dx != 0) viewer.ScrollToHorizontalOffset(Clamp(viewer.HorizontalOffset + dx, viewer.ScrollableWidth));
            if (dy != 0) viewer.ScrollToVerticalOffset(Clamp(viewer.VerticalOffset + dy, viewer.ScrollableHeight));
            return;
        }

        var state = States.GetValue(viewer, target => new ScrollState(target));
        if (!state.Timer.IsEnabled)
        {
            state.TargetX = viewer.HorizontalOffset;
            state.TargetY = viewer.VerticalOffset;
        }
        state.TargetX = Clamp(state.TargetX + dx, viewer.ScrollableWidth);
        state.TargetY = Clamp(state.TargetY + dy, viewer.ScrollableHeight);
        if (!state.Timer.IsEnabled) state.Timer.Start();
    }

    private static double Clamp(double value, double max) => Math.Max(0, Math.Min(value, Math.Max(0, max)));

    private static void Tick(ScrollViewer viewer, ScrollState state)
    {
        if (!viewer.IsLoaded)
        {
            state.Timer.Stop();
            States.Remove(viewer);
            return;
        }

        var x = viewer.HorizontalOffset;
        var y = viewer.VerticalOffset;
        var dx = state.TargetX - x;
        var dy = state.TargetY - y;
        if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5)
        {
            viewer.ScrollToHorizontalOffset(state.TargetX);
            viewer.ScrollToVerticalOffset(state.TargetY);
            state.Timer.Stop();
            return;
        }

        var stepX = Math.Abs(dx) < 1 ? dx : dx * Ease;
        var stepY = Math.Abs(dy) < 1 ? dy : dy * Ease;
        viewer.ScrollToHorizontalOffset(x + stepX);
        viewer.ScrollToVerticalOffset(y + stepY);
    }

    private static void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Window window || window.IsLoaded is false) return;
        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;
            var source = HwndSource.FromHwnd(handle);
            if (source is null) return;
            source.AddHook(WindowProc);
            HookedWindows.AddOrUpdate(window, source);
            window.Closed += (_, _) =>
            {
                source.RemoveHook(WindowProc);
                HookedWindows.Remove(window);
            };
        }
        catch
        {
            // 个别宿主窗口没有 HWND 时只退化为普通纵向滚动，不影响启动。
        }
    }

    private static IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg != WM_MOUSEHWHEEL) return IntPtr.Zero;
        if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0) return IntPtr.Zero;

        var delta = (short)((long)wParam >> 16);
        if (delta == 0) return IntPtr.Zero;
        var viewer = FindViewer(Mouse.DirectlyOver as DependencyObject);
        if (viewer is not null && ScrollHorizontal(viewer, delta))
        {
            handled = true;
            return IntPtr.Zero;
        }
        return IntPtr.Zero;
    }

    private sealed class ScrollState
    {
        public readonly DispatcherTimer Timer;
        public double TargetX;
        public double TargetY;

        public ScrollState(ScrollViewer viewer)
        {
            Timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
            Timer.Tick += (_, _) => Tick(viewer, this);
        }
    }
}
