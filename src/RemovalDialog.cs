using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

// The dialog is modal to the pocket only. It never mutates the shelf.
internal sealed class RemovalDialog : Window
{
    internal const string Scrim = "#54192A47";
    private const string Danger = "#C53E4E";
    internal readonly Grid Surface;
    internal readonly Button Back, Confirm, Dismiss;
    internal readonly string Description;

    private static string Heading(Piece item)
    {
        switch (item.Type)
        {
            case "text": return "移出这条文字？";
            case "link": return "移出这条链接？";
            case "folder": return "移出这个文件夹？";
            case "clip": return item.Value.StartsWith("截图") ? "移出这张截图？" : "移出这张图片？";
            case "picture": return "移出这张图片？";
            default: return "移出这个文件？";
        }
    }

    private static string Explain(List<Piece> items, int hidden)
    {
        var lines = new List<string>();
        if (hidden > 0) lines.Add("其中有 " + hidden + " 项不在当前列表中。");
        var local = new List<string>();
        if (items.Any(p => p.Type == "text")) local.Add("文字");
        if (items.Any(p => p.Type == "link")) local.Add("链接");
        if (items.Any(p => p.Internal)) local.Add("兜内图片");
        if (local.Count > 0)
        {
            var subject = items.Count == 1 ? "这条记录" : string.Join("、", local);
            if (items.Count == 1 && items[0].Internal)
                subject = items[0].Value.StartsWith("截图") ? "这张截图" : "这张图片";
            lines.Add(subject + "将从本机删除，无法撤销。");
        }
        if (items.Any(p => !p.Text && !p.Internal))
        {
            string original = items.All(p => p.Type == "folder") ? "原文件夹" :
                items.Any(p => p.Type == "folder") ? "原文件和文件夹" : "原文件";
            lines.Add(local.Count == 0 ? "仅移出随手兜里的记录，" + original + "会保留。" :
                original + "会保留。");
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static Border Summary(List<Piece> items, bool clear)
    {
        Piece first = items[0];
        bool single = items.Count == 1;
        string icon = !single ? "layers" : first.Picture ? "image" : first.Type;
        FrameworkElement name;
        if (single) name = U.T(first.Title, 13, U.Ink, true);
        else
        {
            var counts = new WrapPanel();
            var groups = items.GroupBy(p => p.Internal ? "兜内图片" : p.Type == "picture" ? "外部图片" : p.Category);
            foreach (var group in groups)
            {
                var label = U.T(group.Key + " " + group.Count(), 13, U.Ink, true);
                counts.Children.Add(U.Margin(label, 0, 1, 14, 1));
            }
            name = counts;
        }
        string tint = icon == "text" ? "#8551CB" : icon == "link" ? "#0F9076" :
            icon == "folder" ? "#B57414" : U.Blue;
        var row = U.Dock(U.Margin(U.Icon(icon, tint, 18), 0, 0, 9), null, name);
        var info = U.V(row);
        int loved = items.Count(p => p.Loved);
        if (clear || loved > 0)
        {
            string detail = clear ? "已收藏的内容会保留" :
                single ? "这项内容已收藏" : "其中 " + loved + " 项已收藏，也会一起移出";
            info.Children.Add(U.Margin(U.H(U.Icon("star", "#AF7216", 15, true),
                U.Margin(U.T(detail, 12, "#805519"), 7)), 0, 7));
        }
        var box = U.Box(info, U.Bg, 10);
        box.Padding = new Thickness(12, 11, 12, 11);
        return box;
    }

    internal RemovalDialog(Window owner, List<Piece> items, bool clear, int hidden)
    {
        Owner = owner;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        U.Decorate(this);
        Background = Brushes.Transparent;
        Title = clear ? "清理 " + items.Count + " 项未收藏内容？" :
            items.Count == 1 ? Heading(items[0]) : "移出选中的 " + items.Count + " 项？";
        Description = Explain(items, hidden);
        AutomationProperties.SetName(this, Title);
        AutomationProperties.SetHelpText(this, Description);

        var badge = U.Box(U.Icon("trash", Danger, 21), "#FFF0F2", 11);
        badge.Width = badge.Height = 36;
        Dismiss = U.IB("x", "关闭并取消", Close, U.Slate, 18);
        Dismiss.Width = Dismiss.Height = 32;
        var header = U.Dock(U.Margin(badge, 0, 0, 11), Dismiss, U.T(Title, 17, U.Ink, true));
        header.Background = Brushes.Transparent;
        header.MouseLeftButtonDown += (s, e) => {
            if (!Dismiss.IsMouseOver && e.LeftButton == MouseButtonState.Pressed) DragMove();
        };

        var note = U.T(Description, 13, U.Slate);
        note.TextWrapping = TextWrapping.Wrap;
        note.TextTrimming = TextTrimming.None;
        note.LineHeight = 21;
        Back = U.Btn(U.T("取消", 14, U.Ink, true), null, Close, U.White, 38);
        Back.Width = 88;
        U.Outline(Back);
        Back.IsCancel = true;
        Back.IsDefault = true;
        string verb = clear ? "确认清理" : "确认移出";
        Confirm = U.Btn(U.T(verb, 14, U.White, true), null, () => DialogResult = true, Danger, 38);
        Confirm.Width = 104;
        AutomationProperties.SetName(Back, "取消");
        AutomationProperties.SetName(Confirm, verb);
        var buttons = U.H(Back, U.Margin(Confirm, 10));
        buttons.HorizontalAlignment = HorizontalAlignment.Right;
        var content = U.V(header, U.Margin(Summary(items, clear), 0, 16),
            U.Margin(note, 1, 11, 1), U.Margin(buttons, 0, 20));
        var card = U.Box(content, U.White, 16, U.Line, 20);
        var shadow = U.Box(null, U.White, 16);
        shadow.IsHitTestVisible = false;
        shadow.Effect = new DropShadowEffect {
            Color = Color.FromRgb(20, 40, 76), Opacity = .24, ShadowDepth = 5, Direction = 270, BlurRadius = 18
        };
        Surface = new Grid { Width = 396, Background = Brushes.Transparent };
        Surface.Children.Add(U.Margin(shadow, 18, 14, 18, 22));
        Surface.Children.Add(U.Margin(card, 18, 14, 18, 22));
        Content = Surface;
        FocusManager.SetFocusedElement(this, Back);
        Loaded += delegate { Back.Focus(); };
        KeyboardNavigation.SetTabNavigation(Surface, KeyboardNavigationMode.Cycle);
        PreviewKeyDown += (s, e) => {
            if (e.Key == Key.Escape) { e.Handled = true; Close(); }
        };
#if QA
        Opacity = 0;
        ShowActivated = false;
#endif
    }
}
