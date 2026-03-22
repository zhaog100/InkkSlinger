using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public delegate void RenderSurfaceDrawEventHandler(SpriteBatch spriteBatch, Rectangle bounds);

public class RenderSurface : SurfacePresenterBase, IUiRootUpdateParticipant
{
    public static readonly DependencyProperty SurfaceProperty =
        DependencyProperty.Register(
            nameof(Surface),
            typeof(ImageSource),
            typeof(RenderSurface),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is RenderSurface renderSurface)
                    {
                        renderSurface.InvalidateResolvedSurfaceCache();
                    }
                }));

    private static readonly object DrawOverrideCacheLock = new();
    private static readonly Dictionary<Type, bool> DrawOverrideCache = new();
    private static IRenderSurfaceManagedBackend _managedBackend = new DefaultRenderSurfaceManagedBackend();
    private static readonly Serilog.ILogger Log = Logger.GetFor<RenderSurface>();

    private readonly bool _hasDrawSurfaceOverride;
    private RenderSurfaceDrawEventHandler? _drawSurface;
    private IRenderSurfaceManagedSession? _managedSession;
    private ImageSource? _managedSurface;
    private GraphicsDevice? _managedGraphicsDevice;
    private Point _managedPixelSize;
    private bool _managedSurfaceDirty;

    public RenderSurface()
    {
        Log.Debug("[RenderSurface] Constructor entered");
        _hasDrawSurfaceOverride = DetectDrawSurfaceOverride(GetType());
        Log.Debug("[RenderSurface] Constructor completed, HasDrawSurfaceOverride={HasDrawSurfaceOverride}", _hasDrawSurfaceOverride);
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public ImageSource? Surface
    {
        get
        {
            var value = GetValue<ImageSource>(SurfaceProperty);
            Log.Debug("[RenderSurface] Surface getter returned {Surface}", value);
            return value;
        }
        set
        {
            Log.Debug("[RenderSurface] Surface setter called with {Surface}", value);
            SetValue(SurfaceProperty, value);
        }
    }

    public event RenderSurfaceDrawEventHandler? DrawSurface
    {
        add
        {
            Log.Debug("[RenderSurface] DrawSurface add accessor entered");
            var wasManagedModeActive = IsManagedModeActive;
            Log.Debug("[RenderSurface] DrawSurface add: WasManagedModeActive={WasManagedModeActive}", wasManagedModeActive);
            _drawSurface += value;
            HandleDrawSurfaceSubscriptionMutation(wasManagedModeActive);
            Log.Debug("[RenderSurface] DrawSurface add accessor completed");
        }
        remove
        {
            Log.Debug("[RenderSurface] DrawSurface remove accessor entered");
            var wasManagedModeActive = IsManagedModeActive;
            Log.Debug("[RenderSurface] DrawSurface remove: WasManagedModeActive={WasManagedModeActive}", wasManagedModeActive);
            _drawSurface -= value;
            HandleDrawSurfaceSubscriptionMutation(wasManagedModeActive);
            Log.Debug("[RenderSurface] DrawSurface remove accessor completed");
        }
    }

    protected virtual bool IsFrameUpdateActive => false;

    protected override ImageSource? RequestedSurface => IsManagedModeActive ? _managedSurface : Surface;

    public void Present(ImageSource? surface)
    {
        Log.Debug("[RenderSurface] Present(ImageSource) entered with surface={Surface}", surface);
        if (ReferenceEquals(Surface, surface))
        {
            Log.Debug("[RenderSurface] Present(ImageSource): surface is same reference, checking null");
            if (surface != null)
            {
                Log.Debug("[RenderSurface] Present(ImageSource): surface is non-null, calling InvalidateVisual");
                InvalidateVisual();
            }

            Log.Debug("[RenderSurface] Present(ImageSource) early return (same reference)");
            return;
        }

        Log.Information("[RenderSurface] Present(ImageSource): surface changed, assigning new surface");
        Surface = surface;
        Log.Debug("[RenderSurface] Present(ImageSource) completed");
    }

    public void Present(Texture2D surface)
    {
        Log.Debug("[RenderSurface] Present(Texture2D) entered with surface={Surface}", surface);
        ArgumentNullException.ThrowIfNull(surface);

        var currentSurface = Surface;
        Log.Debug("[RenderSurface] Present(Texture2D): currentSurface={CurrentSurface}", currentSurface);
        if (currentSurface?.Texture == surface &&
            currentSurface.PixelWidth == surface.Width &&
            currentSurface.PixelHeight == surface.Height)
        {
            Log.Debug("[RenderSurface] Present(Texture2D): texture matches in size, calling InvalidateVisual and returning early");
            InvalidateVisual();
            return;
        }

        Log.Information("[RenderSurface] Present(Texture2D): creating new ImageSource from texture");
        Surface = ImageSource.FromTexture(surface);
        Log.Debug("[RenderSurface] Present(Texture2D) completed");
    }

    public void RefreshSurface()
    {
        Log.Debug("[RenderSurface] RefreshSurface entered");
        if (IsManagedModeActive || ResolveManualSurface() != null)
        {
            Log.Debug("[RenderSurface] RefreshSurface: condition met, calling InvalidateVisual");
            InvalidateVisual();
        }
        else
        {
            Log.Debug("[RenderSurface] RefreshSurface: condition not met, no action");
        }

        Log.Debug("[RenderSurface] RefreshSurface completed");
    }

    public void ClearSurface()
    {
        Log.Debug("[RenderSurface] ClearSurface entered");
        Log.Information("[RenderSurface] ClearSurface: setting Surface to null");
        Surface = null;
        Log.Debug("[RenderSurface] ClearSurface completed");
    }

    public override void InvalidateVisual()
    {
        Log.Debug("[RenderSurface] InvalidateVisual entered");
        Dispatcher.VerifyAccess();
        Log.Debug("[RenderSurface] InvalidateVisual: IsManagedModeActive={IsManagedModeActive}", IsManagedModeActive);
        if (IsManagedModeActive)
        {
            Log.Debug("[RenderSurface] InvalidateVisual: setting _managedSurfaceDirty=true");
            _managedSurfaceDirty = true;
        }

        Log.Debug("[RenderSurface] InvalidateVisual: calling base.InvalidateVisual");
        base.InvalidateVisual();
        Log.Debug("[RenderSurface] InvalidateVisual completed");
    }

    protected virtual void OnDrawSurface(SpriteBatch spriteBatch, Rectangle bounds)
    {
        Log.Debug("[RenderSurface] OnDrawSurface entered with spriteBatch={SpriteBatch}, bounds={Bounds}", spriteBatch, bounds);
        Log.Debug("[RenderSurface] OnDrawSurface completed (base implementation, no-op)");
    }

    protected virtual void OnFrameUpdate(GameTime gameTime)
    {
        Log.Debug("[RenderSurface] OnFrameUpdate entered with gameTime={GameTime}", gameTime?.TotalGameTime);
        _ = gameTime;
        Log.Debug("[RenderSurface] OnFrameUpdate completed (base implementation)");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[RenderSurface] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var result = IsManagedModeActive
            ? Vector2.Zero
            : base.MeasureOverride(availableSize);
        Log.Debug("[RenderSurface] MeasureOverride: IsManagedModeActive={IsManagedModeActive}, result={Result}", IsManagedModeActive, result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[RenderSurface] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        if (IsManagedModeActive)
        {
            Log.Debug("[RenderSurface] ArrangeOverride: IsManagedModeActive=true, calling UpdateManagedPixelSize");
            UpdateManagedPixelSize(finalSize);
        }
        else
        {
            Log.Debug("[RenderSurface] ArrangeOverride: IsManagedModeActive=false, skipping UpdateManagedPixelSize");
        }

        var result = base.ArrangeOverride(finalSize);
        Log.Debug("[RenderSurface] ArrangeOverride completed with result={Result}", result);
        return result;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[RenderSurface] OnRender entered with spriteBatch={SpriteBatch}", spriteBatch);
        Log.Debug("[RenderSurface] OnRender: IsManagedModeActive={IsManagedModeActive}", IsManagedModeActive);
        if (IsManagedModeActive)
        {
            Log.Debug("[RenderSurface] OnRender: calling EnsureManagedSurfaceRendered");
            _ = EnsureManagedSurfaceRendered(spriteBatch);
        }
        else
        {
            Log.Debug("[RenderSurface] OnRender: skipping EnsureManagedSurfaceRendered");
        }

        Log.Debug("[RenderSurface] OnRender: calling base.OnRender");
        base.OnRender(spriteBatch);
        Log.Debug("[RenderSurface] OnRender completed");
    }

    bool IUiRootUpdateParticipant.IsFrameUpdateActive => IsManagedModeActive && IsFrameUpdateActive;

    void IUiRootUpdateParticipant.UpdateFromUiRoot(GameTime gameTime)
    {
        Log.Debug("[RenderSurface] IUiRootUpdateParticipant.UpdateFromUiRoot entered with gameTime={GameTime}", gameTime?.TotalGameTime);
        Log.Debug("[RenderSurface] UpdateFromUiRoot: IsManagedModeActive={IsManagedModeActive}, IsFrameUpdateActive={IsFrameUpdateActive}", IsManagedModeActive, IsFrameUpdateActive);
        if (!IsManagedModeActive || !IsFrameUpdateActive)
        {
            Log.Debug("[RenderSurface] UpdateFromUiRoot early return (not active)");
            return;
        }

        Log.Debug("[RenderSurface] UpdateFromUiRoot: recording update call");
        RecordUpdateCallFromUiRoot();
        Log.Debug("[RenderSurface] UpdateFromUiRoot: calling OnFrameUpdate");
        OnFrameUpdate(gameTime);
        Log.Debug("[RenderSurface] UpdateFromUiRoot completed");
    }

    internal static IRenderSurfaceManagedBackend ManagedBackend
    {
        get
        {
            Log.Debug("[RenderSurface] ManagedBackend getter returned {_ManagedBackend}", _managedBackend);
            return _managedBackend;
        }
        set
        {
            Log.Debug("[RenderSurface] ManagedBackend setter entered with {Backend}", value);
            _managedBackend = value ?? throw new ArgumentNullException(nameof(value));
            Log.Debug("[RenderSurface] ManagedBackend setter completed");
        }
    }

    internal bool IsManagedModeActiveForTests => IsManagedModeActive;

    internal ImageSource? GetDisplayedSurfaceForTests()
    {
        Log.Debug("[RenderSurface] GetDisplayedSurfaceForTests entered");
        var result = RequestedSurface;
        Log.Debug("[RenderSurface] GetDisplayedSurfaceForTests returned {Result}", result);
        return result;
    }

    internal Point GetManagedPixelSizeForTests()
    {
        Log.Debug("[RenderSurface] GetManagedPixelSizeForTests entered");
        var result = _managedPixelSize;
        Log.Debug("[RenderSurface] GetManagedPixelSizeForTests returned {Result}", result);
        return result;
    }

    internal bool HasManagedSessionForTests()
    {
        Log.Debug("[RenderSurface] HasManagedSessionForTests entered");
        var result = _managedSession != null;
        Log.Debug("[RenderSurface] HasManagedSessionForTests returned {Result}", result);
        return result;
    }

    internal bool EnsureManagedSurfaceRenderedForTests(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[RenderSurface] EnsureManagedSurfaceRenderedForTests entered with graphicsDevice={GraphicsDevice}", graphicsDevice);
        var result = EnsureManagedSurfaceRendered(uiSpriteBatch: null, graphicsDeviceOverride: graphicsDevice);
        Log.Debug("[RenderSurface] EnsureManagedSurfaceRenderedForTests returned {Result}", result);
        return result;
    }

    private bool IsManagedModeActive => _drawSurface != null || _hasDrawSurfaceOverride;

    private void HandleDrawSurfaceSubscriptionMutation(bool wasManagedModeActive)
    {
        Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation entered with wasManagedModeActive={WasManagedModeActive}", wasManagedModeActive);
        var isManagedModeActive = IsManagedModeActive;
        Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: isManagedModeActive={IsManagedModeActive}", isManagedModeActive);
        if (wasManagedModeActive != isManagedModeActive)
        {
            Log.Information("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: managed mode state changed from {WasActive} to {IsActive}", wasManagedModeActive, isManagedModeActive);
            if (isManagedModeActive)
            {
                Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: activating managed mode");
                SyncManagedSurfacePresentation();
                _managedSurfaceDirty = true;
                Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: set _managedSurfaceDirty=true, synced presentation");
            }
            else
            {
                Log.Information("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: deactivating managed mode");
                _managedSurfaceDirty = false;
                Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: set _managedSurfaceDirty=false, disposing graphics resources");
                DisposeManagedGraphicsResources(updatePresentationSurface: false);
                if (_managedSurface != null)
                {
                    Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: _managedSurface is non-null, clearing and invalidating cache");
                    _managedSurface = null;
                    InvalidateResolvedSurfaceCache();
                }
            }

            Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: invalidating measure and returning early");
            InvalidateMeasure();
            return;
        }

        Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: managed mode state unchanged");
        if (isManagedModeActive)
        {
            Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation: still active, setting dirty and invalidating visual");
            _managedSurfaceDirty = true;
            InvalidateVisual();
        }

        Log.Debug("[RenderSurface] HandleDrawSurfaceSubscriptionMutation completed");
    }

    private void OnLoaded(object? sender, EventArgs args)
    {
        Log.Debug("[RenderSurface] OnLoaded entered with sender={Sender}, args={Args}", sender, args);
        _ = sender;
        _ = args;
        Log.Debug("[RenderSurface] OnLoaded: IsManagedModeActive={IsManagedModeActive}", IsManagedModeActive);
        if (IsManagedModeActive)
        {
            Log.Information("[RenderSurface] OnLoaded: activating managed mode presentation");
            _managedSurfaceDirty = true;
            SyncManagedSurfacePresentation();
            InvalidateVisual();
            Log.Debug("[RenderSurface] OnLoaded: managed mode activation completed");
        }

        Log.Debug("[RenderSurface] OnLoaded completed");
    }

    private void OnUnloaded(object? sender, EventArgs args)
    {
        Log.Debug("[RenderSurface] OnUnloaded entered with sender={Sender}, args={Args}", sender, args);
        _ = sender;
        _ = args;
        Log.Information("[RenderSurface] OnUnloaded: disposing managed graphics resources");
        DisposeManagedGraphicsResources(updatePresentationSurface: true);
        Log.Debug("[RenderSurface] OnUnloaded completed");
    }

    private void UpdateManagedPixelSize(Vector2 finalSize)
    {
        Log.Debug("[RenderSurface] UpdateManagedPixelSize entered with finalSize={FinalSize}", finalSize);
        var nextPixelSize = new Point(
            Math.Max(0, (int)MathF.Round(finalSize.X)),
            Math.Max(0, (int)MathF.Round(finalSize.Y)));
        Log.Debug("[RenderSurface] UpdateManagedPixelSize: computed nextPixelSize={NextPixelSize}", nextPixelSize);

        if (_managedPixelSize != nextPixelSize)
        {
            Log.Information("[RenderSurface] UpdateManagedPixelSize: pixel size changed from {_ManagedPixelSize} to {NextPixelSize}", _managedPixelSize, nextPixelSize);
            _managedPixelSize = nextPixelSize;
            Log.Debug("[RenderSurface] UpdateManagedPixelSize: disposing graphics resources due to size change");
            DisposeManagedGraphicsResources(updatePresentationSurface: false);
            _managedSurfaceDirty = nextPixelSize.X > 0 && nextPixelSize.Y > 0;
            Log.Debug("[RenderSurface] UpdateManagedPixelSize: set _managedSurfaceDirty={ManagedSurfaceDirty}", _managedSurfaceDirty);
        }
        else
        {
            Log.Debug("[RenderSurface] UpdateManagedPixelSize: pixel size unchanged at {_ManagedPixelSize}", _managedPixelSize);
        }

        Log.Debug("[RenderSurface] UpdateManagedPixelSize: syncing managed surface presentation");
        SyncManagedSurfacePresentation();
        Log.Debug("[RenderSurface] UpdateManagedPixelSize completed");
    }

    private bool EnsureManagedSurfaceRendered(SpriteBatch? uiSpriteBatch, GraphicsDevice? graphicsDeviceOverride = null)
    {
        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered entered with uiSpriteBatch={UiSpriteBatch}, graphicsDeviceOverride={GraphicsDeviceOverride}", uiSpriteBatch, graphicsDeviceOverride);
        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: IsManagedModeActive={IsManagedModeActive}", IsManagedModeActive);
        if (!IsManagedModeActive)
        {
            Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered early return (not active)");
            return false;
        }

        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: _managedPixelSize={ManagedPixelSize}", _managedPixelSize);
        if (_managedPixelSize.X <= 0 || _managedPixelSize.Y <= 0)
        {
            Log.Warning("[RenderSurface] EnsureManagedSurfaceRendered: pixel size is zero or negative, disposing resources and returning false");
            DisposeManagedGraphicsResources(updatePresentationSurface: true);
            _managedSurfaceDirty = false;
            return false;
        }

        var graphicsDevice = graphicsDeviceOverride ?? uiSpriteBatch?.GraphicsDevice;
        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: resolved graphicsDevice={GraphicsDevice}", graphicsDevice);
        if (graphicsDevice == null)
        {
            Log.Warning("[RenderSurface] EnsureManagedSurfaceRendered early return (no graphics device)");
            return false;
        }

        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: _managedSession={ManagedSession}, _managedGraphicsDevice={ManagedGraphicsDevice}, _managedPixelSize={ManagedPixelSize}",
            _managedSession, _managedGraphicsDevice, _managedPixelSize);
        if (_managedSession == null ||
            _managedSession.IsDisposed ||
            !ReferenceEquals(_managedGraphicsDevice, graphicsDevice) ||
            _managedSession.PixelWidth != _managedPixelSize.X ||
            _managedSession.PixelHeight != _managedPixelSize.Y)
        {
            Log.Information("[RenderSurface] EnsureManagedSurfaceRendered: session state changed, recreating managed session");
            DisposeManagedGraphicsResources(updatePresentationSurface: false);
            _managedSession = ManagedBackend.Create(graphicsDevice, _managedPixelSize.X, _managedPixelSize.Y);
            _managedGraphicsDevice = graphicsDevice;
            _managedSurfaceDirty = true;
            SyncManagedSurfacePresentation();
            Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: new session created, session.PixelWidth={PixelWidth}, session.PixelHeight={PixelHeight}",
                _managedSession.PixelWidth, _managedSession.PixelHeight);
        }
        else
        {
            Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: session state unchanged, skipping recreation");
        }

        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered: _managedSurfaceDirty={ManagedSurfaceDirty}", _managedSurfaceDirty);
        if (!_managedSurfaceDirty)
        {
            Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered early return (surface not dirty)");
            return false;
        }

        Log.Information("[RenderSurface] EnsureManagedSurfaceRendered: rendering managed surface");
        _managedSession.Render(uiSpriteBatch, Color.Transparent, InvokeManagedDraw);
        _managedSurfaceDirty = false;
        SyncManagedSurfacePresentation();
        Log.Debug("[RenderSurface] EnsureManagedSurfaceRendered completed and returned true");
        return true;
    }

    private void InvokeManagedDraw(SpriteBatch spriteBatch, Rectangle bounds)
    {
        Log.Debug("[RenderSurface] InvokeManagedDraw entered with spriteBatch={SpriteBatch}, bounds={Bounds}", spriteBatch, bounds);
        Log.Debug("[RenderSurface] InvokeManagedDraw: calling OnDrawSurface");
        OnDrawSurface(spriteBatch, bounds);
        Log.Debug("[RenderSurface] InvokeManagedDraw: _drawSurface={DrawSurface}, invoking if non-null", _drawSurface != null);
        _drawSurface?.Invoke(spriteBatch, bounds);
        Log.Debug("[RenderSurface] InvokeManagedDraw completed");
    }

    private void SyncManagedSurfacePresentation()
    {
        Log.Debug("[RenderSurface] SyncManagedSurfacePresentation entered");
        var nextSurface = ResolveManagedPresentationSurface();
        Log.Debug("[RenderSurface] SyncManagedSurfacePresentation: nextSurface={NextSurface}, _managedSurface={ManagedSurface}", nextSurface, _managedSurface);
        if (ReferenceEquals(_managedSurface, nextSurface))
        {
            Log.Debug("[RenderSurface] SyncManagedSurfacePresentation: surfaces are same reference, early return");
            return;
        }

        Log.Information("[RenderSurface] SyncManagedSurfacePresentation: surface changed, updating and invalidating cache");
        _managedSurface = nextSurface;
        InvalidateResolvedSurfaceCache();
        Log.Debug("[RenderSurface] SyncManagedSurfacePresentation completed");
    }

    private ImageSource? ResolveManagedPresentationSurface()
    {
        Log.Debug("[RenderSurface] ResolveManagedPresentationSurface entered");
        Log.Debug("[RenderSurface] ResolveManagedPresentationSurface: IsManagedModeActive={IsManagedModeActive}, _managedPixelSize={ManagedPixelSize}", IsManagedModeActive, _managedPixelSize);
        if (!IsManagedModeActive || _managedPixelSize.X <= 0 || _managedPixelSize.Y <= 0)
        {
            Log.Debug("[RenderSurface] ResolveManagedPresentationSurface early return null (not active or zero size)");
            return null;
        }

        Log.Debug("[RenderSurface] ResolveManagedPresentationSurface: _managedSession={ManagedSession}, IsDisposed={IsDisposed}", _managedSession != null ? _managedSession.IsDisposed.ToString() : "null");
        if (_managedSession != null && !_managedSession.IsDisposed)
        {
            Log.Debug("[RenderSurface] ResolveManagedPresentationSurface: returning session surface");
            return _managedSession.Surface;
        }

        Log.Debug("[RenderSurface] ResolveManagedPresentationSurface: checking fallback surface _managedSurface={ManagedSurface}", _managedSurface);
        if (_managedSurface != null &&
            _managedSurface.Texture == null &&
            _managedSurface.PixelWidth == _managedPixelSize.X &&
            _managedSurface.PixelHeight == _managedPixelSize.Y)
        {
            Log.Debug("[RenderSurface] ResolveManagedPresentationSurface: returning existing _managedSurface as fallback");
            return _managedSurface;
        }

        Log.Information("[RenderSurface] ResolveManagedPresentationSurface: creating new ImageSource from pixels {Width}x{Height}", _managedPixelSize.X, _managedPixelSize.Y);
        var result = ImageSource.FromPixels(_managedPixelSize.X, _managedPixelSize.Y);
        Log.Debug("[RenderSurface] ResolveManagedPresentationSurface completed with new surface");
        return result;
    }

    private ImageSource? ResolveManualSurface()
    {
        Log.Debug("[RenderSurface] ResolveManualSurface entered");
        var manualSurface = Surface;
        Log.Debug("[RenderSurface] ResolveManualSurface: manualSurface={ManualSurface}", manualSurface);
        if (manualSurface == null)
        {
            Log.Debug("[RenderSurface] ResolveManualSurface early return null (manual surface is null)");
            return null;
        }

        Log.Debug("[RenderSurface] ResolveManualSurface: manualSurface.HasPixelSize={HasPixelSize}", manualSurface.HasPixelSize);
        if (manualSurface.HasPixelSize)
        {
            Log.Debug("[RenderSurface] ResolveManualSurface returning manual surface directly");
            return manualSurface;
        }

        Log.Information("[RenderSurface] ResolveManualSurface: manual surface has no pixel size, calling Resolve");
        var result = manualSurface.Resolve();
        Log.Debug("[RenderSurface] ResolveManualSurface completed with resolved={Result}", result);
        return result;
    }

    private void DisposeManagedGraphicsResources(bool updatePresentationSurface)
    {
        Log.Debug("[RenderSurface] DisposeManagedGraphicsResources entered with updatePresentationSurface={UpdatePresentationSurface}", updatePresentationSurface);
        Log.Debug("[RenderSurface] DisposeManagedGraphicsResources: _managedSession={ManagedSession}", _managedSession != null);
        _managedSession?.Dispose();
        _managedSession = null;
        _managedGraphicsDevice = null;
        Log.Debug("[RenderSurface] DisposeManagedGraphicsResources: session and graphics device cleared");

        if (updatePresentationSurface)
        {
            Log.Debug("[RenderSurface] DisposeManagedGraphicsResources: updatePresentationSurface=true, syncing presentation");
            SyncManagedSurfacePresentation();
        }
        else
        {
            Log.Debug("[RenderSurface] DisposeManagedGraphicsResources: updatePresentationSurface=false, skipping sync");
        }

        Log.Debug("[RenderSurface] DisposeManagedGraphicsResources completed");
    }

    private static bool DetectDrawSurfaceOverride(Type type)
    {
        Log.Debug("[RenderSurface] DetectDrawSurfaceOverride entered with type={Type}", type.FullName);
        lock (DrawOverrideCacheLock)
        {
            Log.Debug("[RenderSurface] DetectDrawSurfaceOverride: checking cache");
            if (DrawOverrideCache.TryGetValue(type, out var cached))
            {
                Log.Debug("[RenderSurface] DetectDrawSurfaceOverride: cache hit, returning {Cached}", cached);
                return cached;
            }

            Log.Debug("[RenderSurface] DetectDrawSurfaceOverride: cache miss, probing OnDrawSurface method via reflection");
            var method = type.GetMethod(
                nameof(OnDrawSurface),
                BindingFlags.Instance | BindingFlags.NonPublic);
            var hasOverride = method?.GetBaseDefinition().DeclaringType != method?.DeclaringType;
            Log.Information("[RenderSurface] DetectDrawSurfaceOverride: type={Type} hasOverride={HasOverride}", type.FullName, hasOverride);
            DrawOverrideCache[type] = hasOverride;
            return hasOverride;
        }
    }
}
