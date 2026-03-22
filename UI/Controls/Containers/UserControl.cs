using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class UserControl : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UserControl>();

    private UIElement? _cachedTemplateRoot;

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(UserControl),
            new FrameworkPropertyMetadata(Color.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(UserControl),
            new FrameworkPropertyMetadata(Color.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(UserControl),
            new FrameworkPropertyMetadata(
                Thickness.Empty,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(UserControl),
            new FrameworkPropertyMetadata(
                Thickness.Empty,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    // WPF-like mental model: UserControl hosts a single visual root.
    public new UIElement? Content
    {
        get => base.Content as UIElement;
        set
        {
            Log.Debug("[UserControl] Content setter called with newValue={NewValue}", value);
            base.Content = value;
        }
    }

    public new Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public new Thickness BorderThickness
    {
        get => GetValue<Thickness>(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public new Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[UserControl] OnDependencyPropertyChanged called for property={PropertyName}, oldValue={OldValue}, newValue={NewValue}",
            args.Property?.Name, args.OldValue, args.NewValue);

        if (args.Property == ContentProperty &&
            args.NewValue != null &&
            args.NewValue is not UIElement)
        {
            Log.Warning("[UserControl] Content must be a UIElement, but got {ContentType}. Throwing InvalidOperationException.",
                args.NewValue.GetType().Name);
            throw new InvalidOperationException(
                "UserControl.Content must be a UIElement. Wrap non-visual data in a visual element.");
        }

        if (args.Property == TemplateProperty)
        {
            Log.Debug("[UserControl] Template property changed, detaching template content presenters and clearing cached template root");
            DetachTemplateContentPresenters();
            // Clear early so any re-entrant layout during template clear/rebuild cannot observe a stale root.
            _cachedTemplateRoot = null;
        }

        base.OnDependencyPropertyChanged(args);

        if (args.Property == TemplateProperty && HasTemplateAssigned())
        {
            Log.Debug("[UserControl] Template property changed and template is assigned, refreshing cached template root");
            RefreshCachedTemplateRoot();
        }

        Log.Debug("[UserControl] OnDependencyPropertyChanged completed for property={PropertyName}", args.Property?.Name);
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[UserControl] GetVisualChildren called, HasTemplateAssigned={HasTemplateAssigned}", HasTemplateAssigned());

        if (!HasTemplateAssigned())
        {
            Log.Debug("[UserControl] GetVisualChildren: no template assigned, returning base visual children");
            foreach (var child in base.GetVisualChildren())
            {
                yield return child;
            }

            yield break;
        }

        var returnedCount = 0;
        foreach (var child in base.GetVisualChildren())
        {
            if (ReferenceEquals(child, ContentElement))
            {
                Log.Debug("[UserControl] GetVisualChildren: skipping ContentElement");
                continue;
            }

            Log.Debug("[UserControl] GetVisualChildren: returning child index {Index}", returnedCount);
            returnedCount++;
            yield return child;
        }

        Log.Debug("[UserControl] GetVisualChildren completed, returned {Count} children", returnedCount);
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[UserControl] GetVisualChildCountForTraversal called, HasTemplateAssigned={HasTemplateAssigned}", HasTemplateAssigned());

        if (!HasTemplateAssigned())
        {
            var count = base.GetVisualChildCountForTraversal();
            Log.Debug("[UserControl] GetVisualChildCountForTraversal: no template, returning base count={Count}", count);
            return count;
        }

        var count2 = 0;
        var baseCount = base.GetVisualChildCountForTraversal();
        for (var i = 0; i < baseCount; i++)
        {
            if (ReferenceEquals(base.GetVisualChildAtForTraversal(i), ContentElement))
            {
                Log.Debug("[UserControl] GetVisualChildCountForTraversal: skipping ContentElement at index {Index}", i);
                continue;
            }

            count2++;
        }

        Log.Debug("[UserControl] GetVisualChildCountForTraversal: returning count={Count}", count2);
        return count2;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[UserControl] GetVisualChildAtForTraversal called with index={Index}, HasTemplateAssigned={HasTemplateAssigned}",
            index, HasTemplateAssigned());

        if (!HasTemplateAssigned())
        {
            var child = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[UserControl] GetVisualChildAtForTraversal: no template, returning base child");
            return child;
        }

        var traversalIndex = 0;
        var baseCount = base.GetVisualChildCountForTraversal();
        for (var i = 0; i < baseCount; i++)
        {
            var child = base.GetVisualChildAtForTraversal(i);
            if (ReferenceEquals(child, ContentElement))
            {
                Log.Debug("[UserControl] GetVisualChildAtForTraversal: skipping ContentElement at index {Index}", i);
                continue;
            }

            if (traversalIndex == index)
            {
                Log.Debug("[UserControl] GetVisualChildAtForTraversal: found child at traversal index {TraversalIndex}, returning", traversalIndex);
                return child;
            }

            traversalIndex++;
        }

        Log.Error("[UserControl] GetVisualChildAtForTraversal: index={Index} out of range, throwing ArgumentOutOfRangeException", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[UserControl] GetLogicalChildren called, HasTemplateAssigned={HasTemplateAssigned}", HasTemplateAssigned());

        if (!HasTemplateAssigned())
        {
            Log.Debug("[UserControl] GetLogicalChildren: no template assigned, returning base logical children");
            foreach (var child in base.GetLogicalChildren())
            {
                yield return child;
            }

            yield break;
        }

        var returnedCount = 0;
        foreach (var child in base.GetLogicalChildren())
        {
            if (ReferenceEquals(child, ContentElement))
            {
                Log.Debug("[UserControl] GetLogicalChildren: skipping ContentElement");
                continue;
            }

            Log.Debug("[UserControl] GetLogicalChildren: returning child index {Index}", returnedCount);
            returnedCount++;
            yield return child;
        }

        Log.Debug("[UserControl] GetLogicalChildren completed, returned {Count} children", returnedCount);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[UserControl] MeasureOverride called with availableSize={AvailableSize}", availableSize);

        if (HasTemplateAssigned())
        {
            Log.Debug("[UserControl] MeasureOverride: template is assigned");
            EnsureTemplateAppliedIfNeeded();

            if (_cachedTemplateRoot is FrameworkElement templateRoot)
            {
                Log.Debug("[UserControl] MeasureOverride: measuring cached template root, availableSize={AvailableSize}", availableSize);
                templateRoot.Measure(availableSize);
                var result = templateRoot.DesiredSize;
                Log.Debug("[UserControl] MeasureOverride: template root measured, desiredSize={DesiredSize}", result);
                return result;
            }

            Log.Debug("[UserControl] MeasureOverride: no cached template root, returning Vector2.Zero");
            return Vector2.Zero;
        }

        var chrome = GetChromeThickness();
        Log.Debug("[UserControl] MeasureOverride: chrome thickness={Chrome}", chrome);

        if (ContentElement is not FrameworkElement content)
        {
            var result = new Vector2(chrome.Horizontal, chrome.Vertical);
            Log.Debug("[UserControl] MeasureOverride: ContentElement is not FrameworkElement, returning chrome only={Result}", result);
            return result;
        }

        var contentAvailableSize = new Vector2(
            MathF.Max(0f, availableSize.X - chrome.Horizontal),
            MathF.Max(0f, availableSize.Y - chrome.Vertical));
        Log.Debug("[UserControl] MeasureOverride: content available size={ContentAvailableSize}", contentAvailableSize);

        content.Measure(contentAvailableSize);
        var result2 = new Vector2(
            content.DesiredSize.X + chrome.Horizontal,
            content.DesiredSize.Y + chrome.Vertical);
        Log.Debug("[UserControl] MeasureOverride completed, returning {Result}", result2);
        return result2;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[UserControl] ArrangeOverride called with finalSize={FinalSize}", finalSize);

        if (HasTemplateAssigned())
        {
            Log.Debug("[UserControl] ArrangeOverride: template is assigned");
            EnsureTemplateAppliedIfNeeded();

            if (_cachedTemplateRoot is FrameworkElement templateRoot)
            {
                Log.Debug("[UserControl] ArrangeOverride: arranging cached template root with rect={Rect}",
                    new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
                templateRoot.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
            }
            else
            {
                Log.Debug("[UserControl] ArrangeOverride: no cached template root to arrange");
            }

            Log.Debug("[UserControl] ArrangeOverride completed with template, returning finalSize={FinalSize}", finalSize);
            return finalSize;
        }

        if (ContentElement is FrameworkElement content)
        {
            var chrome = GetChromeThickness();
            Log.Debug("[UserControl] ArrangeOverride: arranging content with chrome={Chrome}, finalSize={FinalSize}", chrome, finalSize);

            content.Arrange(new LayoutRect(
                LayoutSlot.X + chrome.Left,
                LayoutSlot.Y + chrome.Top,
                MathF.Max(0f, finalSize.X - chrome.Horizontal),
                MathF.Max(0f, finalSize.Y - chrome.Vertical)));
        }
        else
        {
            Log.Debug("[UserControl] ArrangeOverride: ContentElement is not FrameworkElement, skipping content arrangement");
        }

        Log.Debug("[UserControl] ArrangeOverride completed, returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[UserControl] OnRender called");

        base.OnRender(spriteBatch);

        if (HasTemplateAssigned())
        {
            Log.Debug("[UserControl] OnRender: template is assigned, skipping background/border render");
            return;
        }

        var slot = LayoutSlot;
        var border = BorderThickness;
        Log.Debug("[UserControl] OnRender: drawing background slot={Slot}, background={Background}, opacity={Opacity}",
            slot, Background, Opacity);

        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);

        if (border.Left > 0f)
        {
            Log.Debug("[UserControl] OnRender: drawing left border, thickness={Thickness}", border.Left);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y, border.Left, slot.Height),
                BorderBrush,
                Opacity);
        }

        if (border.Right > 0f)
        {
            Log.Debug("[UserControl] OnRender: drawing right border, thickness={Thickness}", border.Right);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X + slot.Width - border.Right, slot.Y, border.Right, slot.Height),
                BorderBrush,
                Opacity);
        }

        if (border.Top > 0f)
        {
            Log.Debug("[UserControl] OnRender: drawing top border, thickness={Thickness}", border.Top);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y, slot.Width, border.Top),
                BorderBrush,
                Opacity);
        }

        if (border.Bottom > 0f)
        {
            Log.Debug("[UserControl] OnRender: drawing bottom border, thickness={Thickness}", border.Bottom);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y + slot.Height - border.Bottom, slot.Width, border.Bottom),
                BorderBrush,
                Opacity);
        }

        Log.Debug("[UserControl] OnRender completed");
    }

    private Thickness GetChromeThickness()
    {
        Log.Debug("[UserControl] GetChromeThickness called");

        var border = BorderThickness;
        var padding = Padding;
        var result = new Thickness(
            border.Left + padding.Left,
            border.Top + padding.Top,
            border.Right + padding.Right,
            border.Bottom + padding.Bottom);

        Log.Debug("[UserControl] GetChromeThickness returning {Result}", result);
        return result;
    }

    private bool HasTemplateAssigned()
    {
        var result = Template != null;
        Log.Debug("[UserControl] HasTemplateAssigned returning {Result}", result);
        return result;
    }

    private void EnsureTemplateAppliedIfNeeded()
    {
        Log.Debug("[UserControl] EnsureTemplateAppliedIfNeeded called, Template={Template}, HasTemplateRoot={HasTemplateRoot}, _cachedTemplateRoot={CachedTemplateRoot}",
            Template != null, HasTemplateRoot, _cachedTemplateRoot != null);

        if (Template != null && !HasTemplateRoot)
        {
            Log.Debug("[UserControl] EnsureTemplateAppliedIfNeeded: Template exists but HasTemplateRoot is false, applying template");
            _cachedTemplateRoot = null;
            ApplyTemplate();
            RefreshCachedTemplateRoot();
            Log.Debug("[UserControl] EnsureTemplateAppliedIfNeeded: template applied and cached root refreshed");
            return;
        }

        if (HasTemplateAssigned() && _cachedTemplateRoot == null && HasTemplateRoot)
        {
            Log.Debug("[UserControl] EnsureTemplateAppliedIfNeeded: template assigned but cached root is null, refreshing");
            RefreshCachedTemplateRoot();
        }
        else
        {
            Log.Debug("[UserControl] EnsureTemplateAppliedIfNeeded: no action needed");
        }
    }

    private void RefreshCachedTemplateRoot()
    {
        Log.Debug("[UserControl] RefreshCachedTemplateRoot called");

        _cachedTemplateRoot = null;
        var childCount = 0;
        foreach (var child in base.GetVisualChildren())
        {
            childCount++;
            if (!ReferenceEquals(child, ContentElement))
            {
                _cachedTemplateRoot = child;
                Log.Debug("[UserControl] RefreshCachedTemplateRoot: found cached template root at child index {Index}", childCount - 1);
                return;
            }
        }

        Log.Debug("[UserControl] RefreshCachedTemplateRoot: no template root found among {ChildCount} visual children", childCount);
    }

    private void DetachTemplateContentPresenters()
    {
        Log.Debug("[UserControl] DetachTemplateContentPresenters called");

        var templateRoot = _cachedTemplateRoot;
        if (templateRoot == null)
        {
            Log.Debug("[UserControl] DetachTemplateContentPresenters: _cachedTemplateRoot is null, searching visual children");
            foreach (var child in base.GetVisualChildren())
            {
                if (!ReferenceEquals(child, ContentElement))
                {
                    templateRoot = child;
                    Log.Debug("[UserControl] DetachTemplateContentPresenters: found template root in visual children");
                    break;
                }
            }
        }
        else
        {
            Log.Debug("[UserControl] DetachTemplateContentPresenters: using cached template root");
        }

        if (templateRoot == null)
        {
            Log.Debug("[UserControl] DetachTemplateContentPresenters: no template root found, early return");
            return;
        }

        Log.Debug("[UserControl] DetachTemplateContentPresenters: starting traversal from template root");

        var pending = new Stack<UIElement>();
        var visited = new HashSet<UIElement>();
        pending.Push(templateRoot);
        var processedCount = 0;
        var detachedCount = 0;

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!visited.Add(current))
            {
                Log.Debug("[UserControl] DetachTemplateContentPresenters: skipping already visited element");
                continue;
            }

            Log.Debug("[UserControl] DetachTemplateContentPresenters: processing element of type {ElementType}", current.GetType().Name);
            processedCount++;

            if (current is ContentPresenter presenter)
            {
                Log.Debug("[UserControl] DetachTemplateContentPresenters: detaching ContentPresenter");
                DetachContentPresenter(presenter);
                detachedCount++;
            }

            var children = current.GetVisualChildren().Concat(current.GetLogicalChildren()).ToList();
            Log.Debug("[UserControl] DetachTemplateContentPresenters: adding {ChildCount} children to pending stack", children.Count);

            foreach (var child in children)
            {
                pending.Push(child);
            }
        }

        Log.Debug("[UserControl] DetachTemplateContentPresenters completed, processed={ProcessedCount}, detached={DetachedCount}",
            processedCount, detachedCount);
    }
}
