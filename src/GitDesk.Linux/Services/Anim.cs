using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GitDesk.Windows.Services;

/// <summary>
/// 轻量动效：窗口淡入、页面切换的上浮淡入、列表错峰淡入、状态文字闪入。
/// 全部遵循系统的“显示动画”开关（SystemParameters.ClientAreaAnimation），关掉动画时直接显示。
/// </summary>
public static class Anim
{
    /// <summary>离屏截图时关闭动画，避免 RenderTargetBitmap 抓到动画起始帧（整页透明）。</summary>
    public static bool Suppress { get; set; }

    public static bool Enabled => !Suppress && SystemParameters.ClientAreaAnimation;

    private static readonly Duration Fast = new(TimeSpan.FromMilliseconds(140));
    private static readonly Duration Normal = new(TimeSpan.FromMilliseconds(200));

    /// <summary>窗口淡入 + 轻微放大/上移，模拟 Win11 弹窗的出现方式。</summary>
    public static void WindowIn(Window window)
    {
        if (!Enabled) return;

        window.Opacity = 0;

        // Window 本身不允许设置 RenderTransform，把位移/缩放放在内容根元素上
        var root = window.Content as FrameworkElement;
        ScaleTransform? scale = null;
        TranslateTransform? move = null;
        if (root is not null)
        {
            scale = new ScaleTransform(0.985, 0.985);
            move = new TranslateTransform(0, 10);
            var group = new TransformGroup();
            group.Children.Add(scale);
            group.Children.Add(move);
            root.RenderTransformOrigin = new Point(0.5, 0.5);
            root.RenderTransform = group;
        }

        window.Loaded += (_, _) =>
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            window.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, Normal) { EasingFunction = ease });

            if (scale is not null)
            {
                scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                    new DoubleAnimation(0.985, 1, Normal) { EasingFunction = ease });
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                    new DoubleAnimation(0.985, 1, Normal) { EasingFunction = ease });
            }
            if (move is not null)
            {
                move.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(10, 0, Normal) { EasingFunction = ease });
            }
        };
    }

    /// <summary>页面切换：内容整体上浮 + 淡入。</summary>
    public static void PageIn(FrameworkElement page, double fromY = 12)
    {
        if (!Enabled || page is null) return;

        // 基础值先设为 1：如果页面还没进入可视树、动画时钟没能启动，
        // 也不会永久停在 Opacity=0（首次打开页面时曾出现整页透明）。
        page.Opacity = 1;
        var move = new TranslateTransform(0, fromY);
        page.RenderTransform = move;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        page.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(160))) { EasingFunction = ease });
        move.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(fromY, 0, Normal) { EasingFunction = ease });
    }

    /// <summary>列表首屏：可视行依次上浮淡入，最多动前 10 行，避免长列表拖沓。</summary>
    public static void StaggerItems(ItemsControl list, int stepMilliseconds = 24, int maxItems = 10)
    {
        if (!Enabled || list is null || list.Items.Count == 0) return;

        list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            list.UpdateLayout();
            var count = Math.Min(list.Items.Count, maxItems);
            for (var i = 0; i < count; i++)
            {
                if (list.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement item) continue;

                item.BeginAnimation(UIElement.OpacityProperty, null);
                item.Opacity = 0;
                var move = new TranslateTransform(0, 7);
                item.RenderTransform = move;

                var delay = TimeSpan.FromMilliseconds(i * stepMilliseconds);
                var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                var fade = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(180)))
                {
                    BeginTime = delay,
                    EasingFunction = ease,
                    FillBehavior = FillBehavior.HoldEnd
                };
                var slide = new DoubleAnimation(7, 0, new Duration(TimeSpan.FromMilliseconds(200)))
                {
                    BeginTime = delay,
                    EasingFunction = ease,
                    FillBehavior = FillBehavior.HoldEnd
                };

                fade.Completed += (_, _) =>
                {
                    item.BeginAnimation(UIElement.OpacityProperty, null);
                    item.Opacity = 1;
                };
                slide.Completed += (_, _) =>
                {
                    move.BeginAnimation(TranslateTransform.YProperty, null);
                    item.RenderTransform = Transform.Identity;
                };

                item.BeginAnimation(UIElement.OpacityProperty, fade);
                move.BeginAnimation(TranslateTransform.YProperty, slide);
            }
        }));
    }

    /// <summary>文字内容更新时轻微闪入，避免状态栏变化太生硬。</summary>
    public static void TextIn(TextBlock block)
    {
        if (!Enabled || block is null) return;
        block.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0.4, 1, Fast) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    /// <summary>元素淡入（用于忙状态提示等）。</summary>
    public static void FadeIn(UIElement element, int milliseconds = 140)
    {
        if (!Enabled || element is null) return;
        element.BeginAnimation(UIElement.OpacityProperty,
            new DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(milliseconds)))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    /// <summary>元素淡出，结束后执行回调（例如真正隐藏）。</summary>
    public static void FadeOut(UIElement element, Action? after = null, int milliseconds = 120)
    {
        if (!Enabled || element is null)
        {
            after?.Invoke();
            return;
        }

        var animation = new DoubleAnimation(element.Opacity, 0,
            new Duration(TimeSpan.FromMilliseconds(milliseconds)))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        animation.Completed += (_, _) => after?.Invoke();
        element.BeginAnimation(UIElement.OpacityProperty, animation);
    }
}
