using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ContentControl : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ContentControl>();

    public static readonly DependencyProperty ContentProperty =
        DependencyProperty.Register(
            nameof(Content),
            typeof(object),
            typeof(ContentControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ContentTemplateProperty =
        DependencyProperty.Register(
            nameof(ContentTemplate),
            typeof(DataTemplate),
            typeof(ContentControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ContentTemplateSelectorProperty =
        DependencyProperty.Register(
            nameof(ContentTemplateSelector),
            typeof(DataTemplateSelector),
            typeof(ContentControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    private UIElement? _contentElement;
    private ContentPresenter? _activeContentPresenter;
    protected UIElement? ContentElement => _contentElement;

    protected virtual bool ShouldCreateImplicitContentElement(object? content, DataTemplate? selectedTemplate)
    {
        Log.Debug("[ContentControl] ShouldCreateImplicitContentElement called with content={Content}, selectedTemplate={SelectedTemplate}", content, selectedTemplate);
        _ = content;
        _ = selectedTemplate;
        var result = true;
        Log.Debug("[ContentControl] ShouldCreateImplicitContentElement returning {Result}", result);
        return result;
    }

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

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[ContentControl] GetVisualChildren called");
        foreach (var element in base.GetVisualChildren())
        {
            Log.Verbose("[ContentControl] GetVisualChildren yielding base element={Element}", element);
            yield return element;
        }

        if (_contentElement != null)
        {
            Log.Verbose("[ContentControl] GetVisualChildren yielding _contentElement={ContentElement}", _contentElement);
            yield return _contentElement;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var baseCount = base.GetVisualChildCountForTraversal();
        var result = baseCount + (_contentElement != null ? 1 : 0);
        Log.Debug("[ContentControl] GetVisualChildCountForTraversal baseCount={BaseCount}, _contentElement={ContentElement}, returning {Result}", baseCount, _contentElement != null, result);
        return result;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ContentControl] GetVisualChildAtForTraversal called with index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            var child = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[ContentControl] GetVisualChildAtForTraversal index={Index} < baseCount={BaseCount}, returning base child={Child}", index, baseCount, child);
            return child;
        }

        if (index == baseCount && _contentElement != null)
        {
            Log.Debug("[ContentControl] GetVisualChildAtForTraversal index={Index} == baseCount={BaseCount}, returning _contentElement={ContentElement}", index, baseCount, _contentElement);
            return _contentElement;
        }

        Log.Error("[ContentControl] GetVisualChildAtForTraversal index={Index} out of range, baseCount={BaseCount}, _contentElement={ContentElement}", index, baseCount, _contentElement != null);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ContentControl] GetLogicalChildren called");
        foreach (var element in base.GetLogicalChildren())
        {
            Log.Verbose("[ContentControl] GetLogicalChildren yielding base element={Element}", element);
            yield return element;
        }

        if (_contentElement != null)
        {
            Log.Verbose("[ContentControl] GetLogicalChildren yielding _contentElement={ContentElement}", _contentElement);
            yield return _contentElement;
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ContentControl] OnDependencyPropertyChanged called with args.Property={Property}, args.NewValue={NewValue}", args.Property, args.NewValue);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == ContentProperty)
        {
            Log.Information("[ContentControl] OnDependencyPropertyChanged ContentProperty changed to {NewValue}", args.NewValue);
            UpdateContentElement(args.NewValue);
        }

        if (args.Property == ContentTemplateProperty || args.Property == ContentTemplateSelectorProperty)
        {
            Log.Information("[ContentControl] OnDependencyPropertyChanged template property changed, re-resolving content");
            UpdateContentElement(Content);
        }
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ContentControl] OnVisualParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent, newParent);
        base.OnVisualParentChanged(oldParent, newParent);
        UpdateContentElement(Content);
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ContentControl] OnLogicalParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent, newParent);
        base.OnLogicalParentChanged(oldParent, newParent);
        UpdateContentElement(Content);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ContentControl] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var templateSize = base.MeasureOverride(availableSize);
        Log.Debug("[ContentControl] MeasureOverride base.MeasureOverride returned templateSize={TemplateSize}", templateSize);

        if (_activeContentPresenter == null && _contentElement is FrameworkElement content)
        {
            Log.Debug("[ContentControl] MeasureOverride measuring content element with availableSize={AvailableSize}", availableSize);
            content.Measure(availableSize);
            templateSize.X = MathF.Max(templateSize.X, content.DesiredSize.X);
            templateSize.Y = MathF.Max(templateSize.Y, content.DesiredSize.Y);
            Log.Debug("[ContentControl] MeasureOverride content measured, desiredSize={DesiredSize}, updated templateSize={TemplateSize}", content.DesiredSize, templateSize);
        }
        else
        {
            Log.Debug("[ContentControl] MeasureOverride skipping content measurement, _activeContentPresenter={ActiveContentPresenter}, _contentElement={ContentElement}", _activeContentPresenter != null, _contentElement != null);
        }

        Log.Debug("[ContentControl] MeasureOverride returning templateSize={TemplateSize}", templateSize);
        return templateSize;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ContentControl] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        base.ArrangeOverride(finalSize);

        if (_activeContentPresenter == null && _contentElement is FrameworkElement content)
        {
            Log.Debug("[ContentControl] ArrangeOverride arranging content element at slot={Slot}", new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
            content.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
        }
        else
        {
            Log.Debug("[ContentControl] ArrangeOverride skipping content arrangement, _activeContentPresenter={ActiveContentPresenter}, _contentElement={ContentElement}", _activeContentPresenter != null, _contentElement != null);
        }

        Log.Debug("[ContentControl] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    internal void AttachContentPresenter(ContentPresenter presenter)
    {
        Log.Debug("[ContentControl] AttachContentPresenter called with presenter={Presenter}", presenter);
        if (ReferenceEquals(_activeContentPresenter, presenter))
        {
            Log.Debug("[ContentControl] AttachContentPresenter early return - presenter already attached");
            return;
        }

        _activeContentPresenter = presenter;
        Log.Information("[ContentControl] AttachContentPresenter attached presenter, updating content element");
        UpdateContentElement(Content);
        InvalidateMeasure();
    }

    internal void DetachContentPresenter(ContentPresenter presenter)
    {
        Log.Debug("[ContentControl] DetachContentPresenter called with presenter={Presenter}", presenter);
        if (!ReferenceEquals(_activeContentPresenter, presenter))
        {
            Log.Debug("[ContentControl] DetachContentPresenter early return - presenter not currently attached");
            return;
        }

        _activeContentPresenter = null;
        Log.Information("[ContentControl] DetachContentPresenter detached presenter, updating content element");
        UpdateContentElement(Content);
        InvalidateMeasure();
    }

    private void UpdateContentElement(object? content)
    {
        Log.Debug("[ContentControl] UpdateContentElement called with content={Content}", content);
        if (_activeContentPresenter == null &&
            content is UIElement existingElement &&
            ReferenceEquals(_contentElement, existingElement) &&
            ReferenceEquals(existingElement.VisualParent, this) &&
            ReferenceEquals(existingElement.LogicalParent, this))
        {
            Log.Debug("[ContentControl] UpdateContentElement early return - element already properly attached");
            return;
        }

        if (_activeContentPresenter == null && content == null && _contentElement == null)
        {
            Log.Debug("[ContentControl] UpdateContentElement early return - no content and no existing element");
            return;
        }

        if (_contentElement != null)
        {
            Log.Information("[ContentControl] UpdateContentElement clearing existing _contentElement={ContentElement}", _contentElement);
            _contentElement.SetVisualParent(null);
            _contentElement.SetLogicalParent(null);
            _contentElement = null;
        }

        if (_activeContentPresenter != null)
        {
            Log.Information("[ContentControl] UpdateContentElement delegating to active presenter");
            _activeContentPresenter.NotifyOwnerContentChanged();
            return;
        }

        if (this is Label)
        {
            Log.Debug("[ContentControl] UpdateContentElement early return - ContentControl is Label, skipping content assignment");
            return;
        }

        if (content is UIElement element)
        {
            Log.Information("[ContentControl] UpdateContentElement attaching UIElement content={Element}", element);
            _contentElement = element;
            _contentElement.SetVisualParent(this);
            _contentElement.SetLogicalParent(this);
            return;
        }

        Log.Debug("[ContentControl] UpdateContentElement resolving template for content={Content}", content);
        var selectedTemplate = DataTemplateResolver.ResolveTemplateForContent(
            this,
            content,
            ContentTemplate,
            ContentTemplateSelector,
            this);
        if (selectedTemplate != null)
        {
            Log.Information("[ContentControl] UpdateContentElement building template, selectedTemplate={Template}", selectedTemplate);
            _contentElement = selectedTemplate.Build(content, this);
            if (_contentElement != null)
            {
                Log.Information("[ContentControl] UpdateContentElement attaching built element={Element}", _contentElement);
                _contentElement.SetVisualParent(this);
                _contentElement.SetLogicalParent(this);
            }
            return;
        }

        if (!ShouldCreateImplicitContentElement(content, selectedTemplate))
        {
            Log.Debug("[ContentControl] UpdateContentElement early return - ShouldCreateImplicitContentElement returned false");
            return;
        }

        if (content != null)
        {
            Log.Information("[ContentControl] UpdateContentElement creating implicit Label for content={Content}", content);
            _contentElement = new Label
            {
                Content = content.ToString() ?? string.Empty
            };
            _contentElement.SetVisualParent(this);
            _contentElement.SetLogicalParent(this);
        }
    }
}
