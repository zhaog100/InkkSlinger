using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class TreeView : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TreeView>();

    public static readonly RoutedEvent SelectedItemChangedEvent =
        new(nameof(SelectedItemChanged), RoutingStrategy.Bubble);

    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(
            nameof(SelectedItem),
            typeof(TreeViewItem),
            typeof(TreeView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(TreeView),
            new FrameworkPropertyMetadata(new Color(18, 18, 18), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(TreeView),
            new FrameworkPropertyMetadata(new Color(88, 88, 88), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(TreeView),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float f && f >= 0f ? f : 0f));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(TreeView),
            new FrameworkPropertyMetadata(
                Color.White,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is TreeView treeView &&
                        args.OldValue is Color oldColor &&
                        args.NewValue is Color newColor)
                    {
                        treeView.PropagateTypographyFromTree(
                            oldColor,
                            newColor);
                    }
                }));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(TreeView),
            new FrameworkPropertyMetadata(new Thickness(0f), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public TreeView()
    {
        Log.Debug("[TreeView] TreeView constructor entry");
        AddHandler<MouseRoutedEventArgs>(UIElement.MouseDownEvent, OnMouseDownSelectItem);
        Log.Debug("[TreeView] TreeView constructor exit");
    }

    public event System.EventHandler<RoutedSimpleEventArgs> SelectedItemChanged
    {
        add
        {
            Log.Debug("[TreeView] SelectedItemChanged event add handler");
            AddHandler(SelectedItemChangedEvent, value);
        }
        remove
        {
            Log.Debug("[TreeView] SelectedItemChanged event remove handler");
            RemoveHandler(SelectedItemChangedEvent, value);
        }
    }

    public TreeViewItem? SelectedItem
    {
        get
        {
            var value = GetValue<TreeViewItem>(SelectedItemProperty);
            Log.Debug("[TreeView] SelectedItem getter returning Item={Item}", value);
            return value;
        }
        set
        {
            Log.Debug("[TreeView] SelectedItem setter called with Item={Item}", value);
            SetValue(SelectedItemProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[TreeView] Background getter returning Color={Color}", value);
            return value;
        }
        set
        {
            Log.Debug("[TreeView] Background setter called with Color={Color}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[TreeView] BorderBrush getter returning Color={Color}", value);
            return value;
        }
        set
        {
            Log.Debug("[TreeView] BorderBrush setter called with Color={Color}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[TreeView] BorderThickness getter returning Thickness={Thickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[TreeView] BorderThickness setter called with Thickness={Thickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[TreeView] Foreground getter returning Color={Color}", value);
            return value;
        }
        set
        {
            Log.Debug("[TreeView] Foreground setter called with Color={Color}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            var value = GetValue<Thickness>(PaddingProperty);
            Log.Debug("[TreeView] Padding getter returning Thickness={Thickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[TreeView] Padding setter called with Thickness={Thickness}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public void SelectItem(TreeViewItem item)
    {
        Log.Debug("[TreeView] SelectItem called with item={Item}", item);
        ApplySelectedItem(item);
        Log.Debug("[TreeView] SelectItem exit");
    }

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        Log.Debug("[TreeView] IsItemItsOwnContainerOverride called with item={Item}", item);
        var result = item is TreeViewItem;
        Log.Debug("[TreeView] IsItemItsOwnContainerOverride returning result={Result}", result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[TreeView] CreateContainerForItemOverride called with item={Item}", item);
        var result = new TreeViewItem
        {
            Header = item?.ToString() ?? string.Empty
        };
        Log.Debug("[TreeView] CreateContainerForItemOverride returning TreeViewItem with Header={Header}", result.Header);
        return result;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[TreeView] PrepareContainerForItemOverride called with element={Element}, item={Item}, index={Index}", element, item, index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is TreeViewItem treeViewItem)
        {
            Log.Debug("[TreeView] PrepareContainerForItemOverride applying typography to TreeViewItem");
            ApplyTypographyToItem(treeViewItem, null, Foreground);
        }
        Log.Debug("[TreeView] PrepareContainerForItemOverride exit");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[TreeView] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var padding = Padding;
        var border = BorderThickness;
        var innerSize = new Vector2(
            MathF.Max(0f, availableSize.X - (border * 2f) - padding.Horizontal),
            MathF.Max(0f, availableSize.Y - (border * 2f) - padding.Vertical));

        Log.Debug("[TreeView] MeasureOverride computed innerSize={InnerSize}, padding={Padding}, border={Border}", innerSize, padding, border);

        var desired = base.MeasureOverride(innerSize);
        var result = new Vector2(
            desired.X + (border * 2f) + padding.Horizontal,
            desired.Y + (border * 2f) + padding.Vertical);

        Log.Debug("[TreeView] MeasureOverride returning result={Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[TreeView] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var border = BorderThickness;
        var padding = Padding;
        var innerX = LayoutSlot.X + border + padding.Left;
        var innerY = LayoutSlot.Y + border + padding.Top;
        var innerWidth = MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal);
        var innerHeight = MathF.Max(0f, finalSize.Y - (border * 2f) - padding.Vertical);

        Log.Debug("[TreeView] ArrangeOverride computed innerRect X={InnerX}, Y={InnerY}, Width={InnerWidth}, Height={InnerHeight}", innerX, innerY, innerWidth, innerHeight);

        var y = innerY;
        var childIndex = 0;
        foreach (var child in ItemContainers)
        {
            Log.Debug("[TreeView] ArrangeOverride processing child index={ChildIndex}", childIndex);
            if (child is not FrameworkElement element)
            {
                Log.Debug("[TreeView] ArrangeOverride skipping child - not a FrameworkElement");
                continue;
            }

            var height = element.DesiredSize.Y;
            element.Arrange(new LayoutRect(innerX, y, innerWidth, height));
            y += height;
            Log.Debug("[TreeView] ArrangeOverride arranged child at y={Y}, height={Height}", y, height);

            if (y > innerY + innerHeight)
            {
                Log.Debug("[TreeView] ArrangeOverride breaking loop - exceeded innerHeight");
                break;
            }
            childIndex++;
        }

        Log.Debug("[TreeView] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[TreeView] OnRender called");
        var slot = LayoutSlot;
        Log.Debug("[TreeView] OnRender drawing background at slot={Slot}, background={Background}, opacity={Opacity}", slot, Background, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            Log.Debug("[TreeView] OnRender drawing border at slot={Slot}, thickness={Thickness}, brush={Brush}, opacity={Opacity}", slot, BorderThickness, BorderBrush, Opacity);
            UiDrawing.DrawRectStroke(spriteBatch, slot, BorderThickness, BorderBrush, Opacity);
        }
        Log.Debug("[TreeView] OnRender exit");
    }



    private TreeViewItem? FindItemFromSource(UIElement? source)
    {
        Log.Debug("[TreeView] FindItemFromSource called with source={Source}", source);
        var current = source;
        var iteration = 0;
        while (current != null)
        {
            iteration++;
            Log.Debug("[TreeView] FindItemFromSource iteration {Iteration}, current={Current}", iteration, current);
            if (current is TreeViewItem item)
            {
                Log.Debug("[TreeView] FindItemFromSource found TreeViewItem={Item} at iteration {Iteration}", item, iteration);
                return item;
            }

            if (ReferenceEquals(current, this))
            {
                Log.Debug("[TreeView] FindItemFromSource reached TreeView boundary at iteration {Iteration}", iteration);
                break;
            }

            current = current.VisualParent ?? current.LogicalParent;
        }

        Log.Debug("[TreeView] FindItemFromSource returning null after {Iterations} iterations", iteration);
        return null;
    }

    private void OnMouseDownSelectItem(object? sender, MouseRoutedEventArgs args)
    {
        Log.Debug("[TreeView] OnMouseDownSelectItem called with sender={Sender}, args={Args}", sender, args);
        _ = sender;

        if (!IsEnabled)
        {
            Log.Debug("[TreeView] OnMouseDownSelectItem early return - TreeView is not enabled");
            return;
        }

        if (args.Button != MouseButton.Left)
        {
            Log.Debug("[TreeView] OnMouseDownSelectItem early return - button={Button} is not Left", args.Button);
            return;
        }

        var clickedItem = FindItemFromSource(args.OriginalSource as UIElement);
        if (clickedItem == null)
        {
            Log.Debug("[TreeView] OnMouseDownSelectItem early return - no item found at click location");
            return;
        }

        Log.Debug("[TreeView] OnMouseDownSelectItem clickedItem={ClickedItem}", clickedItem);

        if (clickedItem.HitExpander(args.Position))
        {
            Log.Debug("[TreeView] OnMouseDownSelectItem toggling IsExpanded on clickedItem={ClickedItem}, current={CurrentExpanded}", clickedItem, clickedItem.IsExpanded);
            clickedItem.IsExpanded = !clickedItem.IsExpanded;
        }

        ApplySelectedItem(clickedItem);
        args.Handled = true;
        Log.Debug("[TreeView] OnMouseDownSelectItem exit");
    }

    private void ApplySelectedItem(TreeViewItem item)
    {
        Log.Debug("[TreeView] ApplySelectedItem called with item={Item}", item);

        if (ReferenceEquals(item, SelectedItem))
        {
            Log.Debug("[TreeView] ApplySelectedItem early return - item is already SelectedItem");
            return;
        }

        if (SelectedItem != null)
        {
            Log.Debug("[TreeView] ApplySelectedItem deselecting previous SelectedItem={PreviousItem}", SelectedItem);
            SelectedItem.IsSelected = false;
        }

        Log.Debug("[TreeView] ApplySelectedItem setting SelectedItem={Item}", item);
        SelectedItem = item;
        SelectedItem.IsSelected = true;
        Log.Debug("[TreeView] ApplySelectedItem raising SelectedItemChangedEvent");
        RaiseRoutedEvent(SelectedItemChangedEvent, new RoutedSimpleEventArgs(SelectedItemChangedEvent));
        Log.Debug("[TreeView] ApplySelectedItem exit");
    }

    private List<TreeViewItem> GetVisibleItems()
    {
        Log.Debug("[TreeView] GetVisibleItems called");
        var result = new List<TreeViewItem>();
        var containerIndex = 0;
        foreach (var container in ItemContainers)
        {
            Log.Debug("[TreeView] GetVisibleItems processing container index={ContainerIndex}", containerIndex);
            if (container is not TreeViewItem root)
            {
                Log.Debug("[TreeView] GetVisibleItems skipping container - not a TreeViewItem");
                continue;
            }

            Log.Debug("[TreeView] GetVisibleItems adding visible items from root={Root}", root);
            AddVisible(root, result);
            containerIndex++;
        }

        Log.Debug("[TreeView] GetVisibleItems returning {Count} items", result.Count);
        return result;
    }

    private static void AddVisible(TreeViewItem item, IList<TreeViewItem> output)
    {
        Log.Debug("[TreeView] AddVisible called with item={Item}, output count before={OutputCount}", item, output.Count);
        output.Add(item);
        Log.Debug("[TreeView] AddVisible added item, output count after={OutputCount}", output.Count);

        if (!item.IsExpanded)
        {
            Log.Debug("[TreeView] AddVisible early return - item is not expanded");
            return;
        }

        Log.Debug("[TreeView] AddVisible item is expanded, processing {ChildCount} children", item.GetChildTreeItems().Count);
        foreach (var childItem in item.GetChildTreeItems())
        {
            AddVisible(childItem, output);
        }
        Log.Debug("[TreeView] AddVisible exit");
    }

    private static TreeViewItem? GetFirstChild(TreeViewItem item)
    {
        Log.Debug("[TreeView] GetFirstChild called with item={Item}", item);
        var iteration = 0;
        foreach (var childItem in item.GetChildTreeItems())
        {
            iteration++;
            Log.Debug("[TreeView] GetFirstChild found child at iteration {Iteration}: {ChildItem}", iteration, childItem);
            return childItem;
        }

        Log.Debug("[TreeView] GetFirstChild returning null after {Iterations} iterations", iteration);
        return null;
    }

    private static TreeViewItem? GetParentTreeItem(TreeViewItem item)
    {
        Log.Debug("[TreeView] GetParentTreeItem called with item={Item}", item);
        var iteration = 0;
        for (var current = item.VisualParent ?? item.LogicalParent; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            iteration++;
            Log.Debug("[TreeView] GetParentTreeItem iteration {Iteration}, current={Current}", iteration, current);
            if (current is TreeViewItem parent)
            {
                Log.Debug("[TreeView] GetParentTreeItem found parent={Parent} at iteration {Iteration}", parent, iteration);
                return parent;
            }
        }

        Log.Debug("[TreeView] GetParentTreeItem returning null after {Iterations} iterations", iteration);
        return null;
    }

    private void PropagateTypographyFromTree(
        Color? oldForeground,
        Color? newForeground)
    {
        Log.Debug("[TreeView] PropagateTypographyFromTree called with oldForeground={OldForeground}, newForeground={NewForeground}", oldForeground, newForeground);
        var containerIndex = 0;
        foreach (var container in ItemContainers)
        {
            Log.Debug("[TreeView] PropagateTypographyFromTree processing container index={ContainerIndex}", containerIndex);
            if (container is not TreeViewItem item)
            {
                Log.Debug("[TreeView] PropagateTypographyFromTree skipping container - not a TreeViewItem");
                continue;
            }

            Log.Debug("[TreeView] PropagateTypographyFromTree applying typography recursively to item={Item}", item);
            ApplyTypographyRecursive(item, oldForeground, newForeground);
            containerIndex++;
        }
        Log.Debug("[TreeView] PropagateTypographyFromTree exit");
    }

    private static void ApplyTypographyRecursive(
        TreeViewItem item,
        Color? oldForeground,
        Color? newForeground)
    {
        Log.Debug("[TreeView] ApplyTypographyRecursive called with item={Item}, oldForeground={OldForeground}, newForeground={NewForeground}", item, oldForeground, newForeground);
        ApplyTypographyToItem(item, oldForeground, newForeground);

        var childIndex = 0;
        foreach (var child in item.GetChildTreeItems())
        {
            Log.Debug("[TreeView] ApplyTypographyRecursive processing child index={ChildIndex}", childIndex);
            ApplyTypographyRecursive(child, oldForeground, newForeground);
            childIndex++;
        }
        Log.Debug("[TreeView] ApplyTypographyRecursive exit");
    }

    private static void ApplyTypographyToItem(
        TreeViewItem item,
        Color? oldForeground,
        Color? newForeground)
    {
        Log.Debug("[TreeView] ApplyTypographyToItem called with item={Item}, oldForeground={OldForeground}, newForeground={NewForeground}", item, oldForeground, newForeground);

        if (!newForeground.HasValue || !oldForeground.HasValue)
        {
            Log.Debug("[TreeView] ApplyTypographyToItem early return - foreground values not both set");
            return;
        }

        var hasLocalValue = item.HasLocalValue(TreeViewItem.ForegroundProperty);
        Log.Debug("[TreeView] ApplyTypographyToItem item.HasLocalValue={HasLocalValue}, item.Foreground={ItemForeground}, oldForeground={OldForeground}", hasLocalValue, item.Foreground, oldForeground);

        if (!hasLocalValue || item.Foreground == oldForeground.Value)
        {
            Log.Debug("[TreeView] ApplyTypographyToItem setting item.Foreground={Foreground}", newForeground.Value);
            item.Foreground = newForeground.Value;
        }
        Log.Debug("[TreeView] ApplyTypographyToItem exit");
    }
}

