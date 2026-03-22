using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Button : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Button>();
    private static readonly System.Lazy<Style> DefaultButtonStyle = new(BuildDefaultButtonStyle);
    private static int _renderLineWidthFallbackCount;
    private static long _measureOverrideElapsedTicks;
    private static long _renderElapsedTicks;
    private static long _resolveTextLayoutElapsedTicks;
    private static long _renderChromeElapsedTicks;
    private static long _renderTextPreparationElapsedTicks;
    private static long _renderTextDrawDispatchElapsedTicks;
    private static int _renderTextPreparationCallCount;
    private static int _renderTextDrawDispatchCallCount;
    private static int _contentPropertyChangedCount;
    private static int _textLayoutCacheHitCount;
    private static int _textLayoutCacheMissCount;
    private static int _intrinsicNoWrapMeasureCacheHitCount;
    private static int _intrinsicNoWrapMeasureCacheMissCount;
    private static int _textLayoutInvalidationCount;
    private static int _intrinsicNoWrapMeasureInvalidationCount;
    private static int _plainTextMeasureFastPathCount;
    private static int _intrinsicNoWrapMeasurePathCount;
    private static int _textLayoutMeasurePathCount;
    private bool _hasTextLayoutCache;
    private bool _hasIntrinsicNoWrapMeasureCache;
    private int _textLayoutCacheTextVersion = -1;
    private int _intrinsicNoWrapMeasureTextVersion = -1;
    private float _textLayoutCacheWidth = float.NaN;
    private UiTypography? _textLayoutCacheTypography;
    private UiTypography? _intrinsicNoWrapMeasureTypography;
    private float _textLayoutCacheFontSize = float.NaN;
    private float _intrinsicNoWrapMeasureFontSize = float.NaN;
    private TextWrapping _textLayoutCacheWrapping = TextWrapping.NoWrap;
    private TextLayout.TextLayoutResult _textLayoutCacheResult = TextLayout.TextLayoutResult.Empty;
    private Vector2 _intrinsicNoWrapMeasureSize = Vector2.Zero;
    private int _contentVersion;

    public static readonly RoutedEvent ClickEvent =
        new(nameof(Click), RoutingStrategy.Bubble);

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(Button),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextWrappingProperty =
        DependencyProperty.Register(
            nameof(TextWrapping),
            typeof(TextWrapping),
            typeof(Button),
            new FrameworkPropertyMetadata(
                TextWrapping.NoWrap,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Button),
            new FrameworkPropertyMetadata(new Color(45, 45, 45), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Button),
            new FrameworkPropertyMetadata(new Color(185, 185, 185), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(Button),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float f && f >= 0f ? f : 0f));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(Button),
            new FrameworkPropertyMetadata(new Thickness(10f, 6f, 10f, 6f), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            nameof(IsMouseOver),
            typeof(bool),
            typeof(Button),
            new FrameworkPropertyMetadata(false));

    public new static readonly DependencyProperty IsPressedProperty =
        DependencyProperty.Register(
            nameof(IsPressed),
            typeof(bool),
            typeof(Button),
            new FrameworkPropertyMetadata(false));

    public Button()
    {
        Log.Debug("[Button] Button constructor entered");
        RecognizesAccessKey = true;
        Log.Debug("[Button] Button constructor completed, RecognizesAccessKey={RecognizesAccessKey}", RecognizesAccessKey);
    }

    public event System.EventHandler<RoutedSimpleEventArgs> Click
    {
        add
        {
            Log.Debug("[Button] Click event handler added");
            AddHandler(ClickEvent, value);
        }
        remove
        {
            Log.Debug("[Button] Click event handler removed");
            RemoveHandler(ClickEvent, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[Button] Foreground getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[Button] Foreground setter called with value={Value}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public TextWrapping TextWrapping
    {
        get
        {
            var value = GetValue<TextWrapping>(TextWrappingProperty);
            Log.Debug("[Button] TextWrapping getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[Button] TextWrapping setter called with value={Value}", value);
            SetValue(TextWrappingProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[Button] Background getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[Button] Background setter called with value={Value}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[Button] BorderBrush getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[Button] BorderBrush setter called with value={Value}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[Button] BorderThickness getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[Button] BorderThickness setter called with value={Value}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            var value = GetValue<Thickness>(PaddingProperty);
            Log.Debug("[Button] Padding getter returned={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[Button] Padding setter called with value={Value}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public new bool IsMouseOver
    {
        get
        {
            var value = GetValue<bool>(IsMouseOverProperty);
            Log.Debug("[Button] IsMouseOver getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[Button] IsMouseOver setter called with value={Value}", value);
            SetValue(IsMouseOverProperty, value);
        }
    }

    public new bool IsPressed
    {
        get
        {
            var value = GetValue<bool>(IsPressedProperty);
            Log.Debug("[Button] IsPressed getter returned={Value}", value);
            return value;
        }
        private set
        {
            Log.Debug("[Button] IsPressed setter called with value={Value}", value);
            SetValue(IsPressedProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Button] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var start = Stopwatch.GetTimestamp();
        try
        {
            var text = GetSelfRenderedContentText();
            Log.Debug("[Button] MeasureOverride GetSelfRenderedContentText returned text={Text}, text length={TextLength}", text, text?.Length ?? 0);

            if (CanUsePlainTextMeasureFastPath())
            {
                Log.Debug("[Button] MeasureOverride using plain text measure fast path");
                _plainTextMeasureFastPathCount++;
                var result = MeasurePlainTextButton(availableSize, text);
                Log.Debug("[Button] MeasureOverride fast path completed, returning={Result}", result);
                return result;
            }

            var desired = base.MeasureOverride(availableSize);
            Log.Debug("[Button] MeasureOverride base returned desired={Desired}", desired);

            var padding = Padding;
            var border = BorderThickness * 2f;
            var innerAvailableWidth = MathF.Max(0f, availableSize.X - padding.Horizontal - border);
            Log.Debug("[Button] MeasureOverride computed innerAvailableWidth={InnerAvailableWidth}, padding={Padding}, border={Border}", innerAvailableWidth, padding, border);

            if (!string.IsNullOrEmpty(text))
            {
                Log.Debug("[Button] MeasureOverride text is non-empty, computing text layout");
                _textLayoutMeasurePathCount++;
                var textAvailableWidth = TextWrapping == TextWrapping.NoWrap
                    ? float.PositiveInfinity
                    : innerAvailableWidth;
                Log.Debug("[Button] MeasureOverride textAvailableWidth={TextAvailableWidth}, TextWrapping={TextWrapping}", textAvailableWidth, TextWrapping);

                var textSize = ResolveTextLayout(text, textAvailableWidth).Size;
                desired.X = System.MathF.Max(desired.X, textSize.X + padding.Horizontal + border);
                desired.Y = System.MathF.Max(desired.Y, textSize.Y + padding.Vertical + border);
                Log.Debug("[Button] MeasureOverride text layout applied, returning desired={Desired}", desired);
                return desired;
            }

            desired.X = System.MathF.Max(desired.X, padding.Horizontal + border);
            desired.Y = System.MathF.Max(desired.Y, padding.Vertical + border);
            Log.Debug("[Button] MeasureOverride no text, returning desired={Desired}", desired);
            return desired;
        }
        finally
        {
            var elapsed = Stopwatch.GetTimestamp() - start;
            _measureOverrideElapsedTicks += elapsed;
            Log.Debug("[Button] MeasureOverride completed, elapsedTicks={ElapsedTicks}", elapsed);
        }
    }

    protected override bool CanReuseMeasureForAvailableSizeChange(Vector2 previousAvailableSize, Vector2 nextAvailableSize)
    {
        Log.Debug("[Button] CanReuseMeasureForAvailableSizeChange entered with previousAvailableSize={PreviousAvailableSize}, nextAvailableSize={NextAvailableSize}", previousAvailableSize, nextAvailableSize);
        _ = previousAvailableSize;
        _ = nextAvailableSize;
        var result = CanUseIntrinsicNoWrapTextMeasure() && CanUsePlainTextMeasureFastPath();
        Log.Debug("[Button] CanReuseMeasureForAvailableSizeChange returning={Result}", result);
        return result;
    }


    protected virtual void OnClick()
    {
        Log.Information("[Button] OnClick entered");
        try
        {
            RaiseClickEvent();
            Log.Debug("[Button] OnClick RaiseClickEvent completed");

            if (UiRoot.Current != null)
            {
                UiRoot.Current?.Automation.NotifyInvoke(this);
                Log.Debug("[Button] OnClick automation notify completed");
            }
            else
            {
                Log.Warning("[Button] OnClick UiRoot.Current is null, skipping automation notify");
            }

            ExecuteCommand();
            Log.Debug("[Button] OnClick ExecuteCommand completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Button] OnClick encountered an exception");
            throw;
        }
        finally
        {
            Log.Debug("[Button] OnClick exiting");
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[Button] OnDependencyPropertyChanged entered for property={Property}", args.Property);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == ContentProperty)
        {
            Log.Debug("[Button] OnDependencyPropertyChanged ContentProperty changed");
            _contentPropertyChangedCount++;
            _contentVersion++;
            Log.Debug("[Button] OnDependencyPropertyChanged incrementing content version to {ContentVersion}", _contentVersion);
            InvalidateTextLayoutCache();
            Log.Debug("[Button] OnDependencyPropertyChanged TextLayoutCache invalidated");
            InvalidateIntrinsicNoWrapMeasureCache();
            Log.Debug("[Button] OnDependencyPropertyChanged IntrinsicNoWrapMeasureCache invalidated");
        }
        else if (args.Property == FontSizeProperty ||
                 args.Property == TextWrappingProperty ||
                 args.Property == FontFamilyProperty ||
                 args.Property == FontWeightProperty ||
                 args.Property == FontStyleProperty)
        {
            Log.Debug("[Button] OnDependencyPropertyChanged font/text property changed, property={Property}", args.Property);
            InvalidateTextLayoutCache();
            Log.Debug("[Button] OnDependencyPropertyChanged TextLayoutCache invalidated");
            InvalidateIntrinsicNoWrapMeasureCache();
            Log.Debug("[Button] OnDependencyPropertyChanged IntrinsicNoWrapMeasureCache invalidated");
        }
        else
        {
            Log.Debug("[Button] OnDependencyPropertyChanged untracked property={Property}", args.Property);
        }
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Button] OnRender entered with spriteBatch={SpriteBatch}", spriteBatch);
        var start = Stopwatch.GetTimestamp();
        try
        {
            base.OnRender(spriteBatch);
            Log.Debug("[Button] OnRender base completed");

            if (HasTemplateRoot)
            {
                Log.Debug("[Button] OnRender early exit, HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);
                return;
            }

            RenderChrome(spriteBatch, LayoutSlot);
            Log.Debug("[Button] OnRender RenderChrome completed");

            var renderPlan = PrepareTextRenderPlan(LayoutSlot);
            Log.Debug("[Button] OnRender PrepareTextRenderPlan returned renderPlan={HasValue}", renderPlan.HasValue);

            if (!renderPlan.HasValue)
            {
                Log.Debug("[Button] OnRender early exit, render plan has no value");
                return;
            }

            DrawTextRenderPlan(spriteBatch, renderPlan.Value);
            Log.Debug("[Button] OnRender DrawTextRenderPlan completed");
        }
        finally
        {
            var elapsed = Stopwatch.GetTimestamp() - start;
            _renderElapsedTicks += elapsed;
            Log.Debug("[Button] OnRender completed, elapsedTicks={ElapsedTicks}", elapsed);
        }
    }

    protected override bool ShouldCreateImplicitContentElement(object? content, DataTemplate? selectedTemplate)
    {
        Log.Debug("[Button] ShouldCreateImplicitContentElement entered with content={Content}, selectedTemplate={SelectedTemplate}", content, selectedTemplate);
        var result = content is UIElement || selectedTemplate != null;
        Log.Debug("[Button] ShouldCreateImplicitContentElement returning={Result}", result);
        return result;
    }

    protected string GetDisplayContentText()
    {
        Log.Debug("[Button] GetDisplayContentText entered");
        if (ContentElement != null || Content == null)
        {
            Log.Debug("[Button] GetDisplayContentText early exit, ContentElement={ContentElement}, Content={Content}", ContentElement, Content);
            return string.Empty;
        }

        var result = Label.ExtractAutomationText(Content);
        Log.Debug("[Button] GetDisplayContentText returning={Result}", result);
        return result;
    }

    private string GetSelfRenderedContentText()
    {
        Log.Debug("[Button] GetSelfRenderedContentText entered");
        var result = CanUsePlainTextMeasureFastPath() ? GetDisplayContentText() : string.Empty;
        Log.Debug("[Button] GetSelfRenderedContentText returning={Result}", result);
        return result;
    }

    private TextLayout.TextLayoutResult ResolveTextLayout(string text, float availableWidth)
    {
        Log.Debug("[Button] ResolveTextLayout entered with text={Text}, availableWidth={AvailableWidth}", text, availableWidth);
        var start = Stopwatch.GetTimestamp();
        try
        {
            var typography = UiTextRenderer.ResolveTypography(this, FontSize);
            Log.Debug("[Button] ResolveTextLayout resolved typography={Typography}, FontSize={FontSize}", typography, FontSize);

            if (_hasTextLayoutCache &&
                _textLayoutCacheTextVersion == _contentVersion &&
                Nullable.Equals(_textLayoutCacheTypography, typography) &&
                WidthMatches(_textLayoutCacheFontSize, FontSize) &&
                _textLayoutCacheWrapping == TextWrapping &&
                WidthMatches(_textLayoutCacheWidth, availableWidth))
            {
                Log.Debug("[Button] ResolveTextLayout cache hit, returning cached result");
                _textLayoutCacheHitCount++;
                return _textLayoutCacheResult;
            }

            Log.Debug("[Button] ResolveTextLayout cache miss, computing new layout");
            _textLayoutCacheMissCount++;
            var result = TextLayout.Layout(text, typography, FontSize, availableWidth, TextWrapping);
            Log.Debug("[Button] ResolveTextLayout layout computed, result Lines={LineCount}", result.Lines.Count);

            _textLayoutCacheTextVersion = _contentVersion;
            _textLayoutCacheWidth = availableWidth;
            _textLayoutCacheTypography = typography;
            _textLayoutCacheFontSize = FontSize;
            _textLayoutCacheWrapping = TextWrapping;
            _textLayoutCacheResult = result;
            _hasTextLayoutCache = true;
            Log.Debug("[Button] ResolveTextLayout cache updated, returning result");
            return result;
        }
        finally
        {
            var elapsed = Stopwatch.GetTimestamp() - start;
            _resolveTextLayoutElapsedTicks += elapsed;
            Log.Debug("[Button] ResolveTextLayout completed, elapsedTicks={ElapsedTicks}", elapsed);
        }
    }

    private void InvalidateTextLayoutCache()
    {
        Log.Debug("[Button] InvalidateTextLayoutCache entered");
        _textLayoutInvalidationCount++;
        Log.Debug("[Button] InvalidateTextLayoutCache incrementing invalidation count to {Count}", _textLayoutInvalidationCount);

        _hasTextLayoutCache = false;
        _textLayoutCacheTextVersion = -1;
        _textLayoutCacheWidth = float.NaN;
        _textLayoutCacheTypography = null;
        _textLayoutCacheFontSize = float.NaN;
        _textLayoutCacheWrapping = TextWrapping.NoWrap;
        _textLayoutCacheResult = TextLayout.TextLayoutResult.Empty;

        Log.Debug("[Button] InvalidateTextLayoutCache completed");
    }

    private void InvalidateIntrinsicNoWrapMeasureCache()
    {
        Log.Debug("[Button] InvalidateIntrinsicNoWrapMeasureCache entered");
        _intrinsicNoWrapMeasureInvalidationCount++;
        Log.Debug("[Button] InvalidateIntrinsicNoWrapMeasureCache incrementing invalidation count to {Count}", _intrinsicNoWrapMeasureInvalidationCount);

        _hasIntrinsicNoWrapMeasureCache = false;
        _intrinsicNoWrapMeasureTextVersion = -1;
        _intrinsicNoWrapMeasureTypography = null;
        _intrinsicNoWrapMeasureFontSize = float.NaN;
        _intrinsicNoWrapMeasureSize = Vector2.Zero;

        Log.Debug("[Button] InvalidateIntrinsicNoWrapMeasureCache completed");
    }

    private bool CanUsePlainTextMeasureFastPath()
    {
        Log.Debug("[Button] CanUsePlainTextMeasureFastPath entered");
        var result = Template == null &&
               !HasTemplateRoot &&
               ContentElement == null &&
               ContentTemplate == null &&
               ContentTemplateSelector == null;
        Log.Debug("[Button] CanUsePlainTextMeasureFastPath returning={Result}, Template={Template}, HasTemplateRoot={HasTemplateRoot}, ContentElement={ContentElement}, ContentTemplate={ContentTemplate}, ContentTemplateSelector={ContentTemplateSelector}",
            result, Template, HasTemplateRoot, ContentElement, ContentTemplate, ContentTemplateSelector);
        return result;
    }

    private Vector2 MeasurePlainTextButton(Vector2 availableSize, string text)
    {
        Log.Debug("[Button] MeasurePlainTextButton entered with availableSize={AvailableSize}, text={Text}", availableSize, text);
        var padding = Padding;
        var border = BorderThickness * 2f;
        var desired = new Vector2(padding.Horizontal + border, padding.Vertical + border);
        Log.Debug("[Button] MeasurePlainTextButton initial desired={Desired}, padding={Padding}, border={Border}", desired, padding, border);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[Button] MeasurePlainTextButton early exit, text is empty");
            return desired;
        }

        var innerAvailableWidth = MathF.Max(0f, availableSize.X - padding.Horizontal - border);
        Log.Debug("[Button] MeasurePlainTextButton innerAvailableWidth={InnerAvailableWidth}", innerAvailableWidth);

        var textSize = CanUseIntrinsicNoWrapTextMeasure()
            ? ResolveIntrinsicNoWrapMeasurePath(text)
            : ResolveTextLayoutMeasurePath(text, innerAvailableWidth);
        Log.Debug("[Button] MeasurePlainTextButton textSize={TextSize}", textSize);

        desired.X = MathF.Max(desired.X, textSize.X + padding.Horizontal + border);
        desired.Y = MathF.Max(desired.Y, textSize.Y + padding.Vertical + border);
        Log.Debug("[Button] MeasurePlainTextButton returning desired={Desired}", desired);
        return desired;
    }

    private Vector2 ResolveIntrinsicNoWrapMeasurePath(string text)
    {
        Log.Debug("[Button] ResolveIntrinsicNoWrapMeasurePath entered with text={Text}", text);
        _intrinsicNoWrapMeasurePathCount++;
        Log.Debug("[Button] ResolveIntrinsicNoWrapMeasurePath path count now {Count}", _intrinsicNoWrapMeasurePathCount);
        var result = ResolveIntrinsicNoWrapTextSize(text);
        Log.Debug("[Button] ResolveIntrinsicNoWrapMeasurePath returning={Result}", result);
        return result;
    }

    private Vector2 ResolveTextLayoutMeasurePath(string text, float availableWidth)
    {
        Log.Debug("[Button] ResolveTextLayoutMeasurePath entered with text={Text}, availableWidth={AvailableWidth}", text, availableWidth);
        _textLayoutMeasurePathCount++;
        Log.Debug("[Button] ResolveTextLayoutMeasurePath path count now {Count}", _textLayoutMeasurePathCount);
        var result = ResolveTextLayout(text, availableWidth).Size;
        Log.Debug("[Button] ResolveTextLayoutMeasurePath returning={Result}", result);
        return result;
    }

    internal bool HasAvailableIndependentDesiredSizeForUniformGrid()
    {
        Log.Debug("[Button] HasAvailableIndependentDesiredSizeForUniformGrid entered");
        var result = TextWrapping == TextWrapping.NoWrap && CanUsePlainTextMeasureFastPath();
        Log.Debug("[Button] HasAvailableIndependentDesiredSizeForUniformGrid returning={Result}", result);
        return result;
    }

    private bool CanUseIntrinsicNoWrapTextMeasure()
    {
        Log.Debug("[Button] CanUseIntrinsicNoWrapTextMeasure entered");
        var text = GetDisplayContentText();
        Log.Debug("[Button] CanUseIntrinsicNoWrapTextMeasure got text={Text}", text);

        var result = TextWrapping == TextWrapping.NoWrap &&
               !string.IsNullOrEmpty(text) &&
               text.IndexOfAny(['\r', '\n']) < 0;
        Log.Debug("[Button] CanUseIntrinsicNoWrapTextMeasure returning={Result}, TextWrapping={TextWrapping}, text empty={TextEmpty}, contains newlines={ContainsNewlines}",
            result, TextWrapping, string.IsNullOrEmpty(text), text.IndexOfAny(['\r', '\n']) >= 0);
        return result;
    }

    private Vector2 ResolveIntrinsicNoWrapTextSize(string text)
    {
        Log.Debug("[Button] ResolveIntrinsicNoWrapTextSize entered with text={Text}", text);
        var typography = UiTextRenderer.ResolveTypography(this, FontSize);
        Log.Debug("[Button] ResolveIntrinsicNoWrapTextSize typography={Typography}, FontSize={FontSize}", typography, FontSize);

        if (_hasIntrinsicNoWrapMeasureCache &&
            _intrinsicNoWrapMeasureTextVersion == _contentVersion &&
            Nullable.Equals(_intrinsicNoWrapMeasureTypography, typography) &&
            WidthMatches(_intrinsicNoWrapMeasureFontSize, FontSize))
        {
            Log.Debug("[Button] ResolveIntrinsicNoWrapTextSize cache hit");
            _intrinsicNoWrapMeasureCacheHitCount++;
            return _intrinsicNoWrapMeasureSize;
        }

        Log.Debug("[Button] ResolveIntrinsicNoWrapTextSize cache miss");
        _intrinsicNoWrapMeasureCacheMissCount++;
        var size = new Vector2(
            UiTextRenderer.MeasureWidth(typography, text),
            UiTextRenderer.GetLineHeight(typography));
        Log.Debug("[Button] ResolveIntrinsicNoWrapTextSize computed size={Size}", size);

        _intrinsicNoWrapMeasureTextVersion = _contentVersion;
        _intrinsicNoWrapMeasureTypography = typography;
        _intrinsicNoWrapMeasureFontSize = FontSize;
        _intrinsicNoWrapMeasureSize = size;
        _hasIntrinsicNoWrapMeasureCache = true;
        Log.Debug("[Button] ResolveIntrinsicNoWrapTextSize cache updated, returning size={Size}", size);
        return size;
    }

    private void RenderChrome(SpriteBatch spriteBatch, LayoutRect slot)
    {
        Log.Debug("[Button] RenderChrome entered with spriteBatch={SpriteBatch}, slot={Slot}", spriteBatch, slot);
        var start = Stopwatch.GetTimestamp();
        try
        {
            UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);
            Log.Debug("[Button] RenderChrome background drawn, Background={Background}, Opacity={Opacity}", Background, Opacity);

            if (BorderThickness <= 0f)
            {
                Log.Debug("[Button] RenderChrome early exit, BorderThickness={BorderThickness}", BorderThickness);
                return;
            }

            var thickness = BorderThickness;
            Log.Debug("[Button] RenderChrome drawing borders with thickness={Thickness}", thickness);

            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, slot.Width, thickness), BorderBrush, Opacity);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y + slot.Height - thickness, slot.Width, thickness),
                BorderBrush,
                Opacity);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, thickness, slot.Height), BorderBrush, Opacity);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X + slot.Width - thickness, slot.Y, thickness, slot.Height),
                BorderBrush,
                Opacity);
            Log.Debug("[Button] RenderChrome all borders drawn");
        }
        finally
        {
            var elapsed = Stopwatch.GetTimestamp() - start;
            _renderChromeElapsedTicks += elapsed;
            Log.Debug("[Button] RenderChrome completed, elapsedTicks={ElapsedTicks}", elapsed);
        }
    }

    private void DrawTextRenderPlan(SpriteBatch spriteBatch, ButtonTextRenderPlan renderPlan)
    {
        Log.Debug("[Button] DrawTextRenderPlan entered with spriteBatch={SpriteBatch}, lineCount={LineCount}", spriteBatch, renderPlan.LineDraws.Count);
        var start = Stopwatch.GetTimestamp();
        try
        {
            for (var i = 0; i < renderPlan.LineDraws.Count; i++)
            {
                Log.Debug("[Button] DrawTextRenderPlan processing line index={Index}", i);
                var lineDraw = renderPlan.LineDraws[i];
                UiTextRenderer.DrawString(spriteBatch, this, lineDraw.Text, lineDraw.Position, Foreground * Opacity, FontSize, opaqueBackground: true);
                _renderTextDrawDispatchCallCount++;
                Log.Debug("[Button] DrawTextRenderPlan dispatched line index={Index}, text={Text}, position={Position}", i, lineDraw.Text, lineDraw.Position);
            }
        }
        finally
        {
            var elapsed = Stopwatch.GetTimestamp() - start;
            _renderTextDrawDispatchElapsedTicks += elapsed;
            Log.Debug("[Button] DrawTextRenderPlan completed, elapsedTicks={ElapsedTicks}, total calls={CallCount}", elapsed, _renderTextDrawDispatchCallCount);
        }
    }

    private ButtonTextRenderPlan? PrepareTextRenderPlan(LayoutRect slot)
    {
        Log.Debug("[Button] PrepareTextRenderPlan entered with slot={Slot}", slot);
        var start = Stopwatch.GetTimestamp();
        try
        {
            var text = GetSelfRenderedContentText();
            Log.Debug("[Button] PrepareTextRenderPlan got text={Text}", text);

            if (string.IsNullOrEmpty(text))
            {
                Log.Debug("[Button] PrepareTextRenderPlan early exit, text is empty");
                return null;
            }

            var padding = Padding;
            var left = slot.X + padding.Left + BorderThickness;
            var right = slot.X + slot.Width - padding.Right - BorderThickness;
            var top = slot.Y + padding.Top + BorderThickness;
            var bottom = slot.Y + slot.Height - padding.Bottom - BorderThickness;
            Log.Debug("[Button] PrepareTextRenderPlan computed bounds left={Left}, right={Right}, top={Top}, bottom={Bottom}", left, right, top, bottom);

            var maxTextWidth = MathF.Max(0f, right - left);
            var maxTextHeight = MathF.Max(0f, bottom - top);
            Log.Debug("[Button] PrepareTextRenderPlan maxTextWidth={MaxTextWidth}, maxTextHeight={MaxTextHeight}", maxTextWidth, maxTextHeight);

            if (maxTextWidth <= 0f || maxTextHeight <= 0f)
            {
                Log.Warning("[Button] PrepareTextRenderPlan early exit, maxTextWidth={MaxTextWidth} or maxTextHeight={MaxTextHeight} is zero/negative", maxTextWidth, maxTextHeight);
                return null;
            }

            var availableWidth = TextWrapping == TextWrapping.NoWrap
                ? float.PositiveInfinity
                : maxTextWidth;
            Log.Debug("[Button] PrepareTextRenderPlan availableWidth={AvailableWidth}, TextWrapping={TextWrapping}", availableWidth, TextWrapping);

            var layout = ResolveTextLayout(text, availableWidth);
            Log.Debug("[Button] PrepareTextRenderPlan layout resolved, lineCount={LineCount}", layout.Lines.Count);

            var textX = layout.Size.X <= maxTextWidth
                ? left + ((maxTextWidth - layout.Size.X) / 2f)
                : left;
            var textY = layout.Size.Y <= maxTextHeight
                ? top + ((maxTextHeight - layout.Size.Y) / 2f)
                : top;
            Log.Debug("[Button] PrepareTextRenderPlan textX={TextX}, textY={TextY}", textX, textY);

            var lineSpacing = UiTextRenderer.GetLineHeight(this, FontSize);
            var lineDraws = new ButtonTextLineDraw[layout.Lines.Count];
            var lineDrawCount = 0;

            Log.Debug("[Button] PrepareTextRenderPlan iterating layout lines, total={LineCount}", layout.Lines.Count);
            for (var i = 0; i < layout.Lines.Count; i++)
            {
                Log.Debug("[Button] PrepareTextRenderPlan processing layout line index={Index}", i);
                var line = layout.Lines[i];
                if (line.Length == 0)
                {
                    Log.Debug("[Button] PrepareTextRenderPlan skipping empty line at index={Index}", i);
                    continue;
                }

                var lineWidth = ResolveRenderedLineWidth(layout, i, line, FontSize);
                var lineX = lineWidth <= maxTextWidth
                    ? left + ((maxTextWidth - lineWidth) / 2f)
                    : left;
                var linePosition = new Vector2(lineX, textY + (i * lineSpacing));
                lineDraws[lineDrawCount++] = new ButtonTextLineDraw(line, linePosition);
                Log.Debug("[Button] PrepareTextRenderPlan added line draw index={Index}, line={Line}, lineX={LineX}, lineY={LineY}", i, line, lineX, linePosition.Y);
            }

            _renderTextPreparationCallCount++;
            Log.Debug("[Button] PrepareTextRenderPlan call count now {Count}, lineDrawCount={LineDrawCount}", _renderTextPreparationCallCount, lineDrawCount);

            var result = new ButtonTextRenderPlan(
                layout,
                lineSpacing,
                lineDrawCount == lineDraws.Length
                    ? lineDraws
                    : lineDraws.AsSpan(0, lineDrawCount).ToArray());
            Log.Debug("[Button] PrepareTextRenderPlan returning result with lineDrawCount={LineDrawCount}", lineDrawCount);
            return result;
        }
        finally
        {
            var elapsed = Stopwatch.GetTimestamp() - start;
            _renderTextPreparationElapsedTicks += elapsed;
            Log.Debug("[Button] PrepareTextRenderPlan completed, elapsedTicks={ElapsedTicks}", elapsed);
        }
    }

    internal ButtonTextRenderPlan? PrepareTextRenderPlanForTests(LayoutRect slot)
    {
        Log.Debug("[Button] PrepareTextRenderPlanForTests entered with slot={Slot}", slot);
        var result = PrepareTextRenderPlan(slot);
        Log.Debug("[Button] PrepareTextRenderPlanForTests returning={Result}", result.HasValue);
        return result;
    }

    internal static float ResolveRenderedLineWidth(
        TextLayout.TextLayoutResult layout,
        int lineIndex,
        string line,
        float fontSize)
    {
        Log.Debug("[Button] ResolveRenderedLineWidth entered with lineIndex={LineIndex}, line={Line}, fontSize={FontSize}", lineIndex, line, fontSize);

        if (lineIndex < layout.LineWidths.Count)
        {
            Log.Debug("[Button] ResolveRenderedLineWidth cache hit, returning cached width={Width}", layout.LineWidths[lineIndex]);
            return layout.LineWidths[lineIndex];
        }

        Log.Warning("[Button] ResolveRenderedLineWidth cache miss, lineIndex={LineIndex} >= LineWidths.Count={LineWidthsCount}", lineIndex, layout.LineWidths.Count);
        _renderLineWidthFallbackCount++;
        var result = UiTextRenderer.MeasureWidth(line, fontSize);
        Log.Debug("[Button] ResolveRenderedLineWidth fallback count now {Count}, returning={Result}", _renderLineWidthFallbackCount, result);
        return result;
    }

    internal static int GetRenderLineWidthFallbackCountForTests()
    {
        Log.Debug("[Button] GetRenderLineWidthFallbackCountForTests entered, returning={Count}", _renderLineWidthFallbackCount);
        return _renderLineWidthFallbackCount;
    }

    internal static void ResetRenderLineWidthFallbackCountForTests()
    {
        Log.Debug("[Button] ResetRenderLineWidthFallbackCountForTests entered, previous count={Count}", _renderLineWidthFallbackCount);
        _renderLineWidthFallbackCount = 0;
        Log.Debug("[Button] ResetRenderLineWidthFallbackCountForTests completed");
    }

    internal static ButtonTimingSnapshot GetTimingSnapshotForTests()
    {
        Log.Debug("[Button] GetTimingSnapshotForTests entered");
        var result = new ButtonTimingSnapshot(
            _measureOverrideElapsedTicks,
            _renderElapsedTicks,
            _resolveTextLayoutElapsedTicks,
            _renderChromeElapsedTicks,
            _renderTextPreparationElapsedTicks,
            _renderTextDrawDispatchElapsedTicks,
            _renderTextPreparationCallCount,
            _renderTextDrawDispatchCallCount,
            _contentPropertyChangedCount,
            _textLayoutCacheHitCount,
            _textLayoutCacheMissCount,
            _intrinsicNoWrapMeasureCacheHitCount,
            _intrinsicNoWrapMeasureCacheMissCount,
            _textLayoutInvalidationCount,
            _intrinsicNoWrapMeasureInvalidationCount,
            _plainTextMeasureFastPathCount,
            _intrinsicNoWrapMeasurePathCount,
            _textLayoutMeasurePathCount);
        Log.Debug("[Button] GetTimingSnapshotForTests returning snapshot");
        return result;
    }

    internal static void ResetTimingForTests()
    {
        Log.Debug("[Button] ResetTimingForTests entered");
        _measureOverrideElapsedTicks = 0;
        _renderElapsedTicks = 0;
        _resolveTextLayoutElapsedTicks = 0;
        _renderChromeElapsedTicks = 0;
        _renderTextPreparationElapsedTicks = 0;
        _renderTextDrawDispatchElapsedTicks = 0;
        _renderTextPreparationCallCount = 0;
        _renderTextDrawDispatchCallCount = 0;
        _contentPropertyChangedCount = 0;
        _textLayoutCacheHitCount = 0;
        _textLayoutCacheMissCount = 0;
        _intrinsicNoWrapMeasureCacheHitCount = 0;
        _intrinsicNoWrapMeasureCacheMissCount = 0;
        _textLayoutInvalidationCount = 0;
        _intrinsicNoWrapMeasureInvalidationCount = 0;
        _plainTextMeasureFastPathCount = 0;
        _intrinsicNoWrapMeasurePathCount = 0;
        _textLayoutMeasurePathCount = 0;
        Log.Debug("[Button] ResetTimingForTests completed, all timing counters reset to zero");
    }

    private static bool WidthMatches(float cached, float current)
    {
        Log.Debug("[Button] WidthMatches entered with cached={Cached}, current={Current}", cached, current);

        if (float.IsNaN(cached) && float.IsNaN(current))
        {
            Log.Debug("[Button] WidthMatches both NaN, returning true");
            return true;
        }

        if (float.IsInfinity(cached) || float.IsInfinity(current))
        {
            var result = float.IsPositiveInfinity(cached) == float.IsPositiveInfinity(current) &&
                   float.IsNegativeInfinity(cached) == float.IsNegativeInfinity(current);
            Log.Debug("[Button] WidthMatches infinity check result={Result}", result);
            return result;
        }

        var matches = MathF.Abs(cached - current) < 0.01f;
        Log.Debug("[Button] WidthMatches numeric comparison result={Result}, diff={Diff}", matches, MathF.Abs(cached - current));
        return matches;
    }

    private static Style BuildDefaultButtonStyle()
    {
        Log.Debug("[Button] BuildDefaultButtonStyle entered");
        var style = new Style(typeof(Button));
        Log.Debug("[Button] BuildDefaultButtonStyle created empty style");

        var hoverTrigger = new Trigger(IsMouseOverProperty, true);
        hoverTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(65, 65, 65)));
        Log.Debug("[Button] BuildDefaultButtonStyle added hover trigger");

        var pressedTrigger = new Trigger(IsPressedProperty, true);
        pressedTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(28, 28, 28)));
        Log.Debug("[Button] BuildDefaultButtonStyle added pressed trigger");

        var disabledTrigger = new Trigger(IsEnabledProperty, false);
        disabledTrigger.Setters.Add(new Setter(BackgroundProperty, new Color(34, 34, 34)));
        disabledTrigger.Setters.Add(new Setter(ForegroundProperty, new Color(180, 180, 180)));
        Log.Debug("[Button] BuildDefaultButtonStyle added disabled trigger");

        style.Triggers.Add(hoverTrigger);
        style.Triggers.Add(pressedTrigger);
        style.Triggers.Add(disabledTrigger);
        Log.Debug("[Button] BuildDefaultButtonStyle returning style with {TriggerCount} triggers", style.Triggers.Count);

        return style;
    }

    protected override Style? GetFallbackStyle()
    {
        Log.Debug("[Button] GetFallbackStyle entered");
        var result = DefaultButtonStyle.Value;
        Log.Debug("[Button] GetFallbackStyle returning={Result}", result);
        return result;
    }

    private void RaiseClickEvent()
    {
        Log.Debug("[Button] RaiseClickEvent entered");
        var args = new RoutedSimpleEventArgs(ClickEvent);
        RaiseRoutedEvent(ClickEvent, args);
        Log.Debug("[Button] RaiseClickEvent completed");
    }

    internal void SetMouseOverFromInput(bool isMouseOver)
    {
        Log.Debug("[Button] SetMouseOverFromInput entered with isMouseOver={IsMouseOver}", isMouseOver);

        if (IsMouseOver == isMouseOver)
        {
            Log.Debug("[Button] SetMouseOverFromInput early exit, IsMouseOver already={IsMouseOver}", isMouseOver);
            return;
        }

        IsMouseOver = isMouseOver;
        Log.Debug("[Button] SetMouseOverFromInput updated IsMouseOver to {IsMouseOver}", isMouseOver);
    }

    internal void SetPressedFromInput(bool isPressed)
    {
        Log.Debug("[Button] SetPressedFromInput entered with isPressed={IsPressed}", isPressed);

        if (IsPressed == isPressed)
        {
            Log.Debug("[Button] SetPressedFromInput early exit, IsPressed already={IsPressed}", isPressed);
            return;
        }

        IsPressed = isPressed;
        Log.Debug("[Button] SetPressedFromInput updated IsPressed to {IsPressed}", isPressed);
    }

    internal void InvokeFromInput()
    {
        Log.Debug("[Button] InvokeFromInput entered");
        OnClick();
        Log.Debug("[Button] InvokeFromInput completed");
    }
}

internal readonly record struct ButtonTimingSnapshot(
    long MeasureOverrideElapsedTicks,
    long RenderElapsedTicks,
    long ResolveTextLayoutElapsedTicks,
    long RenderChromeElapsedTicks,
    long RenderTextPreparationElapsedTicks,
    long RenderTextDrawDispatchElapsedTicks,
    int RenderTextPreparationCallCount,
    int RenderTextDrawDispatchCallCount,
    int ContentPropertyChangedCount,
    int TextLayoutCacheHitCount,
    int TextLayoutCacheMissCount,
    int IntrinsicNoWrapMeasureCacheHitCount,
    int IntrinsicNoWrapMeasureCacheMissCount,
    int TextLayoutInvalidationCount,
    int IntrinsicNoWrapMeasureInvalidationCount,
    int PlainTextMeasureFastPathCount,
    int IntrinsicNoWrapMeasurePathCount,
    int TextLayoutMeasurePathCount);

internal readonly record struct ButtonTextRenderPlan(
    TextLayout.TextLayoutResult Layout,
    float LineSpacing,
    IReadOnlyList<ButtonTextLineDraw> LineDraws);

internal readonly record struct ButtonTextLineDraw(
    string Text,
    Vector2 Position);
