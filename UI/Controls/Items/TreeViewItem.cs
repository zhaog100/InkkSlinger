using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class TreeViewItem : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TreeViewItem>();

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(string),
            typeof(TreeViewItem),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsExpandedProperty =
        DependencyProperty.Register(
            nameof(IsExpanded),
            typeof(bool),
            typeof(TreeViewItem),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(
            nameof(IsSelected),
            typeof(bool),
            typeof(TreeViewItem),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(TreeViewItem),
            new FrameworkPropertyMetadata(
                Color.White,
                FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    Log.Debug("[TreeViewItem] ForegroundProperty changed: sender={Sender}, oldValue={OldValue}, newValue={NewValue}",
                        dependencyObject, args.OldValue, args.NewValue);
                    if (dependencyObject is TreeViewItem treeViewItem &&
                        args.OldValue is Color oldColor &&
                        args.NewValue is Color newColor)
                    {
                        treeViewItem.PropagateTypographyToChildren(
                            oldColor,
                            newColor);
                    }
                }));

    public static readonly DependencyProperty SelectedBackgroundProperty =
        DependencyProperty.Register(
            nameof(SelectedBackground),
            typeof(Color),
            typeof(TreeViewItem),
            new FrameworkPropertyMetadata(new Color(60, 98, 141), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IndentProperty =
        DependencyProperty.Register(
            nameof(Indent),
            typeof(float),
            typeof(TreeViewItem),
            new FrameworkPropertyMetadata(16f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    protected override bool IncludeGeneratedChildrenInVisualTree => IsExpanded;

    public string Header
    {
        get => GetValue<string>(HeaderProperty) ?? string.Empty;
        set
        {
            Log.Debug("[TreeViewItem] Header set: value={Value}", value);
            SetValue(HeaderProperty, value);
        }
    }

    public bool IsExpanded
    {
        get => GetValue<bool>(IsExpandedProperty);
        set
        {
            Log.Debug("[TreeViewItem] IsExpanded set: value={Value}", value);
            SetValue(IsExpandedProperty, value);
        }
    }

    public new bool IsSelected
    {
        get => GetValue<bool>(IsSelectedProperty);
        set
        {
            Log.Debug("[TreeViewItem] IsSelected set: value={Value}", value);
            SetValue(IsSelectedProperty, value);
        }
    }

    public new Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set
        {
            Log.Debug("[TreeViewItem] Foreground set: value={Value}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public Color SelectedBackground
    {
        get => GetValue<Color>(SelectedBackgroundProperty);
        set
        {
            Log.Debug("[TreeViewItem] SelectedBackground set: value={Value}", value);
            SetValue(SelectedBackgroundProperty, value);
        }
    }

    public float Indent
    {
        get => GetValue<float>(IndentProperty);
        set
        {
            Log.Debug("[TreeViewItem] Indent set: value={Value}", value);
            SetValue(IndentProperty, value);
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[TreeViewItem] OnDependencyPropertyChanged: property={Property}, oldValue={OldValue}, newValue={NewValue}",
            args.Property, args.OldValue, args.NewValue);
        base.OnDependencyPropertyChanged(args);

        if (args.Property != IsExpandedProperty)
        {
            Log.Debug("[TreeViewItem] OnDependencyPropertyChanged: early return, property {Property} is not IsExpandedProperty", args.Property);
            return;
        }

        Log.Information("[TreeViewItem] IsExpanded changed, notifying visual structure changed");
        UiRoot.Current?.NotifyVisualStructureChanged(this, VisualParent, VisualParent);
    }

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        Log.Debug("[TreeViewItem] IsItemItsOwnContainerOverride: item={Item}, result={Result}", item, item is TreeViewItem);
        return item is TreeViewItem;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[TreeViewItem] CreateContainerForItemOverride: item={Item}", item);
        var result = new TreeViewItem
        {
            Header = item?.ToString() ?? string.Empty
        };
        Log.Debug("[TreeViewItem] CreateContainerForItemOverride: created TreeViewItem with Header={Header}", result.Header);
        return result;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[TreeViewItem] PrepareContainerForItemOverride: element={Element}, item={Item}, index={Index}", element, item, index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is not TreeViewItem treeViewItem)
        {
            Log.Warning("[TreeViewItem] PrepareContainerForItemOverride: element is not TreeViewItem, type={ElementType}", element?.GetType().Name);
            return;
        }

        Log.Debug("[TreeViewItem] PrepareContainerForItemOverride: applying typography to TreeViewItem, currentForeground={Foreground}", treeViewItem.Foreground);
        ApplyTypographyToItem(treeViewItem, null, Foreground);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[TreeViewItem] MeasureOverride: availableSize={AvailableSize}", availableSize);
        var rowHeight = GetRowHeight();
        var rowWidth = MeasureHeaderWidth();

        if (!IsExpanded)
        {
            Log.Debug("[TreeViewItem] MeasureOverride: not expanded, returning early with rowWidth={RowWidth}, rowHeight={RowHeight}", rowWidth, rowHeight);
            return new Vector2(rowWidth, rowHeight);
        }

        var maxWidth = rowWidth;
        var totalHeight = rowHeight;
        var childIndex = 0;

        foreach (var child in ItemContainers)
        {
            Log.Debug("[TreeViewItem] MeasureOverride: processing child index={ChildIndex}", childIndex);
            if (child is not FrameworkElement element)
            {
                Log.Debug("[TreeViewItem] MeasureOverride: child is not FrameworkElement, skipping, type={ChildType}", child?.GetType().Name);
                continue;
            }

            element.Measure(new Vector2(MathF.Max(0f, availableSize.X - Indent), availableSize.Y));
            maxWidth = MathF.Max(maxWidth, Indent + element.DesiredSize.X);
            totalHeight += element.DesiredSize.Y;
            Log.Debug("[TreeViewItem] MeasureOverride: child index={ChildIndex}, desiredSize={DesiredSize}, maxWidth={MaxWidth}, totalHeight={TotalHeight}",
                childIndex, element.DesiredSize, maxWidth, totalHeight);
            childIndex++;
        }

        Log.Debug("[TreeViewItem] MeasureOverride: returning maxWidth={MaxWidth}, totalHeight={TotalHeight}", maxWidth, totalHeight);
        return new Vector2(maxWidth, totalHeight);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[TreeViewItem] ArrangeOverride: finalSize={FinalSize}", finalSize);
        var currentY = LayoutSlot.Y + GetRowHeight();

        if (IsExpanded)
        {
            var childIndex = 0;
            foreach (var child in ItemContainers)
            {
                Log.Debug("[TreeViewItem] ArrangeOverride: processing child index={ChildIndex}", childIndex);
                if (child is not FrameworkElement element)
                {
                    Log.Debug("[TreeViewItem] ArrangeOverride: child is not FrameworkElement, skipping, type={ChildType}", child?.GetType().Name);
                    continue;
                }

                var height = element.DesiredSize.Y;
                var arrangeRect = new LayoutRect(
                    LayoutSlot.X + Indent,
                    currentY,
                    MathF.Max(0f, finalSize.X - Indent),
                    height);
                element.Arrange(arrangeRect);
                currentY += height;
                Log.Debug("[TreeViewItem] ArrangeOverride: child index={ChildIndex}, arrangeRect={ArrangeRect}, currentY={CurrentY}",
                    childIndex, arrangeRect, currentY);
                childIndex++;
            }
        }

        Log.Debug("[TreeViewItem] ArrangeOverride: returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[TreeViewItem] OnRender: entering");
        var rowHeight = GetRowHeight();
        var padding = Padding;
        var rowRect = new LayoutRect(LayoutSlot.X, LayoutSlot.Y, LayoutSlot.Width, rowHeight);
        if (IsSelected)
        {
            Log.Debug("[TreeViewItem] OnRender: drawing selected background, rowRect={RowRect}, selectedBackground={SelectedBackground}",
                rowRect, SelectedBackground);
            UiDrawing.DrawFilledRect(spriteBatch, rowRect, SelectedBackground, Opacity);
        }

        if (HasChildItems())
        {
            var glyphX = LayoutSlot.X + padding.Left + 4f;
            var glyphY = LayoutSlot.Y + ((rowHeight - 8f) / 2f);
            Log.Debug("[TreeViewItem] OnRender: drawing expand/collapse glyph, glyphX={GlyphX}, glyphY={GlyphY}", glyphX, glyphY);
            UiDrawing.DrawRectStroke(spriteBatch, new LayoutRect(glyphX, glyphY, 8f, 8f), 1f, Foreground, Opacity);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(glyphX + 2f, glyphY + 3f, 4f, 1f), Foreground, Opacity);
            if (!IsExpanded)
            {
                Log.Debug("[TreeViewItem] OnRender: drawing expand/collapse vertical bar (collapsed state)");
                UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(glyphX + 3f, glyphY + 2f, 1f, 4f), Foreground, Opacity);
            }
        }

        if (!string.IsNullOrEmpty(Header))
        {
            var textX = LayoutSlot.X + padding.Left + (HasChildItems() ? 16f : 6f);
            var textY = LayoutSlot.Y + ((rowHeight - UiTextRenderer.GetLineHeight(this, FontSize)) / 2f);
            Log.Debug("[TreeViewItem] OnRender: drawing header text, textX={TextX}, textY={TextY}, header={Header}", textX, textY, Header);
            UiTextRenderer.DrawString(spriteBatch, this, Header, new Vector2(textX, textY), Foreground * Opacity, FontSize, opaqueBackground: true);
        }
        Log.Debug("[TreeViewItem] OnRender: exiting");
    }

    public bool HitExpander(Vector2 point)
    {
        Log.Debug("[TreeViewItem] HitExpander: point={Point}", point);
        if (!HasChildItems())
        {
            Log.Debug("[TreeViewItem] HitExpander: early return false, no child items");
            return false;
        }

        var rowHeight = GetRowHeight();
        var rect = new LayoutRect(LayoutSlot.X + 4f, LayoutSlot.Y + ((rowHeight - 10f) / 2f), 10f, 10f);
        var result = point.X >= rect.X && point.X <= rect.X + rect.Width && point.Y >= rect.Y && point.Y <= rect.Y + rect.Height;
        Log.Debug("[TreeViewItem] HitExpander: hitRect={Rect}, result={Result}", rect, result);
        return result;
    }

    public bool HasChildItems()
    {
        var count = ItemContainers.Count;
        Log.Debug("[TreeViewItem] HasChildItems: count={Count}, result={Result}", count, count > 0);
        return count > 0;
    }

    public IReadOnlyList<TreeViewItem> GetChildTreeItems()
    {
        Log.Debug("[TreeViewItem] GetChildTreeItems: entering");
        var result = new List<TreeViewItem>();
        foreach (var child in ItemContainers)
        {
            Log.Debug("[TreeViewItem] GetChildTreeItems: processing child, type={ChildType}", child?.GetType().Name);
            if (child is TreeViewItem treeViewItem)
            {
                result.Add(treeViewItem);
                Log.Debug("[TreeViewItem] GetChildTreeItems: added TreeViewItem to result list, currentCount={Count}", result.Count);
            }
        }

        Log.Debug("[TreeViewItem] GetChildTreeItems: returning {Count} TreeViewItem children", result.Count);
        return result;
    }

    private float GetRowHeight()
    {
        var padding = Padding;
        var result = MathF.Max(18f, UiTextRenderer.GetLineHeight(this, FontSize) + 4f + padding.Vertical);
        Log.Debug("[TreeViewItem] GetRowHeight: padding={Padding}, lineHeight={LineHeight}, result={Result}",
            padding, UiTextRenderer.GetLineHeight(this, FontSize), result);
        return result;
    }

    private float MeasureHeaderWidth()
    {
        var padding = Padding;
        var hasChildren = HasChildItems();
        float textWidth;
        if (!string.IsNullOrEmpty(Header))
        {
            textWidth = UiTextRenderer.MeasureWidth(this, Header, FontSize);
            Log.Debug("[TreeViewItem] MeasureHeaderWidth: header={Header}, textWidth={TextWidth}", Header, textWidth);
        }
        else
        {
            textWidth = 0f;
            Log.Debug("[TreeViewItem] MeasureHeaderWidth: header is null or empty, textWidth=0");
        }

        var result = padding.Horizontal + (hasChildren ? 20f : 10f) + textWidth;
        Log.Debug("[TreeViewItem] MeasureHeaderWidth: padding={Padding}, hasChildren={HasChildren}, textWidth={TextWidth}, result={Result}",
            padding, hasChildren, textWidth, result);
        return result;
    }

    private void PropagateTypographyToChildren(
        Color? oldForeground,
        Color? newForeground)
    {
        Log.Debug("[TreeViewItem] PropagateTypographyToChildren: oldForeground={OldForeground}, newForeground={NewForeground}",
            oldForeground, newForeground);
        foreach (var child in GetChildTreeItems())
        {
            Log.Debug("[TreeViewItem] PropagateTypographyToChildren: propagating to child");
            ApplyTypographyRecursive(child, oldForeground, newForeground);
        }
        Log.Debug("[TreeViewItem] PropagateTypographyToChildren: done");
    }

    private static void ApplyTypographyRecursive(
        TreeViewItem item,
        Color? oldForeground,
        Color? newForeground)
    {
        Log.Debug("[TreeViewItem] ApplyTypographyRecursive: item header={Header}, oldForeground={OldForeground}, newForeground={NewForeground}",
            item.Header, oldForeground, newForeground);
        ApplyTypographyToItem(item, oldForeground, newForeground);
        foreach (var child in item.GetChildTreeItems())
        {
            Log.Debug("[TreeViewItem] ApplyTypographyRecursive: recursing to child header={Header}", child.Header);
            ApplyTypographyRecursive(child, oldForeground, newForeground);
        }
        Log.Debug("[TreeViewItem] ApplyTypographyRecursive: done for item header={Header}", item.Header);
    }

    private static void ApplyTypographyToItem(
        TreeViewItem item,
        Color? oldForeground,
        Color? newForeground)
    {
        Log.Debug("[TreeViewItem] ApplyTypographyToItem: item header={Header}, oldForeground={OldForeground}, newForeground={NewForeground}",
            item.Header, oldForeground, newForeground);
        if (newForeground.HasValue && oldForeground.HasValue)
        {
            Log.Debug("[TreeViewItem] ApplyTypographyToItem: both foregrounds have values");
            if (!item.HasLocalValue(ForegroundProperty) || item.Foreground == oldForeground.Value)
            {
                Log.Debug("[TreeViewItem] ApplyTypographyToItem: applying newForeground={NewForeground} to item header={Header}",
                    newForeground.Value, item.Header);
                item.Foreground = newForeground.Value;
            }
            else
            {
                Log.Debug("[TreeViewItem] ApplyTypographyToItem: skipping, item has local Foreground value or it differs from oldForeground");
            }
        }
        else
        {
            Log.Debug("[TreeViewItem] ApplyTypographyToItem: skipping, one or both foregrounds are null");
        }
    }
}
