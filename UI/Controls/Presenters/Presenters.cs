using System;
using System.Collections.Generic;
using System.Reflection;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ContentPresenter : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ContentPresenter>();

    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(
            nameof(Content),
            typeof(object),
            typeof(ContentPresenter),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ContentTemplateProperty =
        DependencyProperty.Register(
            nameof(ContentTemplate),
            typeof(DataTemplate),
            typeof(ContentPresenter),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ContentTemplateSelectorProperty =
        DependencyProperty.Register(
            nameof(ContentTemplateSelector),
            typeof(DataTemplateSelector),
            typeof(ContentPresenter),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ContentSourceProperty =
        DependencyProperty.Register(
            nameof(ContentSource),
            typeof(string),
            typeof(ContentPresenter),
            new FrameworkPropertyMetadata(
                "Content",
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HorizontalContentAlignmentProperty =
        DependencyProperty.Register(
            nameof(HorizontalContentAlignment),
            typeof(HorizontalAlignment),
            typeof(ContentPresenter),
            new FrameworkPropertyMetadata(HorizontalAlignment.Left, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalContentAlignmentProperty =
        DependencyProperty.Register(
            nameof(VerticalContentAlignment),
            typeof(VerticalAlignment),
            typeof(ContentPresenter),
            new FrameworkPropertyMetadata(VerticalAlignment.Top, FrameworkPropertyMetadataOptions.AffectsArrange));

    private UIElement? _presentedElement;
    private DependencyObject? _sourceOwner;
    private object? _lastEffectiveContent;
    private DataTemplate? _lastEffectiveTemplate;
    private DataTemplateSelector? _lastEffectiveTemplateSelector;
    private bool _hasEffectivePresentationState;

    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    public DataTemplate? ContentTemplate
    {
        get => GetValue<DataTemplate>(ContentTemplateProperty);
        set => SetValue(ContentTemplateProperty, value);
    }

    public DataTemplateSelector? ContentTemplateSelector
    {
        get => GetValue<DataTemplateSelector>(ContentTemplateSelectorProperty);
        set => SetValue(ContentTemplateSelectorProperty, value);
    }

    public string ContentSource
    {
        get => GetValue<string>(ContentSourceProperty) ?? "Content";
        set => SetValue(ContentSourceProperty, value);
    }

    public HorizontalAlignment HorizontalContentAlignment
    {
        get => GetValue<HorizontalAlignment>(HorizontalContentAlignmentProperty);
        set => SetValue(HorizontalContentAlignmentProperty, value);
    }

    public VerticalAlignment VerticalContentAlignment
    {
        get => GetValue<VerticalAlignment>(VerticalContentAlignmentProperty);
        set => SetValue(VerticalContentAlignmentProperty, value);
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[ContentPresenter] GetVisualChildren called, _presentedElement={PresentedElementExists}", _presentedElement != null);
        if (_presentedElement != null)
        {
            yield return _presentedElement;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var count = _presentedElement != null ? 1 : 0;
        Log.Debug("[ContentPresenter] GetVisualChildCountForTraversal returning {ChildCount}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ContentPresenter] GetVisualChildAtForTraversal called with index={Index}", index);
        if (index == 0 && _presentedElement != null)
        {
            return _presentedElement;
        }

        Log.Error("[ContentPresenter] GetVisualChildAtForTraversal threw ArgumentOutOfRangeException for index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ContentPresenter] GetLogicalChildren called, _presentedElement={PresentedElementExists}", _presentedElement != null);
        if (_presentedElement != null)
        {
            yield return _presentedElement;
        }
    }

    internal void NotifyOwnerContentChanged()
    {
        Log.Debug("[ContentPresenter] NotifyOwnerContentChanged called");
        if (RefreshPresentedElement())
        {
            Log.Debug("[ContentPresenter] NotifyOwnerContentChanged triggering measure invalidation");
            InvalidateMeasure();
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ContentPresenter] OnDependencyPropertyChanged called for property={PropertyName}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);
        if (args.Property == ContentProperty ||
            args.Property == ContentTemplateProperty ||
            args.Property == ContentTemplateSelectorProperty ||
            args.Property == ContentSourceProperty)
        {
            Log.Debug("[ContentPresenter] Relevant property changed, refreshing source binding and presented element");
            RefreshSourceBinding();
            if (RefreshPresentedElement())
            {
                Log.Debug("[ContentPresenter] Presented element changed, invalidating measure");
                InvalidateMeasure();
            }
        }
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ContentPresenter] OnVisualParentChanged called, oldParent={OldParentType}, newParent={NewParentType}",
            oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnVisualParentChanged(oldParent, newParent);
        RefreshSourceBinding();
        if (RefreshPresentedElement())
        {
            Log.Debug("[ContentPresenter] Visual parent change triggered measure invalidation");
            InvalidateMeasure();
        }
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ContentPresenter] OnLogicalParentChanged called, oldParent={OldParentType}, newParent={NewParentType}",
            oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnLogicalParentChanged(oldParent, newParent);
        RefreshSourceBinding();
        if (RefreshPresentedElement())
        {
            Log.Debug("[ContentPresenter] Logical parent change triggered measure invalidation");
            InvalidateMeasure();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ContentPresenter] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        EnsureSourceBinding();
        if (_presentedElement is FrameworkElement element)
        {
            element.Measure(availableSize);
            var desiredSize = element.DesiredSize;
            Log.Debug("[ContentPresenter] MeasureOverride returning desiredSize={DesiredSize}", desiredSize);
            return desiredSize;
        }

        Log.Debug("[ContentPresenter] MeasureOverride returning Vector2.Zero (no presented element)");
        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ContentPresenter] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        EnsureSourceBinding();
        if (_presentedElement is FrameworkElement element)
        {
            var horizontalAlignment = ResolveEffectiveHorizontalContentAlignment();
            var verticalAlignment = ResolveEffectiveVerticalContentAlignment();
            var childWidth = ResolveAlignedSize(finalSize.X, element.DesiredSize.X, horizontalAlignment);
            var childHeight = ResolveAlignedSize(finalSize.Y, element.DesiredSize.Y, verticalAlignment);
            var childX = ResolveAlignedPosition(LayoutSlot.X, finalSize.X, childWidth, horizontalAlignment);
            var childY = ResolveAlignedPosition(LayoutSlot.Y, finalSize.Y, childHeight, verticalAlignment);
            Log.Debug("[ContentPresenter] ArrangeOverride arranging child at ({ChildX}, {ChildY}) size ({ChildWidth}, {ChildHeight})",
                childX, childY, childWidth, childHeight);
            element.Arrange(new LayoutRect(childX, childY, childWidth, childHeight));
        }

        Log.Debug("[ContentPresenter] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    private void RefreshSourceBinding()
    {
        Log.Debug("[ContentPresenter] RefreshSourceBinding called");
        EnsureSourceBinding();
    }

    private void EnsureSourceBinding()
    {
        Log.Debug("[ContentPresenter] EnsureSourceBinding called");
        var foundOwner = FindSourceOwner();
        if (ReferenceEquals(foundOwner, _sourceOwner))
        {
            Log.Debug("[ContentPresenter] EnsureSourceBinding early return - owner unchanged");
            return;
        }

        if (_sourceOwner != null)
        {
            Log.Debug("[ContentPresenter] Detaching from previous source owner");
            _sourceOwner.DependencyPropertyChanged -= OnSourceOwnerPropertyChanged;
            if (_sourceOwner is ContentControl oldContentControl)
            {
                oldContentControl.DetachContentPresenter(this);
            }
        }

        _sourceOwner = foundOwner;
        if (_sourceOwner != null)
        {
            Log.Debug("[ContentPresenter] Attaching to new source owner of type {OwnerType}", _sourceOwner.GetType().Name);
            _sourceOwner.DependencyPropertyChanged += OnSourceOwnerPropertyChanged;
            if (_sourceOwner is ContentControl contentControl && string.Equals(ContentSource, "Content", StringComparison.Ordinal))
            {
                contentControl.AttachContentPresenter(this);
            }
        }
        else
        {
            Log.Debug("[ContentPresenter] No source owner found");
        }

        RefreshPresentedElement();
    }

    private void OnSourceOwnerPropertyChanged(object? sender, DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ContentPresenter] OnSourceOwnerPropertyChanged called for property={PropertyName}", args.Property?.Name);
        if (!IsSourceOwnerPropertyRelevant(args.Property))
        {
            Log.Debug("[ContentPresenter] Property {PropertyName} not relevant, early return", args.Property?.Name);
            return;
        }

        var rebuiltPresentedElement = RefreshPresentedElement();
        if (rebuiltPresentedElement)
        {
            Log.Information("[ContentPresenter] Presented element rebuilt, invalidating measure");
            InvalidateMeasure();
            return;
        }

        var refreshedFallbackText = TryRefreshFallbackTextStyling(args.Property);
        if (refreshedFallbackText)
        {
            Log.Debug("[ContentPresenter] Fallback text styling refreshed");
            if (!IsForegroundProperty(args.Property))
            {
                Log.Debug("[ContentPresenter] Invalidating measure and visual for non-foreground property");
                InvalidateMeasure();
                InvalidateVisual();
            }

            return;
        }

        if (IsContentAlignmentProperty(args.Property))
        {
            Log.Debug("[ContentPresenter] Content alignment property changed, invalidating arrange");
            InvalidateArrange();
        }
    }

    private bool RefreshPresentedElement()
    {
        Log.Debug("[ContentPresenter] RefreshPresentedElement called");
        var content = ResolveEffectiveContent();
        var template = ResolveEffectiveTemplate();
        var selector = ResolveEffectiveTemplateSelector();
        Log.Debug("[ContentPresenter] RefreshPresentedElement resolved content={HasContent}, template={HasTemplate}, selector={HasSelector}",
            content != null, template != null, selector != null);

        if (_hasEffectivePresentationState &&
            Equals(_lastEffectiveContent, content) &&
            ReferenceEquals(_lastEffectiveTemplate, template) &&
            ReferenceEquals(_lastEffectiveTemplateSelector, selector))
        {
            Log.Debug("[ContentPresenter] RefreshPresentedElement early return - presentation state unchanged");
            return false;
        }

        var selectedTemplate = DataTemplateResolver.ResolveTemplateForContent(
            this,
            content,
            template,
            selector,
            this);
        Log.Debug("[ContentPresenter] DataTemplateResolver returned template={TemplateType}", selectedTemplate?.GetType().Name);

        var built = BuildContentElement(content, selectedTemplate);
        if (ReferenceEquals(_presentedElement, built))
        {
            Log.Debug("[ContentPresenter] Built element same as existing, caching state and returning false");
            CacheEffectivePresentationState(content, template, selector);
            return false;
        }

        if (_presentedElement != null)
        {
            Log.Debug("[ContentPresenter] Detaching old presented element");
            _presentedElement.SetVisualParent(null);
            _presentedElement.SetLogicalParent(null);
        }

        _presentedElement = built;
        if (_presentedElement != null)
        {
            Log.Debug("[ContentPresenter] Attaching new presented element of type {ElementType}", _presentedElement.GetType().Name);
            _presentedElement.SetVisualParent(this);
            _presentedElement.SetLogicalParent(this);
        }

        CacheEffectivePresentationState(content, template, selector);
        Log.Information("[ContentPresenter] Presented element changed, returning true");
        return true;
    }

    private void CacheEffectivePresentationState(object? content, DataTemplate? template, DataTemplateSelector? selector)
    {
        Log.Debug("[ContentPresenter] CacheEffectivePresentationState caching content={HasContent}, template={HasTemplate}, selector={HasSelector}",
            content != null, template != null, selector != null);
        _lastEffectiveContent = content;
        _lastEffectiveTemplate = template;
        _lastEffectiveTemplateSelector = selector;
        _hasEffectivePresentationState = true;
    }

    private bool IsSourceOwnerPropertyRelevant(DependencyProperty property)
    {
        var contentSource = ContentSource;
        if (string.IsNullOrEmpty(contentSource))
        {
            contentSource = "Content";
            Log.Debug("[ContentPresenter] IsSourceOwnerPropertyRelevant using default ContentSource");
        }

        if (!HasLocalValue(ContentProperty) &&
            string.Equals(property.Name, contentSource, StringComparison.Ordinal))
        {
            Log.Debug("[ContentPresenter] IsSourceOwnerPropertyRelevant returning true for Content property match");
            return true;
        }

        if (!HasLocalValue(ContentTemplateProperty) &&
            string.Equals(property.Name, contentSource + "Template", StringComparison.Ordinal))
        {
            Log.Debug("[ContentPresenter] IsSourceOwnerPropertyRelevant returning true for ContentTemplate property match");
            return true;
        }

        if (!HasLocalValue(ContentTemplateSelectorProperty) &&
            string.Equals(property.Name, contentSource + "TemplateSelector", StringComparison.Ordinal))
        {
            Log.Debug("[ContentPresenter] IsSourceOwnerPropertyRelevant returning true for ContentTemplateSelector property match");
            return true;
        }

        if (string.Equals(property.Name, nameof(FrameworkElement.FontFamily), StringComparison.Ordinal) ||
            string.Equals(property.Name, nameof(FrameworkElement.FontSize), StringComparison.Ordinal) ||
            string.Equals(property.Name, nameof(FrameworkElement.FontWeight), StringComparison.Ordinal) ||
            string.Equals(property.Name, nameof(FrameworkElement.FontStyle), StringComparison.Ordinal) ||
            string.Equals(property.Name, nameof(Control.Foreground), StringComparison.Ordinal) ||
            string.Equals(property.Name, nameof(Control.HorizontalContentAlignment), StringComparison.Ordinal) ||
            string.Equals(property.Name, nameof(Control.VerticalContentAlignment), StringComparison.Ordinal))
        {
            Log.Debug("[ContentPresenter] IsSourceOwnerPropertyRelevant returning true for framework property match");
            return true;
        }

        Log.Debug("[ContentPresenter] IsSourceOwnerPropertyRelevant returning false");
        return false;
    }

    private object? ResolveEffectiveContent()
    {
        Log.Debug("[ContentPresenter] ResolveEffectiveContent called");
        if (HasLocalValue(ContentProperty))
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveContent returning local Content value");
            return Content;
        }

        if (_sourceOwner == null)
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveContent no source owner, returning Content");
            return Content;
        }

        var property = FindReadableProperty(_sourceOwner.GetType(), ContentSource);
        Log.Debug("[ContentPresenter] ResolveEffectiveContent found property={PropertyName}", property?.Name);
        return property?.GetValue(_sourceOwner);
    }

    private DataTemplate? ResolveEffectiveTemplate()
    {
        Log.Debug("[ContentPresenter] ResolveEffectiveTemplate called");
        if (HasLocalValue(ContentTemplateProperty))
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveTemplate returning local ContentTemplate value");
            return ContentTemplate;
        }

        if (_sourceOwner == null)
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveTemplate no source owner, returning ContentTemplate");
            return ContentTemplate;
        }

        var templatePropertyName = ContentSource + "Template";
        var property = FindReadableProperty(_sourceOwner.GetType(), templatePropertyName);
        Log.Debug("[ContentPresenter] ResolveEffectiveTemplate looking for property={PropertyName}", templatePropertyName);
        if (property?.PropertyType == typeof(DataTemplate))
        {
            var value = property.GetValue(_sourceOwner) as DataTemplate;
            Log.Debug("[ContentPresenter] ResolveEffectiveTemplate returning template from source owner");
            return value;
        }

        Log.Debug("[ContentPresenter] ResolveEffectiveTemplate falling back to local ContentTemplate");
        return ContentTemplate;
    }

    private DataTemplateSelector? ResolveEffectiveTemplateSelector()
    {
        Log.Debug("[ContentPresenter] ResolveEffectiveTemplateSelector called");
        if (HasLocalValue(ContentTemplateSelectorProperty))
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveTemplateSelector returning local value");
            return ContentTemplateSelector;
        }

        if (_sourceOwner == null)
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveTemplateSelector no source owner, returning local value");
            return ContentTemplateSelector;
        }

        var selectorPropertyName = ContentSource + "TemplateSelector";
        var property = FindReadableProperty(_sourceOwner.GetType(), selectorPropertyName);
        Log.Debug("[ContentPresenter] ResolveEffectiveTemplateSelector looking for property={PropertyName}", selectorPropertyName);
        if (property?.PropertyType == typeof(DataTemplateSelector))
        {
            var value = property.GetValue(_sourceOwner) as DataTemplateSelector;
            Log.Debug("[ContentPresenter] ResolveEffectiveTemplateSelector returning selector from source owner");
            return value;
        }

        Log.Debug("[ContentPresenter] ResolveEffectiveTemplateSelector falling back to local value");
        return ContentTemplateSelector;
    }

    private UIElement? BuildContentElement(object? content, DataTemplate? template)
    {
        Log.Debug("[ContentPresenter] BuildContentElement called with content={ContentType}, template={HasTemplate}",
            content?.GetType().Name ?? "null", template != null);

        if (content is UIElement uiElement)
        {
            Log.Debug("[ContentPresenter] BuildContentElement content is UIElement, checking for cycle");
            if (WouldCreatePresentationCycle(uiElement))
            {
                Log.Warning("[ContentPresenter] BuildContentElement detected presentation cycle, returning cycle guard label");
                return BuildCycleGuardLabel(content);
            }

            Log.Debug("[ContentPresenter] BuildContentElement returning UIElement directly");
            return uiElement;
        }

        if (template != null)
        {
            Log.Debug("[ContentPresenter] BuildContentElement building from template");
            var built = template.Build(content, this);
            if (built != null && WouldCreatePresentationCycle(built))
            {
                Log.Warning("[ContentPresenter] BuildContentElement template result would create cycle, returning guard label");
                return BuildCycleGuardLabel(content);
            }

            Log.Debug("[ContentPresenter] BuildContentElement returning template-built element");
            return built;
        }

        if (content != null)
        {
            Log.Debug("[ContentPresenter] BuildContentElement no template, checking for access key recognition");
            if (RecognizesAccessKey)
            {
                Log.Debug("[ContentPresenter] BuildContentElement creating AccessText");
                var accessText = new AccessText
                {
                    Text = content.ToString() ?? string.Empty
                };

                ApplyFallbackTextBlockStyling(accessText, changedProperty: null);
                return accessText;
            }

            Log.Debug("[ContentPresenter] BuildContentElement creating Label");
            var label = new Label
            {
                Content = content.ToString() ?? string.Empty
            };
            ApplyFallbackLabelStyling(label, changedProperty: null);
            return label;
        }

        Log.Debug("[ContentPresenter] BuildContentElement returning null (no content)");
        return null;
    }

    internal UIElement? ResolveAccessKeyTarget()
    {
        Log.Debug("[ContentPresenter] ResolveAccessKeyTarget called");
        if (_sourceOwner is Label label)
        {
            Log.Debug("[ContentPresenter] ResolveAccessKeyTarget source owner is Label, delegating");
            return label.ResolveAccessKeyTarget();
        }

        if (_sourceOwner is FrameworkElement frameworkElement &&
            frameworkElement.RecognizesAccessKey)
        {
            Log.Debug("[ContentPresenter] ResolveAccessKeyTarget found FrameworkElement with access key recognition");
            return frameworkElement;
        }

        Log.Debug("[ContentPresenter] ResolveAccessKeyTarget returning null");
        return null;
    }

    private bool TryRefreshFallbackTextStyling(DependencyProperty? changedProperty = null)
    {
        Log.Debug("[ContentPresenter] TryRefreshFallbackTextStyling called");
        var content = ResolveEffectiveContent();
        if (content == null || content is UIElement)
        {
            Log.Debug("[ContentPresenter] TryRefreshFallbackTextStyling early return - no content or is UIElement");
            return false;
        }

        if (ResolveEffectiveTemplate() != null)
        {
            Log.Debug("[ContentPresenter] TryRefreshFallbackTextStyling early return - has template");
            return false;
        }

        if (_presentedElement is Label label && !RecognizesAccessKey)
        {
            Log.Debug("[ContentPresenter] TryRefreshFallbackTextStyling applying label styling");
            ApplyFallbackLabelStyling(label, changedProperty);
            return true;
        }

        if (_presentedElement is TextBlock textBlock && RecognizesAccessKey)
        {
            Log.Debug("[ContentPresenter] TryRefreshFallbackTextStyling applying text block styling");
            ApplyFallbackTextBlockStyling(textBlock, changedProperty);
            return true;
        }

        Log.Debug("[ContentPresenter] TryRefreshFallbackTextStyling returning false");
        return false;
    }

    private void ApplyFallbackLabelStyling(Label label, DependencyProperty? changedProperty)
    {
        Log.Debug("[ContentPresenter] ApplyFallbackLabelStyling called, changedProperty={PropertyName}", changedProperty?.Name);
        if (IsForegroundProperty(changedProperty))
        {
            Log.Debug("[ContentPresenter] ApplyFallbackLabelStyling handling foreground property");
            if (_sourceOwner != null && TryGetOwnerPropertyValue<Color>(_sourceOwner, nameof(Control.Foreground), out var foregroundOnly))
            {
                Log.Debug("[ContentPresenter] ApplyFallbackLabelStyling applying foreground from owner");
                ApplyFallbackLabelAssignment(
                    label,
                    "Foreground",
                    static currentLabel => currentLabel.Foreground,
                    static (currentLabel, value) => currentLabel.Foreground = value,
                    foregroundOnly);
            }

            return;
        }

        if (_sourceOwner is FrameworkElement frameworkElement)
        {
            Log.Debug("[ContentPresenter] ApplyFallbackLabelStyling applying font properties from framework element");
            ApplyFallbackLabelAssignment(
                label,
                "FontFamily",
                static currentLabel => currentLabel.FontFamily,
                static (currentLabel, value) => currentLabel.FontFamily = value,
                frameworkElement.FontFamily);
            ApplyFallbackLabelAssignment(
                label,
                "FontSize",
                static currentLabel => currentLabel.FontSize,
                static (currentLabel, value) => currentLabel.FontSize = value,
                frameworkElement.FontSize);
            ApplyFallbackLabelAssignment(
                label,
                "FontWeight",
                static currentLabel => currentLabel.FontWeight,
                static (currentLabel, value) => currentLabel.FontWeight = value,
                frameworkElement.FontWeight);
            ApplyFallbackLabelAssignment(
                label,
                "FontStyle",
                static currentLabel => currentLabel.FontStyle,
                static (currentLabel, value) => currentLabel.FontStyle = value,
                frameworkElement.FontStyle);
        }

        if (_sourceOwner != null && TryGetOwnerPropertyValue<Color>(_sourceOwner, nameof(Control.Foreground), out var foreground))
        {
            Log.Debug("[ContentPresenter] ApplyFallbackLabelStyling applying foreground from owner");
            ApplyFallbackLabelAssignment(
                label,
                "Foreground",
                static currentLabel => currentLabel.Foreground,
                static (currentLabel, value) => currentLabel.Foreground = value,
                foreground);
        }
    }

    private void ApplyFallbackTextBlockStyling(TextBlock textBlock, DependencyProperty? changedProperty)
    {
        Log.Debug("[ContentPresenter] ApplyFallbackTextBlockStyling called, changedProperty={PropertyName}", changedProperty?.Name);
        if (IsForegroundProperty(changedProperty))
        {
            Log.Debug("[ContentPresenter] ApplyFallbackTextBlockStyling handling foreground property");
            if (_sourceOwner != null && TryGetOwnerPropertyValue<Color>(_sourceOwner, nameof(Control.Foreground), out var foregroundOnly))
            {
                Log.Debug("[ContentPresenter] ApplyFallbackTextBlockStyling applying foreground from owner");
                ApplyFallbackTextBlockAssignment(
                    textBlock,
                    nameof(Control.Foreground),
                    static currentTextBlock => currentTextBlock.Foreground,
                    static (currentTextBlock, value) => currentTextBlock.Foreground = value,
                    foregroundOnly);
            }

            return;
        }

        if (_sourceOwner is FrameworkElement frameworkElement)
        {
            Log.Debug("[ContentPresenter] ApplyFallbackTextBlockStyling applying font properties from framework element");
            ApplyFallbackTextBlockAssignment(
                textBlock,
                nameof(FrameworkElement.FontFamily),
                static currentTextBlock => currentTextBlock.FontFamily,
                static (currentTextBlock, value) => currentTextBlock.FontFamily = value,
                frameworkElement.FontFamily);
            ApplyFallbackTextBlockAssignment(
                textBlock,
                nameof(FrameworkElement.FontSize),
                static currentTextBlock => currentTextBlock.FontSize,
                static (currentTextBlock, value) => currentTextBlock.FontSize = value,
                frameworkElement.FontSize);
            ApplyFallbackTextBlockAssignment(
                textBlock,
                nameof(FrameworkElement.FontWeight),
                static currentTextBlock => currentTextBlock.FontWeight,
                static (currentTextBlock, value) => currentTextBlock.FontWeight = value,
                frameworkElement.FontWeight);
            ApplyFallbackTextBlockAssignment(
                textBlock,
                nameof(FrameworkElement.FontStyle),
                static currentTextBlock => currentTextBlock.FontStyle,
                static (currentTextBlock, value) => currentTextBlock.FontStyle = value,
                frameworkElement.FontStyle);
        }

        if (_sourceOwner != null && TryGetOwnerPropertyValue<Color>(_sourceOwner, nameof(Control.Foreground), out var foreground))
        {
            Log.Debug("[ContentPresenter] ApplyFallbackTextBlockStyling applying foreground from owner");
            ApplyFallbackTextBlockAssignment(
                textBlock,
                nameof(Control.Foreground),
                static currentTextBlock => currentTextBlock.Foreground,
                static (currentTextBlock, value) => currentTextBlock.Foreground = value,
                foreground);
        }
    }

    private static bool IsForegroundProperty(DependencyProperty? property)
    {
        var result = property != null &&
               string.Equals(property.Name, nameof(Control.Foreground), StringComparison.Ordinal);
        Log.Debug("[ContentPresenter] IsForegroundProperty returning {Result} for property={PropertyName}", result, property?.Name);
        return result;
    }

    private void ApplyFallbackLabelAssignment<TValue>(
        Label label,
        string propertyName,
        Func<Label, TValue> getter,
        Action<Label, TValue> setter,
        TValue value)
    {
        Log.Debug("[ContentPresenter] ApplyFallbackLabelAssignment called for property={PropertyName}", propertyName);
        setter(label, value);
    }

    private void ApplyFallbackTextBlockAssignment<TValue>(
        TextBlock textBlock,
        string propertyName,
        Func<TextBlock, TValue> getter,
        Action<TextBlock, TValue> setter,
        TValue value)
    {
        Log.Debug("[ContentPresenter] ApplyFallbackTextBlockAssignment called for property={PropertyName}", propertyName);
        setter(textBlock, value);
    }

    private static bool TryGetOwnerPropertyValue<TValue>(DependencyObject owner, string propertyName, out TValue value)
    {
        Log.Debug("[ContentPresenter] TryGetOwnerPropertyValue called for property={PropertyName}", propertyName);
        var property = FindReadableProperty(owner.GetType(), propertyName);
        if (property?.PropertyType == typeof(TValue))
        {
            var resolved = property.GetValue(owner);
            if (resolved is TValue typed)
            {
                value = typed;
                Log.Debug("[ContentPresenter] TryGetOwnerPropertyValue succeeded, returning true");
                return true;
            }
        }

        Log.Debug("[ContentPresenter] TryGetOwnerPropertyValue returning false");
        value = default!;
        return false;
    }

    private bool WouldCreatePresentationCycle(UIElement candidate)
    {
        Log.Debug("[ContentPresenter] WouldCreatePresentationCycle called with candidate={CandidateType}", candidate.GetType().Name);
        // Reusing the currently presented element is valid; this happens during
        // refresh passes where content did not materially change.
        if (ReferenceEquals(candidate, _presentedElement))
        {
            Log.Debug("[ContentPresenter] WouldCreatePresentationCycle returning false - candidate is current presented element");
            return false;
        }

        if (ReferenceEquals(candidate, this))
        {
            Log.Warning("[ContentPresenter] WouldCreatePresentationCycle detected self-reference");
            return true;
        }

        for (UIElement? current = this; current != null; current = current.LogicalParent ?? current.VisualParent)
        {
            if (ReferenceEquals(current, candidate))
            {
                Log.Warning("[ContentPresenter] WouldCreatePresentationCycle detected cycle via logical/visual parent chain");
                return true;
            }
        }

        for (UIElement? current = candidate; current != null; current = current.LogicalParent ?? current.VisualParent)
        {
            if (ReferenceEquals(current, this))
            {
                Log.Warning("[ContentPresenter] WouldCreatePresentationCycle detected cycle in candidate's parent chain");
                return true;
            }
        }

        Log.Debug("[ContentPresenter] WouldCreatePresentationCycle returning false - no cycle detected");
        return false;
    }

    private static Label BuildCycleGuardLabel(object? content)
    {
        var contentType = content?.GetType().Name ?? "null";
        Log.Information("[ContentPresenter] BuildCycleGuardLabel creating cycle guard label for contentType={ContentType}", contentType);
        return new Label { Content = $"ContentPresenter cycle guard ({contentType})" };
    }

    private DependencyObject? FindSourceOwner()
    {
        Log.Debug("[ContentPresenter] FindSourceOwner called");
        for (var current = LogicalParent ?? VisualParent; current != null; current = current.LogicalParent ?? current.VisualParent)
        {
            if (current is not DependencyObject dependencyObject)
            {
                continue;
            }

            var property = FindReadableProperty(current.GetType(), ContentSource);
            if (property != null)
            {
                try
                {
                    var value = property.GetValue(current);
                    if (ReferenceEquals(value, this))
                    {
                        // Avoid self-owner cycles (for example host.Content == this presenter).
                        Log.Debug("[ContentPresenter] FindSourceOwner skipping self-owner reference");
                        continue;
                    }

                    Log.Debug("[ContentPresenter] FindSourceOwner found owner of type {OwnerType}", current.GetType().Name);
                    return dependencyObject;
                }
                catch (Exception ex)
                {
                    // Ignore reflective getter failures and continue owner probing.
                    Log.Warning(ex, "[ContentPresenter] FindSourceOwner property getter threw exception, continuing search");
                }
            }
        }

        Log.Debug("[ContentPresenter] FindSourceOwner returning null - no owner found");
        return null;
    }

    private static PropertyInfo? FindReadableProperty(Type type, string propertyName)
    {
        Log.Debug("[ContentPresenter] FindReadableProperty called for type={TypeName}, property={PropertyName}", type.Name, propertyName);
        for (var current = type; current != null; current = current.BaseType)
        {
            var direct = current.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            for (var i = 0; i < direct.Length; i++)
            {
                var property = direct[i];
                if (!string.Equals(property.Name, propertyName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (property.GetIndexParameters().Length != 0)
                {
                    Log.Debug("[ContentPresenter] FindReadableProperty skipping indexed property");
                    continue;
                }

                if (property.GetMethod == null)
                {
                    Log.Debug("[ContentPresenter] FindReadableProperty skipping property with no getter");
                    continue;
                }

                Log.Debug("[ContentPresenter] FindReadableProperty found property");
                return property;
            }
        }

        Log.Debug("[ContentPresenter] FindReadableProperty returning null - property not found");
        return null;
    }

    private HorizontalAlignment ResolveEffectiveHorizontalContentAlignment()
    {
        Log.Debug("[ContentPresenter] ResolveEffectiveHorizontalContentAlignment called");
        if (HasLocalValue(HorizontalContentAlignmentProperty))
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveHorizontalContentAlignment returning local value");
            return HorizontalContentAlignment;
        }

        if (_sourceOwner is Control control)
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveHorizontalContentAlignment returning from source owner control");
            return control.HorizontalContentAlignment;
        }

        Log.Debug("[ContentPresenter] ResolveEffectiveHorizontalContentAlignment returning default");
        return HorizontalContentAlignment;
    }

    private VerticalAlignment ResolveEffectiveVerticalContentAlignment()
    {
        Log.Debug("[ContentPresenter] ResolveEffectiveVerticalContentAlignment called");
        if (HasLocalValue(VerticalContentAlignmentProperty))
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveVerticalContentAlignment returning local value");
            return VerticalContentAlignment;
        }

        if (_sourceOwner is Control control)
        {
            Log.Debug("[ContentPresenter] ResolveEffectiveVerticalContentAlignment returning from source owner control");
            return control.VerticalContentAlignment;
        }

        Log.Debug("[ContentPresenter] ResolveEffectiveVerticalContentAlignment returning default");
        return VerticalContentAlignment;
    }

    private static float ResolveAlignedSize(float available, float desired, HorizontalAlignment alignment)
    {
        Log.Debug("[ContentPresenter] ResolveAlignedSize called with available={Available}, desired={Desired}, alignment={Alignment}",
            available, desired, alignment);
        if (alignment == HorizontalAlignment.Stretch)
        {
            Log.Debug("[ContentPresenter] ResolveAlignedSize returning available={Available} for Stretch alignment", available);
            return available;
        }

        var result = MathF.Min(available, desired);
        Log.Debug("[ContentPresenter] ResolveAlignedSize returning min={Result}", result);
        return result;
    }

    private static float ResolveAlignedSize(float available, float desired, VerticalAlignment alignment)
    {
        Log.Debug("[ContentPresenter] ResolveAlignedSize called with available={Available}, desired={Desired}, alignment={Alignment}",
            available, desired, alignment);
        if (alignment == VerticalAlignment.Stretch)
        {
            Log.Debug("[ContentPresenter] ResolveAlignedSize returning available={Available} for Stretch alignment", available);
            return available;
        }

        var result = MathF.Min(available, desired);
        Log.Debug("[ContentPresenter] ResolveAlignedSize returning min={Result}", result);
        return result;
    }

    private static float ResolveAlignedPosition(float start, float available, float size, HorizontalAlignment alignment)
    {
        var result = alignment switch
        {
            HorizontalAlignment.Center => start + ((available - size) / 2f),
            HorizontalAlignment.Right => start + (available - size),
            _ => start
        };
        Log.Debug("[ContentPresenter] ResolveAlignedPosition returning {Result} for alignment={Alignment}", result, alignment);
        return result;
    }

    private static float ResolveAlignedPosition(float start, float available, float size, VerticalAlignment alignment)
    {
        var result = alignment switch
        {
            VerticalAlignment.Center => start + ((available - size) / 2f),
            VerticalAlignment.Bottom => start + (available - size),
            _ => start
        };
        Log.Debug("[ContentPresenter] ResolveAlignedPosition returning {Result} for alignment={Alignment}", result, alignment);
        return result;
    }

    private static bool IsContentAlignmentProperty(DependencyProperty property)
    {
        var result = string.Equals(property.Name, nameof(Control.HorizontalContentAlignment), StringComparison.Ordinal) ||
               string.Equals(property.Name, nameof(Control.VerticalContentAlignment), StringComparison.Ordinal);
        Log.Debug("[ContentPresenter] IsContentAlignmentProperty returning {Result} for property={PropertyName}", result, property.Name);
        return result;
    }
}

public class ItemsPresenter : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ItemsPresenter>();

    private static readonly bool EnableItemsPresenterTrace = false;
    private ItemsControl? _itemsOwner;
    private ItemsControl? _explicitItemsOwner;

    internal void SetExplicitItemsOwner(ItemsControl? owner)
    {
        Log.Debug("[ItemsPresenter] SetExplicitItemsOwner called with owner={OwnerType}", owner?.GetType().Name ?? "null");
        if (ReferenceEquals(_explicitItemsOwner, owner))
        {
            Log.Debug("[ItemsPresenter] SetExplicitItemsOwner early return - owner unchanged");
            return;
        }

        _explicitItemsOwner = owner;
        Log.Debug("[ItemsPresenter] SetExplicitItemsOwner updated explicit owner, refreshing owner");
        RefreshOwner();
    }

    internal bool TryGetItemContainersForHitTest(out IReadOnlyList<UIElement> containers)
    {
        Log.Debug("[ItemsPresenter] TryGetItemContainersForHitTest called");
        EnsureOwner();
        if (_itemsOwner == null)
        {
            Log.Debug("[ItemsPresenter] TryGetItemContainersForHitTest returning false - no items owner");
            containers = Array.Empty<UIElement>();
            return false;
        }

        containers = _itemsOwner.GetItemContainersForPresenter();
        Log.Debug("[ItemsPresenter] TryGetItemContainersForHitTest returning true with {Count} containers", containers.Count);
        return true;
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[ItemsPresenter] GetVisualChildren called, _itemsOwner={HasOwner}", _itemsOwner != null);
        if (_itemsOwner == null)
        {
            yield break;
        }

        foreach (var child in _itemsOwner.GetItemContainersForPresenter())
        {
            yield return child;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[ItemsPresenter] GetVisualChildCountForTraversal called");
        EnsureOwner();
        var count = _itemsOwner?.GetItemContainersForPresenter().Count ?? 0;
        Log.Debug("[ItemsPresenter] GetVisualChildCountForTraversal returning {Count}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ItemsPresenter] GetVisualChildAtForTraversal called with index={Index}", index);
        EnsureOwner();
        var items = _itemsOwner?.GetItemContainersForPresenter();
        if (items != null && (uint)index < (uint)items.Count)
        {
            var child = items[index];
            Log.Debug("[ItemsPresenter] GetVisualChildAtForTraversal returning child");
            return child;
        }

        Log.Error("[ItemsPresenter] GetVisualChildAtForTraversal threw ArgumentOutOfRangeException for index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ItemsPresenter] GetLogicalChildren called, _itemsOwner={HasOwner}", _itemsOwner != null);
        if (_itemsOwner == null)
        {
            yield break;
        }

        foreach (var child in _itemsOwner.GetItemContainersForPresenter())
        {
            yield return child;
        }
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ItemsPresenter] OnVisualParentChanged called");
        base.OnVisualParentChanged(oldParent, newParent);
        RefreshOwner();
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ItemsPresenter] OnLogicalParentChanged called");
        base.OnLogicalParentChanged(oldParent, newParent);
        RefreshOwner();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ItemsPresenter] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        EnsureOwner();
        if (_itemsOwner == null)
        {
            Log.Debug("[ItemsPresenter] MeasureOverride early return - no items owner");
            return Vector2.Zero;
        }

        Log.Information("[ItemsPresenter] MeasureOverride starting for owner={OwnerType} with {ItemCount} items",
            _itemsOwner.GetType().Name, _itemsOwner.GetItemContainersForPresenter().Count);

        var desired = Vector2.Zero;
        foreach (var child in _itemsOwner.GetItemContainersForPresenter())
        {
            if (child is not FrameworkElement element)
            {
                continue;
            }

            element.Measure(availableSize);
            desired.X = MathF.Max(desired.X, element.DesiredSize.X);
            desired.Y += element.DesiredSize.Y;
        }

        Log.Information("[ItemsPresenter] MeasureOverride completed with desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ItemsPresenter] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        EnsureOwner();
        if (_itemsOwner == null)
        {
            Log.Debug("[ItemsPresenter] ArrangeOverride early return - no items owner");
            return finalSize;
        }

        Log.Information("[ItemsPresenter] ArrangeOverride starting for owner={OwnerType} with {ItemCount} items",
            _itemsOwner.GetType().Name, _itemsOwner.GetItemContainersForPresenter().Count);

        var y = LayoutSlot.Y;
        foreach (var child in _itemsOwner.GetItemContainersForPresenter())
        {
            if (child is not FrameworkElement element)
            {
                continue;
            }

            var height = element.DesiredSize.Y;
            element.Arrange(new LayoutRect(LayoutSlot.X, y, finalSize.X, height));
            y += height;
        }

        Log.Information("[ItemsPresenter] ArrangeOverride completed");
        return finalSize;
    }

    private void RefreshOwner()
    {
        Log.Debug("[ItemsPresenter] RefreshOwner called");
        EnsureOwner(force: true);
    }

    private void EnsureOwner(bool force = false)
    {
        Log.Debug("[ItemsPresenter] EnsureOwner called with force={Force}", force);
        var foundOwner = _explicitItemsOwner ?? FindItemsOwner();
        if (!force && ReferenceEquals(foundOwner, _itemsOwner))
        {
            Log.Debug("[ItemsPresenter] EnsureOwner early return - owner unchanged and not forcing");
            return;
        }

        if (_itemsOwner != null)
        {
            Log.Debug("[ItemsPresenter] Detaching from previous items owner");
            _itemsOwner.DetachItemsHost(this);
            _itemsOwner = null;
        }

        _itemsOwner = foundOwner;
        _itemsOwner?.AttachItemsHost(this);
        Log.Debug("[ItemsPresenter] EnsureOwner attached to new owner, invalidating measure");
        InvalidateMeasure();
    }

    private ItemsControl? FindItemsOwner()
    {
        Log.Debug("[ItemsPresenter] FindItemsOwner called");
        for (var current = LogicalParent ?? VisualParent; current != null; current = current.LogicalParent ?? current.VisualParent)
        {
            if (current is ItemsControl itemsControl)
            {
                Log.Debug("[ItemsPresenter] FindItemsOwner found ItemsControl of type {Type}", itemsControl.GetType().Name);
                return itemsControl;
            }
        }

        Log.Debug("[ItemsPresenter] FindItemsOwner returning null - no ItemsControl found");
        return null;
    }

    private void Trace(string message)
    {
        if (!EnableItemsPresenterTrace)
        {
            return;
        }

        Console.WriteLine($"[ItemsPresenter#{GetHashCode():X8}] t={Environment.TickCount64} {message}");
    }
}

public class HeaderedContentControl : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<HeaderedContentControl>();

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(object),
            typeof(HeaderedContentControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HeaderTemplateProperty =
        DependencyProperty.Register(
            nameof(HeaderTemplate),
            typeof(DataTemplate),
            typeof(HeaderedContentControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HeaderTemplateSelectorProperty =
        DependencyProperty.Register(
            nameof(HeaderTemplateSelector),
            typeof(DataTemplateSelector),
            typeof(HeaderedContentControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public DataTemplate? HeaderTemplate
    {
        get => GetValue<DataTemplate>(HeaderTemplateProperty);
        set => SetValue(HeaderTemplateProperty, value);
    }

    public DataTemplateSelector? HeaderTemplateSelector
    {
        get => GetValue<DataTemplateSelector>(HeaderTemplateSelectorProperty);
        set => SetValue(HeaderTemplateSelectorProperty, value);
    }
}

public class HeaderedItemsControl : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<HeaderedItemsControl>();

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(object),
            typeof(HeaderedItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HeaderTemplateProperty =
        DependencyProperty.Register(
            nameof(HeaderTemplate),
            typeof(DataTemplate),
            typeof(HeaderedItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HeaderTemplateSelectorProperty =
        DependencyProperty.Register(
            nameof(HeaderTemplateSelector),
            typeof(DataTemplateSelector),
            typeof(HeaderedItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    private UIElement? _headerElement;

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    public DataTemplate? HeaderTemplate
    {
        get => GetValue<DataTemplate>(HeaderTemplateProperty);
        set => SetValue(HeaderTemplateProperty, value);
    }

    public DataTemplateSelector? HeaderTemplateSelector
    {
        get => GetValue<DataTemplateSelector>(HeaderTemplateSelectorProperty);
        set => SetValue(HeaderTemplateSelectorProperty, value);
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[HeaderedItemsControl] GetVisualChildren called");
        foreach (var child in base.GetVisualChildren())
        {
            yield return child;
        }

        if (_headerElement != null)
        {
            Log.Debug("[HeaderedItemsControl] GetVisualChildren returning header element");
            yield return _headerElement;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var count = base.GetVisualChildCountForTraversal() + (_headerElement != null ? 1 : 0);
        Log.Debug("[HeaderedItemsControl] GetVisualChildCountForTraversal returning {Count}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[HeaderedItemsControl] GetVisualChildAtForTraversal called with index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            var child = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[HeaderedItemsControl] GetVisualChildAtForTraversal returning base child");
            return child;
        }

        if (index == baseCount && _headerElement != null)
        {
            Log.Debug("[HeaderedItemsControl] GetVisualChildAtForTraversal returning header element");
            return _headerElement;
        }

        Log.Error("[HeaderedItemsControl] GetVisualChildAtForTraversal threw ArgumentOutOfRangeException for index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[HeaderedItemsControl] GetLogicalChildren called");
        foreach (var child in base.GetLogicalChildren())
        {
            yield return child;
        }

        if (_headerElement != null)
        {
            Log.Debug("[HeaderedItemsControl] GetLogicalChildren returning header element");
            yield return _headerElement;
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[HeaderedItemsControl] OnDependencyPropertyChanged called for property={PropertyName}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);
        if (args.Property == HeaderProperty ||
            args.Property == HeaderTemplateProperty ||
            args.Property == HeaderTemplateSelectorProperty)
        {
            Log.Information("[HeaderedItemsControl] Header-related property changed, updating header element and invalidating measure");
            UpdateHeaderElement();
            InvalidateMeasure();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[HeaderedItemsControl] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        if (_headerElement is FrameworkElement header)
        {
            header.Measure(availableSize);
            desired.X = MathF.Max(desired.X, header.DesiredSize.X);
            desired.Y += header.DesiredSize.Y;
            Log.Debug("[HeaderedItemsControl] MeasureOverride measured header, new desired={Desired}", desired);
        }

        Log.Debug("[HeaderedItemsControl] MeasureOverride returning desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[HeaderedItemsControl] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var arranged = base.ArrangeOverride(finalSize);
        if (_headerElement is FrameworkElement header)
        {
            var headerHeight = header.DesiredSize.Y;
            header.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, headerHeight));

            var offset = headerHeight;
            foreach (var child in GetItemContainersForPresenter())
            {
                if (child is FrameworkElement element)
                {
                    var rect = element.LayoutSlot;
                    element.Arrange(new LayoutRect(rect.X, rect.Y + offset, rect.Width, rect.Height));
                }
            }

            Log.Debug("[HeaderedItemsControl] ArrangeOverride arranged header and items with offset={Offset}", offset);
        }

        Log.Debug("[HeaderedItemsControl] ArrangeOverride returning arranged={Arranged}", arranged);
        return arranged;
    }

    private void UpdateHeaderElement()
    {
        Log.Debug("[HeaderedItemsControl] UpdateHeaderElement called");
        if (_headerElement != null)
        {
            Log.Debug("[HeaderedItemsControl] Detaching existing header element");
            _headerElement.SetVisualParent(null);
            _headerElement.SetLogicalParent(null);
            _headerElement = null;
        }

        if (Header is UIElement headerElement)
        {
            Log.Debug("[HeaderedItemsControl] UpdateHeaderElement using Header as UIElement directly");
            _headerElement = headerElement;
        }
        else
        {
            var template = DataTemplateResolver.ResolveTemplateForContent(
                this,
                Header,
                HeaderTemplate,
                HeaderTemplateSelector,
                this);
            Log.Debug("[HeaderedItemsControl] UpdateHeaderElement resolved template={HasTemplate}", template != null);
            if (template != null)
            {
                _headerElement = template.Build(Header, this);
                Log.Debug("[HeaderedItemsControl] UpdateHeaderElement built element from template, type={Type}", _headerElement?.GetType().Name);
            }
            else if (Header != null)
            {
                Log.Debug("[HeaderedItemsControl] UpdateHeaderElement creating Label for header");
                _headerElement = new Label { Content = Header.ToString() ?? string.Empty };
            }
        }

        if (_headerElement != null)
        {
            Log.Debug("[HeaderedItemsControl] Attaching new header element");
            _headerElement.SetVisualParent(this);
            _headerElement.SetLogicalParent(this);
        }
    }
}
