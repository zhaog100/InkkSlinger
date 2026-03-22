using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Control : FrameworkElement, ICommandSource
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Control>();

    private static int _measureTemplateApplyAttemptCount;
    public static readonly DependencyProperty DefaultStyleKeyProperty =
        DependencyProperty.Register(nameof(DefaultStyleKey), typeof(System.Type), typeof(Control), new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty TemplateProperty =
        DependencyProperty.Register(
            nameof(Template),
            typeof(ControlTemplate),
            typeof(Control),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    // Parse-first compatibility shims for theme styles targeting controls that do not
    // define these dependency properties yet.
    public static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Control),
            new FrameworkPropertyMetadata(Color.Transparent));

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(Control),
            new FrameworkPropertyMetadata(Color.White));

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Control),
            new FrameworkPropertyMetadata(Color.Transparent));

    public static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(Control),
            new FrameworkPropertyMetadata(Thickness.Empty));

    public static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(Control),
            new FrameworkPropertyMetadata(Thickness.Empty));

    public static readonly DependencyProperty HorizontalContentAlignmentProperty =
        DependencyProperty.Register(
            nameof(HorizontalContentAlignment),
            typeof(HorizontalAlignment),
            typeof(Control),
            new FrameworkPropertyMetadata(HorizontalAlignment.Left, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalContentAlignmentProperty =
        DependencyProperty.Register(
            nameof(VerticalContentAlignment),
            typeof(VerticalAlignment),
            typeof(Control),
            new FrameworkPropertyMetadata(VerticalAlignment.Top, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            nameof(IsMouseOver),
            typeof(bool),
            typeof(Control),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty IsPressedProperty =
        DependencyProperty.Register(
            nameof(IsPressed),
            typeof(bool),
            typeof(Control),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty IsFocusedProperty =
        DependencyProperty.Register(
            nameof(IsFocused),
            typeof(bool),
            typeof(Control),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(
            nameof(IsSelected),
            typeof(bool),
            typeof(Control),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty IsCheckedProperty =
        DependencyProperty.Register(
            nameof(IsChecked),
            typeof(bool),
            typeof(Control),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(System.Windows.Input.ICommand), typeof(Control), new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.Register(nameof(CommandParameter), typeof(object), typeof(Control), new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty CommandTargetProperty =
        DependencyProperty.Register(nameof(CommandTarget), typeof(UIElement), typeof(Control), new FrameworkPropertyMetadata(null));

    private UIElement? _templateRoot;
    private readonly Dictionary<string, UIElement> _namedTemplateChildren = new(StringComparer.Ordinal);
    private readonly List<(DependencyProperty SourceProperty, EventHandler<DependencyPropertyChangedEventArgs> Handler)> _templateBindingHandlers = new();
    private readonly List<FrameworkElement> _styleResourceAncestors = new();
    private readonly TemplateTriggerEngine _templateTriggerEngine;
    private System.Windows.Input.ICommand? _subscribedCommand;
    private object? _storedIsEnabledLocalValue = DependencyObject.UnsetValue;
    private bool _isCommandDisablingIsEnabled;
    private bool _isUpdatingIsEnabled;
    private bool _isApplyingImplicitStyle;
    private Style? _activeImplicitStyle;
    private Style? _composedImplicitStyle;
    private Style? _composedImplicitResourceStyle;
    private Style? _composedImplicitFallbackStyle;

    public Control()
    {
        Log.Debug("[Control] Control constructor starting for type={Type}", GetType().Name);
        DefaultStyleKey = GetType();
        Resources.Changed += OnResourceScopeChanged;
        UiApplication.Current.Resources.Changed += OnResourceScopeChanged;
        _templateTriggerEngine = new TemplateTriggerEngine(this, FindTemplateNamedObject, InvalidateVisual);
        Log.Debug("[Control] Control constructor completed for type={Type}", GetType().Name);
    }

    public Type? DefaultStyleKey
    {
        get => GetValue<Type>(DefaultStyleKeyProperty);
        set => SetValue(DefaultStyleKeyProperty, value);
    }

    public ControlTemplate? Template
    {
        get => GetValue<ControlTemplate>(TemplateProperty);
        set => SetValue(TemplateProperty, value);
    }

    public Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public Thickness BorderThickness
    {
        get => GetValue<Thickness>(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set => SetValue(PaddingProperty, value);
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

    public bool IsMouseOver
    {
        get => GetValue<bool>(IsMouseOverProperty);
        set => SetValue(IsMouseOverProperty, value);
    }

    public bool IsPressed
    {
        get => GetValue<bool>(IsPressedProperty);
        set => SetValue(IsPressedProperty, value);
    }

    public bool IsFocused
    {
        get => GetValue<bool>(IsFocusedProperty);
        set => SetValue(IsFocusedProperty, value);
    }

    public bool IsSelected
    {
        get => GetValue<bool>(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public bool IsChecked
    {
        get => GetValue<bool>(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    public System.Windows.Input.ICommand? Command
    {
        get => GetValue<System.Windows.Input.ICommand>(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public UIElement? CommandTarget
    {
        get => GetValue<UIElement>(CommandTargetProperty);
        set => SetValue(CommandTargetProperty, value);
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[Control] GetVisualChildren called, hasTemplateRoot={HasTemplateRoot}", _templateRoot != null);
        if (_templateRoot != null)
        {
            Log.Debug("[Control] GetVisualChildren returning template root");
            yield return _templateRoot;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var count = _templateRoot != null ? 1 : 0;
        Log.Debug("[Control] GetVisualChildCountForTraversal returning count={Count}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[Control] GetVisualChildAtForTraversal called with index={Index}", index);
        if (index == 0 && _templateRoot != null)
        {
            Log.Debug("[Control] GetVisualChildAtForTraversal returning template root at index={Index}", index);
            return _templateRoot;
        }

        Log.Warning("[Control] GetVisualChildAtForTraversal threw ArgumentOutOfRangeException for index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public virtual void OnApplyTemplate()
    {
        Log.Debug("[Control] OnApplyTemplate called for type={Type}", GetType().Name);
    }

    protected UIElement? GetTemplateChild(string name)
    {
        Log.Debug("[Control] GetTemplateChild called with name={Name}", name);
        var result = _namedTemplateChildren.TryGetValue(name, out var element) ? element : null;
        Log.Debug("[Control] GetTemplateChild returning element={Found} for name={Name}", result != null, name);
        return result;
    }

    protected bool HasTemplateRoot => _templateRoot != null;

    public bool ApplyTemplate()
    {
        Log.Debug("[Control] ApplyTemplate called for type={Type}", GetType().Name);
        ClearTemplateBindings();
        _templateTriggerEngine.Clear();

        if (Template == null)
        {
            Log.Debug("[Control] ApplyTemplate early return: Template is null, clearing template tree");
            ClearTemplateTree();
            return false;
        }

        if (Template.TargetType != null && !Template.TargetType.IsInstanceOfType(this))
        {
            Log.Error("[Control] ApplyTemplate threw InvalidOperationException: Template.TargetType={TargetType} is not compatible with {Type}",
                Template.TargetType.Name, GetType().Name);
            throw new InvalidOperationException(
                $"ControlTemplate target type '{Template.TargetType.Name}' is not compatible with '{GetType().Name}'.");
        }

        var built = Template.Build(this);
        if (built == null)
        {
            Log.Debug("[Control] ApplyTemplate early return: Template.Build returned null, clearing template tree");
            ClearTemplateTree();
            return false;
        }

        Log.Debug("[Control] ApplyTemplate setting template tree with built root");
        SetTemplateTree(built);
        ApplyTemplateBindings();
        ApplyTemplateTriggers();
        ValidateTemplateParts();

        OnApplyTemplate();
        Log.Information("[Control] ApplyTemplate completed successfully for type={Type}", GetType().Name);
        return true;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Control] MeasureOverride called with availableSize={AvailableSize}", availableSize);

        if (_templateRoot == null)
        {
            Log.Debug("[Control] MeasureOverride: _templateRoot is null");
            if (Template == null)
            {
                Log.Debug("[Control] MeasureOverride: Template is null, updating implicit style");
                UpdateImplicitStyle();
                if (Template == null)
                {
                    Log.Debug("[Control] MeasureOverride early return: Template still null after implicit style update, returning Vector2.Zero");
                    return Vector2.Zero;
                }
            }

            _measureTemplateApplyAttemptCount++;
            Log.Debug("[Control] MeasureOverride: _templateRoot still null, applying template, attemptCount={AttemptCount}", _measureTemplateApplyAttemptCount);
            ApplyTemplate();
        }

        if (_templateRoot is FrameworkElement element)
        {
            Log.Debug("[Control] MeasureOverride: measuring template root with availableSize={AvailableSize}", availableSize);
            element.Measure(availableSize);
            Log.Debug("[Control] MeasureOverride returning DesiredSize={DesiredSize}", element.DesiredSize);
            return element.DesiredSize;
        }

        Log.Debug("[Control] MeasureOverride early return: _templateRoot is not FrameworkElement, returning Vector2.Zero");
        return Vector2.Zero;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Control] ArrangeOverride called with finalSize={FinalSize}", finalSize);

        if (_templateRoot is FrameworkElement element)
        {
            Log.Debug("[Control] ArrangeOverride: arranging template root with finalSize={FinalSize}", finalSize);
            element.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
        }
        else
        {
            Log.Debug("[Control] ArrangeOverride: _templateRoot is not FrameworkElement, skipping arrange");
        }

        Log.Debug("[Control] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[Control] OnDependencyPropertyChanged: property={Property}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == StyleProperty && !_isApplyingImplicitStyle)
        {
            Log.Debug("[Control] OnDependencyPropertyChanged: StyleProperty changed and not applying implicit style, clearing _activeImplicitStyle");
            _activeImplicitStyle = null;
        }

        if (args.Property == TemplateProperty)
        {
            Log.Debug("[Control] OnDependencyPropertyChanged: TemplateProperty changed, calling ApplyTemplate");
            ApplyTemplate();
        }

        if (args.Property == CommandProperty)
        {
            Log.Debug("[Control] OnDependencyPropertyChanged: CommandProperty changed, refreshing command subscriptions");
            RefreshCommandSubscriptions(args.OldValue as System.Windows.Input.ICommand, args.NewValue as System.Windows.Input.ICommand);
            UpdateCommandEnabledState();
        }
        else if (args.Property == CommandParameterProperty || args.Property == CommandTargetProperty)
        {
            Log.Debug("[Control] OnDependencyPropertyChanged: CommandParameter or CommandTarget changed, updating command enabled state");
            UpdateCommandEnabledState();
        }
        else if (args.Property == IsEnabledProperty)
        {
            Log.Debug("[Control] OnDependencyPropertyChanged: IsEnabledProperty changed, _isCommandDisablingIsEnabled={IsCommandDisabling}, _isUpdatingIsEnabled={IsUpdating}",
                _isCommandDisablingIsEnabled, _isUpdatingIsEnabled);
            // If user toggles IsEnabled while command-gated, remember intent but keep disabled.
            if (_isCommandDisablingIsEnabled && !_isUpdatingIsEnabled)
            {
                Log.Debug("[Control] OnDependencyPropertyChanged: user toggled IsEnabled while command-gated, storing local value and updating command state");
                _storedIsEnabledLocalValue = ReadLocalValue(IsEnabledProperty);
                UpdateCommandEnabledState();
            }
        }
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        var start = Stopwatch.GetTimestamp();
        Log.Debug("[Control] OnVisualParentChanged: oldParent={OldParentType}, newParent={NewParentType}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnVisualParentChanged(oldParent, newParent);

        if (ShouldTrackImplicitStyleScopes())
        {
            Log.Debug("[Control] OnVisualParentChanged: tracking implicit style scopes, refreshing subscriptions and updating style");
            RefreshResourceScopeSubscriptions();
            UpdateImplicitStyle();
        }
        else
        {
            Log.Debug("[Control] OnVisualParentChanged: not tracking implicit style scopes, clearing subscriptions");
            ClearResourceScopeSubscriptions();
        }

        UpdateCommandEnabledState();
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        var start = Stopwatch.GetTimestamp();
        Log.Debug("[Control] OnLogicalParentChanged: oldParent={OldParentType}, newParent={NewParentType}", oldParent?.GetType().Name, newParent?.GetType().Name);
        base.OnLogicalParentChanged(oldParent, newParent);

        if (VisualParent != null)
        {
            Log.Debug("[Control] OnLogicalParentChanged early return: VisualParent is not null");
            return;
        }

        if (ShouldTrackImplicitStyleScopes())
        {
            Log.Debug("[Control] OnLogicalParentChanged: tracking implicit style scopes, refreshing subscriptions and updating style");
            RefreshResourceScopeSubscriptions();
            UpdateImplicitStyle();
        }
        else
        {
            Log.Debug("[Control] OnLogicalParentChanged: not tracking implicit style scopes, clearing subscriptions");
            ClearResourceScopeSubscriptions();
        }

        UpdateCommandEnabledState();
    }

    protected virtual Style? GetFallbackStyle()
    {
        Log.Debug("[Control] GetFallbackStyle called for type={Type}, returning null", GetType().Name);
        return null;
    }

    protected bool ExecuteCommand()
    {
        Log.Debug("[Control] ExecuteCommand called");
        var result = CommandSourceExecution.TryExecute(this, this);
        Log.Debug("[Control] ExecuteCommand returning result={Result}", result);
        return result;
    }

    private void RefreshCommandSubscriptions(System.Windows.Input.ICommand? oldCommand, System.Windows.Input.ICommand? newCommand)
    {
        Log.Debug("[Control] RefreshCommandSubscriptions: oldCommand={OldCommandType}, newCommand={NewCommandType}",
            oldCommand?.GetType().Name, newCommand?.GetType().Name);

        if (ReferenceEquals(_subscribedCommand, oldCommand) && oldCommand != null)
        {
            Log.Debug("[Control] RefreshCommandSubscriptions: unsubscribing from old command");
            oldCommand.CanExecuteChanged -= OnCommandCanExecuteChanged;
            _subscribedCommand = null;
        }

        if (newCommand == null)
        {
            Log.Debug("[Control] RefreshCommandSubscriptions early return: newCommand is null");
            return;
        }

        Log.Debug("[Control] RefreshCommandSubscriptions: subscribing to new command");
        newCommand.CanExecuteChanged += OnCommandCanExecuteChanged;
        _subscribedCommand = newCommand;
    }

    private void OnCommandCanExecuteChanged(object? sender, EventArgs e)
    {
        Log.Debug("[Control] OnCommandCanExecuteChanged: sender={SenderType}", sender?.GetType().Name);
        UpdateCommandEnabledState();
    }

    private void UpdateCommandEnabledState()
    {
        Log.Debug("[Control] UpdateCommandEnabledState: Command={HasCommand}, _isCommandDisablingIsEnabled={IsCommandDisabling}",
            Command != null, _isCommandDisablingIsEnabled);

        if (Command == null)
        {
            Log.Debug("[Control] UpdateCommandEnabledState early return: Command is null, restoring IsEnabled");
            RestoreIsEnabledIfCommandDisabledIt();
            return;
        }

        if (CommandSourceExecution.CanExecute(this, this))
        {
            Log.Debug("[Control] UpdateCommandEnabledState: CanExecute is true, restoring IsEnabled");
            RestoreIsEnabledIfCommandDisabledIt();
            return;
        }

        if (!_isCommandDisablingIsEnabled)
        {
            Log.Debug("[Control] UpdateCommandEnabledState: storing current IsEnabled local value and setting _isCommandDisablingIsEnabled=true");
            _storedIsEnabledLocalValue = ReadLocalValue(IsEnabledProperty);
            _isCommandDisablingIsEnabled = true;
        }

        if (IsEnabled)
        {
            Log.Debug("[Control] UpdateCommandEnabledState: IsEnabled is true, disabling via command gating");
            _isUpdatingIsEnabled = true;
            try
            {
                IsEnabled = false;
            }
            finally
            {
                _isUpdatingIsEnabled = false;
            }
        }
        else
        {
            Log.Debug("[Control] UpdateCommandEnabledState: IsEnabled is already false, checking HasLocalValue");
            // Still force a local disable so user enabling is remembered but overridden while CanExecute is false.
            if (!HasLocalValue(IsEnabledProperty))
            {
                Log.Debug("[Control] UpdateCommandEnabledState: HasLocalValue is false, forcing disable");
                _isUpdatingIsEnabled = true;
                try
                {
                    IsEnabled = false;
                }
                finally
                {
                    _isUpdatingIsEnabled = false;
                }
            }
        }
    }

    private void RestoreIsEnabledIfCommandDisabledIt()
    {
        Log.Debug("[Control] RestoreIsEnabledIfCommandDisabledIt: _isCommandDisablingIsEnabled={IsCommandDisabling}", _isCommandDisablingIsEnabled);

        if (!_isCommandDisablingIsEnabled)
        {
            Log.Debug("[Control] RestoreIsEnabledIfCommandDisabledIt early return: _isCommandDisablingIsEnabled is false");
            return;
        }

        Log.Debug("[Control] RestoreIsEnabledIfCommandDisabledIt: restoring IsEnabled, storedValue={StoredValue}",
            ReferenceEquals(_storedIsEnabledLocalValue, DependencyObject.UnsetValue) ? "UnsetValue" : "HasValue");
        _isUpdatingIsEnabled = true;
        try
        {
            if (ReferenceEquals(_storedIsEnabledLocalValue, DependencyObject.UnsetValue))
            {
                Log.Debug("[Control] RestoreIsEnabledIfCommandDisabledIt: clearing IsEnabled value");
                ClearValue(IsEnabledProperty);
            }
            else
            {
                Log.Debug("[Control] RestoreIsEnabledIfCommandDisabledIt: restoring stored IsEnabled value");
                SetValue(IsEnabledProperty, _storedIsEnabledLocalValue);
            }
        }
        finally
        {
            _isUpdatingIsEnabled = false;
        }

        _storedIsEnabledLocalValue = DependencyObject.UnsetValue;
        _isCommandDisablingIsEnabled = false;
    }

    protected UIElement ResolveCommandTarget()
    {
        Log.Debug("[Control] ResolveCommandTarget: CommandTarget={CommandTarget}", CommandTarget?.GetType().Name);
        return CommandTargetResolver.Resolve(CommandTarget, this);
    }

    private void SetTemplateTree(UIElement root)
    {
        Log.Debug("[Control] SetTemplateTree: root type={RootType}", root.GetType().Name);
        ClearTemplateTree();

        _templateRoot = root;
        _templateRoot.SetVisualParent(this);
        _templateRoot.SetLogicalParent(this);

        Log.Debug("[Control] SetTemplateTree: indexing template tree");
        IndexTemplateTree(root);
    }

    private void ClearTemplateTree()
    {
        Log.Debug("[Control] ClearTemplateTree: _templateRoot={HasTemplateRoot}, _namedTemplateChildren count={Count}",
            _templateRoot != null, _namedTemplateChildren.Count);
        _templateTriggerEngine.Clear();

        if (_templateRoot != null)
        {
            Log.Debug("[Control] ClearTemplateTree: clearing visual/logical parent of template root");
            VisualStateManager.ClearState(_templateRoot as FrameworkElement);
            _templateRoot.SetVisualParent(null);
            _templateRoot.SetLogicalParent(null);
        }

        Log.Debug("[Control] ClearTemplateTree: clearing _templateRoot and _namedTemplateChildren");
        _templateRoot = null;
        _namedTemplateChildren.Clear();
    }

    private void IndexTemplateTree(UIElement root)
    {
        if (root is FrameworkElement element && !string.IsNullOrWhiteSpace(element.Name))
        {
            Log.Debug("[Control] IndexTemplateTree: registering named child name={Name}, type={Type}", element.Name, element.GetType().Name);
            _namedTemplateChildren[element.Name] = element;
        }

        foreach (var child in root.GetVisualChildren())
        {
            IndexTemplateTree(child);
        }
    }

    private void ApplyTemplateBindings()
    {
        Log.Debug("[Control] ApplyTemplateBindings: Template={HasTemplate}, _templateRoot={HasRoot}",
            Template != null, _templateRoot != null);

        if (Template == null || _templateRoot == null)
        {
            Log.Debug("[Control] ApplyTemplateBindings early return: Template or _templateRoot is null");
            return;
        }

        Log.Debug("[Control] ApplyTemplateBindings: processing {Count} template bindings", Template.Bindings.Count);
        foreach (var binding in Template.Bindings)
        {
            var target = ResolveTemplateBindingTarget(binding.TargetName);
            if (target == null)
            {
                Log.Debug("[Control] ApplyTemplateBindings: target is null for binding TargetName={TargetName}, skipping", binding.TargetName);
                continue;
            }

            Log.Debug("[Control] ApplyTemplateBindings: setting template value for TargetName={TargetName}, TargetProperty={Property}",
                binding.TargetName, binding.TargetProperty.Name);
            target.SetTemplateValue(binding.TargetProperty, ResolveTemplateBindingValue(binding, target));

            EventHandler<DependencyPropertyChangedEventArgs> handler = (_, args) =>
            {
                if (args.Property == binding.SourceProperty)
                {
                    Log.Debug("[Control] ApplyTemplateBindings handler: source property {Property} changed, updating target",
                        binding.SourceProperty.Name);
                    target.SetTemplateValue(binding.TargetProperty, ResolveTemplateBindingValue(binding, target));
                }
            };

            DependencyPropertyChanged += handler;
            _templateBindingHandlers.Add((binding.SourceProperty, handler));
        }

        Log.Debug("[Control] ApplyTemplateBindings: completed, _templateBindingHandlers count={Count}", _templateBindingHandlers.Count);
    }

    private UIElement? ResolveTemplateBindingTarget(string targetName)
    {
        Log.Debug("[Control] ResolveTemplateBindingTarget: targetName={TargetName}", targetName);
        if (string.IsNullOrWhiteSpace(targetName))
        {
            Log.Debug("[Control] ResolveTemplateBindingTarget: targetName is null/empty, returning _templateRoot");
            return _templateRoot;
        }

        var result = GetTemplateChild(targetName);
        Log.Debug("[Control] ResolveTemplateBindingTarget: returning child={Found} for targetName={TargetName}", result != null, targetName);
        return result;
    }

    internal object? FindTemplateNamedObject(string name)
    {
        Log.Debug("[Control] FindTemplateNamedObject: name={Name}", name);
        if (string.IsNullOrWhiteSpace(name))
        {
            Log.Debug("[Control] FindTemplateNamedObject early return: name is null/empty, returning this");
            return this;
        }

        if (_namedTemplateChildren.TryGetValue(name, out var child))
        {
            Log.Debug("[Control] FindTemplateNamedObject: found child in _namedTemplateChildren, name={Name}", name);
            return child;
        }

        Log.Debug("[Control] FindTemplateNamedObject: searching in template scopes for name={Name}", name);
        return FindNamedObjectInTemplateScopes(_templateRoot, name);
    }

    private static object? FindNamedObjectInTemplateScopes(UIElement? root, string name)
    {
        if (root is FrameworkElement frameworkElement)
        {
            var scoped = frameworkElement.GetLocalNameScope()?.FindName(name);
            if (scoped != null)
            {
                Log.Debug("[Control] FindNamedObjectInTemplateScopes: found scoped name={Name} in type={Type}", name, frameworkElement.GetType().Name);
                return scoped;
            }
        }

        if (root == null)
        {
            Log.Debug("[Control] FindNamedObjectInTemplateScopes: root is null, returning null");
            return null;
        }

        foreach (var child in root.GetVisualChildren())
        {
            var found = FindNamedObjectInTemplateScopes(child, name);
            if (found != null)
            {
                Log.Debug("[Control] FindNamedObjectInTemplateScopes: found name={Name} in child type={ChildType}", name, child.GetType().Name);
                return found;
            }
        }

        Log.Debug("[Control] FindNamedObjectInTemplateScopes: name={Name} not found, returning null", name);
        return null;
    }

    private void ClearTemplateBindings()
    {
        Log.Debug("[Control] ClearTemplateBindings: _templateBindingHandlers count={Count}", _templateBindingHandlers.Count);
        foreach (var (_, handler) in _templateBindingHandlers)
        {
            Log.Debug("[Control] ClearTemplateBindings: removing handler for property");
            DependencyPropertyChanged -= handler;
        }

        Log.Debug("[Control] ClearTemplateBindings: clearing _templateBindingHandlers");
        _templateBindingHandlers.Clear();
    }

    private object? ResolveTemplateBindingValue(TemplateBinding binding, DependencyObject target)
    {
        Log.Debug("[Control] ResolveTemplateBindingValue: binding source property={Property}", binding.SourceProperty.Name);
        var value = GetValue(binding.SourceProperty);
        var source = GetValueSource(binding.SourceProperty);
        if (value == null && binding.TargetNullValue != null)
        {
            Log.Debug("[Control] ResolveTemplateBindingValue: value is null and TargetNullValue is set, attempting resolution");
            if (ResourceReferenceResolver.TryResolveForType(
                    this,
                    binding.TargetNullValue,
                    binding.TargetProperty.PropertyType,
                    $"TemplateBinding {binding.TargetProperty.Name}.TargetNullValue",
                    out var resolvedTargetNullValue) &&
                !ReferenceEquals(resolvedTargetNullValue, DependencyObject.UnsetValue))
            {
                value = resolvedTargetNullValue;
                Log.Debug("[Control] ResolveTemplateBindingValue: resolved TargetNullValue={Value}", value);
            }
            else
            {
                value = null;
                Log.Debug("[Control] ResolveTemplateBindingValue: TargetNullValue resolution failed, value=null");
            }

            return CoerceTemplateBindingValue(value, binding.TargetProperty.PropertyType);
        }

        if (source == DependencyPropertyValueSource.Default && binding.FallbackValue != null)
        {
            Log.Debug("[Control] ResolveTemplateBindingValue: source is Default and FallbackValue is set, attempting resolution");
            if (ResourceReferenceResolver.TryResolveForType(
                    this,
                    binding.FallbackValue,
                    binding.TargetProperty.PropertyType,
                    $"TemplateBinding {binding.TargetProperty.Name}.FallbackValue",
                    out var resolvedFallbackValue) &&
                !ReferenceEquals(resolvedFallbackValue, DependencyObject.UnsetValue))
            {
                value = resolvedFallbackValue;
                Log.Debug("[Control] ResolveTemplateBindingValue: resolved FallbackValue={Value}", value);
            }
            else
            {
                value = null;
                Log.Debug("[Control] ResolveTemplateBindingValue: FallbackValue resolution failed, value=null");
            }

            return CoerceTemplateBindingValue(value, binding.TargetProperty.PropertyType);
        }

        if (!ResourceReferenceResolver.TryResolve(target, binding.TargetProperty, value, out var resolvedValue))
        {
            Log.Debug("[Control] ResolveTemplateBindingValue: ResourceReferenceResolver.TryResolve returned false, returning null");
            return null;
        }

        value = resolvedValue;
        Log.Debug("[Control] ResolveTemplateBindingValue: resolved value={Value}", value);
        return CoerceTemplateBindingValue(value, binding.TargetProperty.PropertyType);
    }

    private static object? CoerceTemplateBindingValue(object? value, Type targetType)
    {
        Log.Debug("[Control] CoerceTemplateBindingValue: value={Value}, targetType={TargetType}", value?.GetType().Name, targetType.Name);
        if (value == null || targetType.IsInstanceOfType(value))
        {
            Log.Debug("[Control] CoerceTemplateBindingValue early return: value is null or already of target type");
            return value;
        }

        if (targetType == typeof(Thickness) && value is float uniform)
        {
            Log.Debug("[Control] CoerceTemplateBindingValue: converting float uniform={Uniform} to Thickness", uniform);
            return new Thickness(uniform);
        }

        if (DependencyValueCoercion.TryCoerce(value, targetType, out var coerced))
        {
            Log.Debug("[Control] CoerceTemplateBindingValue: coerced value={Coerced}", coerced);
            return coerced;
        }

        Log.Debug("[Control] CoerceTemplateBindingValue: no coercion available, returning original value");
        return value;
    }

    private void ApplyTemplateTriggers()
    {
        Log.Debug("[Control] ApplyTemplateTriggers: Template={HasTemplate}, TriggerCount={TriggerCount}",
            Template != null, Template?.Triggers.Count ?? 0);

        if (Template == null || Template.Triggers.Count == 0)
        {
            Log.Debug("[Control] ApplyTemplateTriggers early return: Template is null or has no triggers, clearing engine");
            _templateTriggerEngine.Clear();
            return;
        }

        Log.Debug("[Control] ApplyTemplateTriggers: applying triggers");
        _templateTriggerEngine.Apply(Template.Triggers as IReadOnlyList<TriggerBase> ?? Template.Triggers.ToList());
    }

    private void ValidateTemplateParts()
    {
        Log.Debug("[Control] ValidateTemplateParts: validating template parts for type={Type}", GetType().Name);
        var partAttributes = GetType()
            .GetCustomAttributes(typeof(TemplatePartAttribute), inherit: true)
            .OfType<TemplatePartAttribute>()
            .ToArray();

        Log.Debug("[Control] ValidateTemplateParts: found {Count} part attributes", partAttributes.Length);
        foreach (var part in partAttributes)
        {
            if (string.IsNullOrWhiteSpace(part.Name))
            {
                Log.Debug("[Control] ValidateTemplateParts: part Name is null/empty, skipping");
                continue;
            }

            var element = GetTemplateChild(part.Name);
            if (element == null)
            {
                Log.Error("[Control] ValidateTemplateParts threw InvalidOperationException: Template for '{Type}' is missing required part '{PartName}'",
                    GetType().Name, part.Name);
                throw new InvalidOperationException(
                    $"Template for '{GetType().Name}' is missing required part '{part.Name}'.");
            }

            if (!part.Type.IsInstanceOfType(element))
            {
                Log.Error("[Control] ValidateTemplateParts threw InvalidOperationException: Template part '{PartName}' for '{Type}' must be of type '{ExpectedType}' but was '{ActualType}'",
                    part.Name, GetType().Name, part.Type.Name, element.GetType().Name);
                throw new InvalidOperationException(
                    $"Template part '{part.Name}' for '{GetType().Name}' must be of type '{part.Type.Name}', but was '{element.GetType().Name}'.");
            }

            Log.Debug("[Control] ValidateTemplateParts: part {PartName} validated successfully", part.Name);
        }
    }

    protected virtual void OnResourceScopeChanged(object? sender, ResourceDictionaryChangedEventArgs e)
    {
        Log.Debug("[Control] OnResourceScopeChanged: sender={SenderType}", sender?.GetType().Name);
        if (ReferenceEquals(sender, UiApplication.Current.Resources) && !ShouldProcessApplicationResourceChange())
        {
            Log.Debug("[Control] OnResourceScopeChanged early return: sender is application resources but ShouldProcessApplicationResourceChange is false");
            return;
        }

        Log.Debug("[Control] OnResourceScopeChanged: updating implicit style");
        UpdateImplicitStyle();
    }

    private void UpdateImplicitStyle()
    {
        Log.Debug("[Control] UpdateImplicitStyle: ShouldApplyImplicitStyle={ShouldApply}", ShouldApplyImplicitStyle());
        if (!ShouldApplyImplicitStyle())
        {
            Log.Debug("[Control] UpdateImplicitStyle early return: ShouldApplyImplicitStyle is false");
            return;
        }

        var targetStyle = ResolveImplicitStyleTarget();
        Log.Debug("[Control] UpdateImplicitStyle: targetStyle={HasTarget}, _activeImplicitStyle={HasActive}",
            targetStyle != null, _activeImplicitStyle != null);

        if (ReferenceEquals(targetStyle, _activeImplicitStyle) &&
            ReferenceEquals(Style, targetStyle))
        {
            Log.Debug("[Control] UpdateImplicitStyle early return: targetStyle matches active and current style");
            return;
        }

        if (targetStyle == null)
        {
            Log.Debug("[Control] UpdateImplicitStyle: targetStyle is null, attempting to clear implicit style");
            if (ImplicitStylePolicy.CanClearImplicit(Style, _activeImplicitStyle))
            {
                Log.Debug("[Control] UpdateImplicitStyle: CanClearImplicit is true, clearing style");
                _isApplyingImplicitStyle = true;
                try
                {
                    Style = null;
                }
                finally
                {
                    _isApplyingImplicitStyle = false;
                }
            }

            _activeImplicitStyle = null;
            Log.Debug("[Control] UpdateImplicitStyle: cleared active implicit style, returning");
            return;
        }

        if (!ReferenceEquals(Style, targetStyle))
        {
            Log.Debug("[Control] UpdateImplicitStyle: applying targetStyle");
            _isApplyingImplicitStyle = true;
            try
            {
                Style = targetStyle;
            }
            finally
            {
                _isApplyingImplicitStyle = false;
            }
        }

        _activeImplicitStyle = targetStyle;
        Log.Debug("[Control] UpdateImplicitStyle: completed, _activeImplicitStyle set");
    }

    private bool ShouldApplyImplicitStyle()
    {
        var result = ImplicitStylePolicy.ShouldApply(Style, _activeImplicitStyle, GetFallbackStyle());
        Log.Debug("[Control] ShouldApplyImplicitStyle: returning {Result}", result);
        return result;
    }

    private void RefreshResourceScopeSubscriptions()
    {
        Log.Debug("[Control] RefreshResourceScopeSubscriptions: starting");
        var nextAncestors = new List<FrameworkElement>();
        var visited = new HashSet<FrameworkElement>();
        CollectAncestorScopeSubscriptions(VisualParent, visited, nextAncestors);
        CollectAncestorScopeSubscriptions(LogicalParent, visited, nextAncestors);

        Log.Debug("[Control] RefreshResourceScopeSubscriptions: nextAncestors count={Count}", nextAncestors.Count);
        if (nextAncestors.Count == 0)
        {
            Log.Debug("[Control] RefreshResourceScopeSubscriptions early return: no next ancestors, clearing subscriptions");
            ClearResourceScopeSubscriptions();
            return;
        }

        var remainingExistingAncestors = new HashSet<FrameworkElement>(_styleResourceAncestors);
        for (var i = 0; i < nextAncestors.Count; i++)
        {
            var ancestor = nextAncestors[i];
            if (remainingExistingAncestors.Remove(ancestor))
            {
                Log.Debug("[Control] RefreshResourceScopeSubscriptions: ancestor already subscribed, skipping index={I}", i);
                continue;
            }

            Log.Debug("[Control] RefreshResourceScopeSubscriptions: subscribing to new ancestor index={I}, type={Type}", i, ancestor.GetType().Name);
            ancestor.Resources.Changed += OnResourceScopeChanged;
            _styleResourceAncestors.Add(ancestor);
        }

        if (remainingExistingAncestors.Count == 0)
        {
            Log.Debug("[Control] RefreshResourceScopeSubscriptions: no remaining existing ancestors to remove");
            return;
        }

        Log.Debug("[Control] RefreshResourceScopeSubscriptions: removing {Count} stale ancestors", remainingExistingAncestors.Count);
        for (var i = _styleResourceAncestors.Count - 1; i >= 0; i--)
        {
            var ancestor = _styleResourceAncestors[i];
            if (!remainingExistingAncestors.Contains(ancestor))
            {
                continue;
            }

            Log.Debug("[Control] RefreshResourceScopeSubscriptions: unsubscribing from ancestor index={I}, type={Type}", i, ancestor.GetType().Name);
            ancestor.Resources.Changed -= OnResourceScopeChanged;
            _styleResourceAncestors.RemoveAt(i);
        }
    }

    private void ClearResourceScopeSubscriptions()
    {
        Log.Debug("[Control] ClearResourceScopeSubscriptions: _styleResourceAncestors count={Count}", _styleResourceAncestors.Count);
        foreach (var ancestor in _styleResourceAncestors)
        {
            Log.Debug("[Control] ClearResourceScopeSubscriptions: unsubscribing from ancestor type={Type}", ancestor.GetType().Name);
            ancestor.Resources.Changed -= OnResourceScopeChanged;
        }

        Log.Debug("[Control] ClearResourceScopeSubscriptions: clearing _styleResourceAncestors");
        _styleResourceAncestors.Clear();
    }

    private bool ShouldProcessApplicationResourceChange()
    {
        var visualRoot = GetVisualRoot();
        var result = UiRoot.Current != null && ReferenceEquals(visualRoot, UiRoot.Current.VisualRoot);
        Log.Debug("[Control] ShouldProcessApplicationResourceChange: returning {Result}", result);
        return result;
    }

    private bool ShouldTrackImplicitStyleScopes()
    {
        var result = ShouldApplyImplicitStyle();
        Log.Debug("[Control] ShouldTrackImplicitStyleScopes: returning {Result}", result);
        return result;
    }

    private Style? ResolveImplicitStyleTarget()
    {
        Log.Debug("[Control] ResolveImplicitStyleTarget: DefaultStyleKey={DefaultStyleKey}", DefaultStyleKey?.Name);
        var fallbackStyle = GetFallbackStyle();
        Style? resourceStyle = null;
        if (DefaultStyleKey != null &&
            TryFindResource(DefaultStyleKey, out var resource) &&
            resource is Style style)
        {
            Log.Debug("[Control] ResolveImplicitStyleTarget: found resource style for DefaultStyleKey={DefaultStyleKey}", DefaultStyleKey?.Name);
            resourceStyle = style;
        }

        if (resourceStyle == null)
        {
            Log.Debug("[Control] ResolveImplicitStyleTarget early return: resourceStyle is null, returning fallbackStyle={HasFallback}", fallbackStyle != null);
            return fallbackStyle;
        }

        Log.Debug("[Control] ResolveImplicitStyleTarget: resourceStyle found, checking chain conditions");
        if (fallbackStyle == null ||
            ReferenceEquals(resourceStyle, fallbackStyle) ||
            StyleChainContains(resourceStyle, fallbackStyle) ||
            StyleDefinesProperty(resourceStyle, TemplateProperty))
        {
            Log.Debug("[Control] ResolveImplicitStyleTarget: returning resourceStyle (short-circuit conditions met)");
            return resourceStyle;
        }

        if (ReferenceEquals(_composedImplicitResourceStyle, resourceStyle) &&
            ReferenceEquals(_composedImplicitFallbackStyle, fallbackStyle) &&
            _composedImplicitStyle != null)
        {
            Log.Debug("[Control] ResolveImplicitStyleTarget: returning cached composed implicit style");
            return _composedImplicitStyle;
        }

        Log.Debug("[Control] ResolveImplicitStyleTarget: composing new implicit style");
        var composedStyle = new Style(resourceStyle.TargetType)
        {
            BasedOn = fallbackStyle
        };

        foreach (var setter in resourceStyle.Setters)
        {
            Log.Debug("[Control] ResolveImplicitStyleTarget: adding setter to composed style");
            composedStyle.Setters.Add(setter);
        }

        foreach (var trigger in resourceStyle.Triggers)
        {
            Log.Debug("[Control] ResolveImplicitStyleTarget: adding trigger to composed style");
            composedStyle.Triggers.Add(trigger);
        }

        _composedImplicitResourceStyle = resourceStyle;
        _composedImplicitFallbackStyle = fallbackStyle;
        _composedImplicitStyle = composedStyle;
        Log.Debug("[Control] ResolveImplicitStyleTarget: composed style created and cached");
        return composedStyle;
    }

    private static bool StyleDefinesProperty(Style style, DependencyProperty property)
    {
        for (Style? current = style; current != null; current = current.BasedOn)
        {
            foreach (var setterBase in current.Setters)
            {
                if (setterBase is Setter setter &&
                    string.IsNullOrWhiteSpace(setter.TargetName) &&
                    ReferenceEquals(setter.Property, property))
                {
                    Log.Debug("[Control] StyleDefinesProperty: found matching setter for property={Property}, returning true", property.Name);
                    return true;
                }
            }
        }

        Log.Debug("[Control] StyleDefinesProperty: no matching setter found for property={Property}, returning false", property.Name);
        return false;
    }

    private static bool StyleChainContains(Style style, Style candidate)
    {
        for (Style? current = style; current != null; current = current.BasedOn)
        {
            if (ReferenceEquals(current, candidate))
            {
                Log.Debug("[Control] StyleChainContains: found candidate in chain, returning true");
                return true;
            }
        }

        Log.Debug("[Control] StyleChainContains: candidate not found in chain, returning false");
        return false;
    }

    private void CollectAncestorScopeSubscriptions(
        UIElement? start,
        ISet<FrameworkElement> visited,
        ICollection<FrameworkElement> ancestors)
    {
        Log.Debug("[Control] CollectAncestorScopeSubscriptions: start={StartType}", start?.GetType().Name);
        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is not FrameworkElement framework || !visited.Add(framework))
            {
                Log.Debug("[Control] CollectAncestorScopeSubscriptions: skipping current type={CurrentType}, not FrameworkElement or already visited", current.GetType().Name);
                continue;
            }

            Log.Debug("[Control] CollectAncestorScopeSubscriptions: adding ancestor type={Type}", framework.GetType().Name);
            ancestors.Add(framework);
        }
    }

    internal static int GetMeasureTemplateApplyAttemptCountForTests()
    {
        Log.Debug("[Control] GetMeasureTemplateApplyAttemptCountForTests: returning {Count}", _measureTemplateApplyAttemptCount);
        return _measureTemplateApplyAttemptCount;
    }

    internal static void ResetMeasureTemplateApplyAttemptCountForTests()
    {
        Log.Debug("[Control] ResetMeasureTemplateApplyAttemptCountForTests: resetting from {Count} to 0", _measureTemplateApplyAttemptCount);
        _measureTemplateApplyAttemptCount = 0;
    }
}
