using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UiRoot>();

    private const bool EnableRetainedRenderListByDefault = true;
    private const bool EnableDirtyRegionRenderingByDefault = true;
    private const bool EnableConditionalDrawByDefault = true;
    private static readonly RasterizerState UiRasterizerState = new()
    {
        ScissorTestEnable = true
    };

    private readonly UIElement _visualRoot;
    private readonly FrameworkElement? _layoutRoot;
    private readonly UiRootVisualIndex _visualIndex = new();
    private readonly List<RenderNode> _retainedRenderList = new();
    private readonly Dictionary<UIElement, int> _renderNodeIndices = new();
    private readonly Queue<UIElement> _dirtyRenderQueue = new();
    private readonly HashSet<UIElement> _dirtyRenderSet = new();
    private readonly HashSet<UIElement> _dirtyRenderRootsRequireDeepSync = new();
    private readonly List<DirtyRenderWorkItem> _dirtyRenderWorkItems = new();
    private readonly List<UIElement> _pendingAncestorMetadataRefreshRoots = new();
    private readonly List<UIElement> _ancestorMetadataRefreshBuffer = new();
    private readonly HashSet<UIElement> _ancestorMetadataRefreshSet = new();
    private readonly List<UIElement> _lastSynchronizedDirtyRenderRoots = new();
    private readonly List<DirtyRenderSpan> _lastSynchronizedDirtyRenderSpans = new();
    private readonly List<UIElement> _dirtyRenderCompactionBuffer = new();
    private readonly List<RenderNode> _activeRetainedDrawPath = new();
    private readonly List<UiUpdatePhase> _lastUpdatePhaseOrder = new(5);
    private readonly DirtyRegionTracker _dirtyRegions = new();
    private readonly InputManager _inputManager = new();
    private readonly InputDispatchState _inputState = new();
    private readonly Dictionary<UIElement, CachedInputConnectionState> _inputConnectionCache = new();
    private readonly Dictionary<UIElement, CachedInputAncestorChain> _inputAncestorCache = new();
    private readonly List<UIElement> _inputAncestorBuilder = new();
    private readonly List<UIElement> _openOverlayVisuals = new();
    private readonly List<ContextMenu> _openContextMenus = new();
    private readonly List<UiIndexedUpdateParticipant> _activeUpdateParticipants = new();
    private UIElement? _cachedClickTarget;
    private UIElement? _cachedPointerResolveTarget;
    private Vector2 _cachedPointerResolvePointerPosition;
    private int _cachedPointerResolveStateStamp;
    private bool _hasCachedPointerResolveTarget;
    private UIElement? _lastClickDownTarget;
    private Vector2 _lastClickDownPointerPosition;
    private bool _hasLastClickDownPointerPosition;
    private UIElement? _lastClickUpTarget;
    private Vector2 _lastClickUpPointerPosition;
    private bool _hasLastClickUpPointerPosition;
    private UIElement? _cachedWheelTextInputTarget;
    private ScrollViewer? _cachedWheelScrollViewerTarget;
    private Vector2 _lastWheelPointerPosition;
    private long _lastWheelPreciseRetargetTimestamp;
    private bool _hasLastWheelPointerPosition;
    private int _lastInputHitTestCount;
    private int _lastInputRoutedEventCount;
    private int _lastInputKeyEventCount;
    private int _lastInputTextEventCount;
    private int _lastInputPointerEventCount;
    private double _lastInputCaptureMs;
    private double _lastInputDispatchMs;
    private double _lastInputPointerDispatchMs;
    private double _lastInputPointerTargetResolveMs;
    private double _lastInputHoverUpdateMs;
    private double _lastInputPointerRouteMs;
    private double _lastInputPointerMoveDispatchMs;
    private double _lastInputPointerMoveRoutedEventsMs;
    private double _lastInputPointerMoveHandlerMs;
    private double _lastInputPointerMovePreviewEventMs;
    private double _lastInputPointerMoveBubbleEventMs;
    private double _lastInputPointerResolveContextMenuCheckMs;
    private double _lastInputPointerResolveContextMenuOverlayCandidateMs;
    private double _lastInputPointerResolveContextMenuCachedMenuMs;
    private double _lastInputPointerResolveHoverReuseCheckMs;
    private double _lastInputPointerResolveFinalHitTestMs;
    private double _lastInputToolTipLifecycleMs;
    private double _lastInputCommandRequeryMs;
    private double _lastInputKeyDispatchMs;
    private double _lastInputTextDispatchMs;
    private double _lastVisualUpdateMs;
    private int _clickCpuResolveCachedCount;
    private int _clickCpuResolveCapturedCount;
    private int _clickCpuResolveHoveredCount;
    private int _clickCpuResolveHitTestCount;
    private bool _hasMeasureInvalidation;
    private bool _hasArrangeInvalidation;
    private bool _hasRenderInvalidation;
    private bool _hasCaretBlinkInvalidation;
    private bool _mustDrawNextFrame = true;
    private bool _renderListNeedsFullRebuild = true;
    private LayoutRect _lastViewportBounds;
    private bool _hasViewportBounds;
    private Viewport _lastLayoutViewport;
    private bool _hasLastLayoutViewport;
    private bool _hasCompletedInitialLayout;
    private int _layoutGeneration;
    private Viewport _lastScheduledViewport;
    private bool _hasLastScheduledViewport;
    private GraphicsDevice? _lastGraphicsDevice;
    private UiRedrawReason _scheduledDrawReasons;
    private bool _forceAnimationActiveForTests;
    private Color _clearColor = Color.CornflowerBlue;
    private int _visualStructureVersion;
    private int _renderStateVersion;
    private int _inputCacheVersion;
    private int _pointerResolveStateVersion;
    private int _visualStructureChangeCount;
    private int _retainedFullRebuildCount;
    private int _retainedSubtreeSyncCount;
    private int _lastRetainedDirtyVisualCount;
    private bool _lastRetainedSyncUsedFullRebuild;
    private int _lastRetainedNodesVisited;
    private int _lastRetainedNodesDrawn;
    private int _lastRetainedClipPushCount;
    private int _lastRetainedTraversalCount;
    private int _lastDirtyRegionTraversalCount;
    private int _lastAncestorMetadataRefreshNodeCount;
    private int _lastSpriteBatchRestartCount;
    private int _dirtyRegionThresholdFallbackCount;
    private int _lastFrameUpdateParticipantCount;
    private int _lastFrameUpdateParticipantRefreshCount;
    private int _lastDirtyRootCountAfterCoalescing;
    private int _lastMenuScopeBuildCount;
    private int _lastOverlayRegistryScanCount;
    private int _lastOverlayRegistryHitCount;
    private KeyboardMenuScope _activeKeyboardMenuScope;
    private bool _hasActiveKeyboardMenuScope;
    private KeyboardMenuScope _cachedKeyboardMenuScope;
    private bool _hasCachedKeyboardMenuScope;
    private int _cachedKeyboardMenuScopeVisualIndexVersion = -1;
    private UIElement? _cachedKeyboardMenuScopeFocusedElement;
    private bool _activeUpdateParticipantsDirty = true;

    public UiRoot(UIElement visualRoot)
    {
        Log.Debug("[UiRoot] UiRoot constructor entry with visualRoot={VisualRootType}", visualRoot?.GetType().Name ?? "null");

        if (visualRoot == null)
        {
            Log.Error("[UiRoot] UiRoot constructor received null visualRoot, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(visualRoot));
        }

        _visualRoot = visualRoot;
        Log.Debug("[UiRoot] UiRoot assigned _visualRoot");

        _layoutRoot = visualRoot as FrameworkElement;
        Log.Debug("[UiRoot] UiRoot assigned _layoutRoot={LayoutRootType}", _layoutRoot?.GetType().Name ?? "null");

        Automation = new AutomationManager(_visualRoot);
        Log.Debug("[UiRoot] UiRoot created AutomationManager");

        UseRetainedRenderList = EnableRetainedRenderListByDefault;
        Log.Debug("[UiRoot] UiRoot set UseRetainedRenderList={UseRetainedRenderList}", UseRetainedRenderList);

        UseDirtyRegionRendering = EnableDirtyRegionRenderingByDefault;
        Log.Debug("[UiRoot] UiRoot set UseDirtyRegionRendering={UseDirtyRegionRendering}", UseDirtyRegionRendering);

        UseConditionalDrawScheduling = EnableConditionalDrawByDefault;
        Log.Debug("[UiRoot] UiRoot set UseConditionalDrawScheduling={UseConditionalDrawScheduling}", UseConditionalDrawScheduling);

        _dirtyRegions.MarkFullFrameDirty(dueToFragmentation: false);
        Log.Debug("[UiRoot] UiRoot marked full frame dirty due to fragmentation=false");

        EnsureVisualIndexCurrent();
        Log.Debug("[UiRoot] UiRoot ensured visual index current");

        Current = this;
        Log.Information("[UiRoot] UiRoot construction complete, Current singleton set");
    }

    public static UiRoot? Current { get; private set; }

    internal UIElement VisualRoot => _visualRoot;

    public AutomationManager Automation { get; }

    public bool UseRetainedRenderList { get; set; }

    public bool UseDirtyRegionRendering { get; set; }

    public bool UseConditionalDrawScheduling { get; set; }

    public bool AlwaysDrawCompatibilityMode { get; set; }

    public bool UseSoftwareCursor { get; set; }

    public Color SoftwareCursorColor { get; set; } = new(238, 244, 255);

    public float SoftwareCursorSize { get; set; } = 13f;

    public Color ClearColor
    {
        get => _clearColor;
        set
        {
            Log.Debug("[UiRoot] ClearColor setter called with value={ClearColor}", value);
            _clearColor = value;
        }
    }

    public double LastUpdateMs { get; private set; }

    public double LastInputPhaseMs { get; private set; }

    public double LastBindingPhaseMs { get; private set; }

    public double LastLayoutPhaseMs { get; private set; }

    public double LastAnimationPhaseMs { get; private set; }

    public double LastRenderSchedulingPhaseMs { get; private set; }

    public int LastDeferredOperationCount { get; private set; }

    public IReadOnlyList<UiUpdatePhase> LastUpdatePhaseOrder => _lastUpdatePhaseOrder;

    public int PendingDeferredOperationCount => Dispatcher.PendingDeferredOperationCount;

    public double LastDrawMs { get; private set; }

    public int DrawCalls { get; private set; }

    public int DrawExecutedFrameCount { get; private set; }

    public int DrawSkippedFrameCount { get; private set; }

    public int LayoutPasses { get; private set; }

    public int LayoutExecutedFrameCount { get; private set; }

    public int LayoutSkippedFrameCount { get; private set; }

    public int MeasureInvalidationCount { get; private set; }

    public int ArrangeInvalidationCount { get; private set; }

    public int RenderInvalidationCount { get; private set; }

    public int RetainedRenderNodeCount => _retainedRenderList.Count;

    public int VisualStructureChangeCount => _visualStructureChangeCount;

    public int RetainedFullRebuildCount => _retainedFullRebuildCount;

    public int RetainedSubtreeSyncCount => _retainedSubtreeSyncCount;

    public int LastRetainedDirtyVisualCount => _lastRetainedDirtyVisualCount;

    public int DirtyRenderQueueCount => _dirtyRenderQueue.Count;

    public bool HasPendingMeasureInvalidation => _hasMeasureInvalidation;

    public bool HasPendingArrangeInvalidation => _hasArrangeInvalidation;

    public bool HasPendingRenderInvalidation => _hasRenderInvalidation;

    internal string LastPointerResolvePathForDiagnostics => _lastPointerResolvePath;

    internal double LastPointerTargetResolveMsForDiagnostics => _lastInputPointerTargetResolveMs;

    internal int LastInputHitTestCountForDiagnostics => _lastInputHitTestCount;

    internal int LastInputRoutedEventCountForDiagnostics => _lastInputRoutedEventCount;

    internal int LastInputPointerEventCountForDiagnostics => _lastInputPointerEventCount;

    public int LastDirtyRectCount { get; private set; }

    public double LastDirtyAreaPercentage { get; private set; }

    public int FullRedrawFallbackCount => _dirtyRegions.FullRedrawFallbackCount;

    public bool LastDrawUsedPartialRedraw { get; private set; }

    public UiRedrawReason LastShouldDrawReasons { get; private set; }

    public UiRedrawReason LastDrawReasons { get; private set; }

    public UiInputMetricsSnapshot GetInputMetricsSnapshot()
    {
        Log.Debug("[UiRoot] GetInputMetricsSnapshot entry");
        var snapshot = new UiInputMetricsSnapshot(
            LastInputPhaseMs,
            _lastInputCaptureMs,
            _lastInputDispatchMs,
            _lastInputPointerDispatchMs,
            _lastInputPointerTargetResolveMs,
            _lastInputHoverUpdateMs,
            _lastInputPointerRouteMs,
            _lastInputKeyDispatchMs,
            _lastInputTextDispatchMs,
            _lastVisualUpdateMs,
            _lastInputHitTestCount,
            _lastInputRoutedEventCount,
            _lastInputKeyEventCount,
            _lastInputTextEventCount,
            _lastInputPointerEventCount);
        Log.Debug("[UiRoot] GetInputMetricsSnapshot returning snapshot with LastInputPhaseMs={LastInputPhaseMs}", LastInputPhaseMs);
        return snapshot;
    }

    public UiRootMetricsSnapshot GetMetricsSnapshot()
    {
        Log.Debug("[UiRoot] GetMetricsSnapshot entry");
        var snapshot = new UiRootMetricsSnapshot(
            DrawExecutedFrameCount,
            DrawSkippedFrameCount,
            LayoutExecutedFrameCount,
            LayoutSkippedFrameCount,
            LastDirtyAreaPercentage,
            LastDirtyRectCount,
            FullRedrawFallbackCount,
            LastShouldDrawReasons,
            LastDrawReasons,
            UseRetainedRenderList,
            UseDirtyRegionRendering,
            UseConditionalDrawScheduling,
            RetainedRenderNodeCount,
            GetRetainedHighCostVisualCount(),
            _visualStructureChangeCount,
            _retainedFullRebuildCount,
            _retainedSubtreeSyncCount,
            _lastRetainedDirtyVisualCount);
        Log.Debug("[UiRoot] GetMetricsSnapshot returning snapshot with DrawExecutedFrameCount={DrawExecutedFrameCount}, LayoutExecutedFrameCount={LayoutExecutedFrameCount}",
            DrawExecutedFrameCount, LayoutExecutedFrameCount);
        return snapshot;
    }

    internal UiRenderTelemetrySnapshot GetRenderTelemetrySnapshotForTests()
    {
        Log.Debug("[UiRoot] GetRenderTelemetrySnapshotForTests entry");
        var snapshot = new UiRenderTelemetrySnapshot(
            _lastSpriteBatchRestartCount,
            _lastRetainedClipPushCount,
            _lastRetainedNodesVisited,
            _lastRetainedNodesDrawn,
            _lastRetainedTraversalCount,
            _lastDirtyRegionTraversalCount,
            _lastDirtyRootCountAfterCoalescing,
            _dirtyRegionThresholdFallbackCount,
            Shape.GetRenderCacheHitCountForTests(),
            Shape.GetRenderCacheMissCountForTests(),
            TextLayout.GetMetricsSnapshot().CacheHitCount,
            TextLayout.GetMetricsSnapshot().CacheMissCount);
        Log.Debug("[UiRoot] GetRenderTelemetrySnapshotForTests returning snapshot with NodesVisited={NodesVisited}, NodesDrawn={NodesDrawn}",
            _lastRetainedNodesVisited, _lastRetainedNodesDrawn);
        return snapshot;
    }

    internal UiRootPerformanceTelemetrySnapshot GetPerformanceTelemetrySnapshotForTests()
    {
        Log.Debug("[UiRoot] GetPerformanceTelemetrySnapshotForTests entry");
        var snapshot = new UiRootPerformanceTelemetrySnapshot(
            _lastFrameUpdateParticipantCount,
            _lastFrameUpdateParticipantRefreshCount,
            _lastDirtyRootCountAfterCoalescing,
            _lastRetainedTraversalCount,
            _lastAncestorMetadataRefreshNodeCount,
            _lastMenuScopeBuildCount,
            _lastOverlayRegistryScanCount,
            _lastOverlayRegistryHitCount,
            _visualIndex.Version);
        Log.Debug("[UiRoot] GetPerformanceTelemetrySnapshotForTests returning snapshot with FrameUpdateParticipantCount={FrameUpdateParticipantCount}",
            _lastFrameUpdateParticipantCount);
        return snapshot;
    }

    internal (int ConnectionCacheEntryCount, int AncestorCacheEntryCount) GetInputCacheEntryCountsForTests()
    {
        Log.Debug("[UiRoot] GetInputCacheEntryCountsForTests entry");
        var result = (_inputConnectionCache.Count, _inputAncestorCache.Count);
        Log.Debug("[UiRoot] GetInputCacheEntryCountsForTests returning ConnectionCacheEntryCount={ConnectionCacheEntryCount}, AncestorCacheEntryCount={AncestorCacheEntryCount}",
            result.Item1, result.Item2);
        return result;
    }

    internal bool WouldUsePartialDirtyRedrawForTests()
    {
        Log.Debug("[UiRoot] WouldUsePartialDirtyRedrawForTests entry");
        var result = ShouldUsePartialDirtyRedraw(_dirtyRegions.RegionCount, _dirtyRegions.GetDirtyAreaCoverage());
        Log.Debug("[UiRoot] WouldUsePartialDirtyRedrawForTests returning {Result}", result);
        return result;
    }

    public UiVisualTreeMetricsSnapshot GetVisualTreeMetricsSnapshot()
    {
        Log.Debug("[UiRoot] GetVisualTreeMetricsSnapshot entry");
        var accumulator = new VisualTreeMetricsAccumulator();
        AccumulateVisualTreeMetrics(_visualRoot, depth: 0, ref accumulator);
        var snapshot = new UiVisualTreeMetricsSnapshot(
            accumulator.VisualCount,
            accumulator.FrameworkElementCount,
            accumulator.HighCostVisualCount,
            accumulator.MaxDepth,
            accumulator.MeasureCallCount,
            accumulator.ArrangeCallCount,
            accumulator.UpdateCallCount,
            accumulator.DrawCallCount,
            accumulator.MeasureInvalidationCount,
            accumulator.ArrangeInvalidationCount,
            accumulator.RenderInvalidationCount);
        Log.Debug("[UiRoot] GetVisualTreeMetricsSnapshot returning snapshot with VisualCount={VisualCount}, MaxDepth={MaxDepth}",
            accumulator.VisualCount, accumulator.MaxDepth);
        return snapshot;
    }

    internal UiVisualTreeWorkMetricsSnapshot GetVisualTreeWorkMetricsSnapshotForTests()
    {
        Log.Debug("[UiRoot] GetVisualTreeWorkMetricsSnapshotForTests entry");
        var accumulator = new VisualTreeMetricsAccumulator();
        AccumulateVisualTreeMetrics(_visualRoot, depth: 0, ref accumulator);
        var snapshot = new UiVisualTreeWorkMetricsSnapshot(
            accumulator.MeasureWorkCount,
            accumulator.ArrangeWorkCount);
        Log.Debug("[UiRoot] GetVisualTreeWorkMetricsSnapshotForTests returning snapshot with MeasureWorkCount={MeasureWorkCount}, ArrangeWorkCount={ArrangeWorkCount}",
            accumulator.MeasureWorkCount, accumulator.ArrangeWorkCount);
        return snapshot;
    }

    public TextLayout.TextLayoutMetricsSnapshot GetTextLayoutMetricsSnapshot()
    {
        Log.Debug("[UiRoot] GetTextLayoutMetricsSnapshot entry");
        var snapshot = TextLayout.GetMetricsSnapshot();
        Log.Debug("[UiRoot] GetTextLayoutMetricsSnapshot returning snapshot");
        return snapshot;
    }

    public AutomationMetricsSnapshot GetAutomationMetricsSnapshot()
    {
        Log.Debug("[UiRoot] GetAutomationMetricsSnapshot entry");
        var snapshot = Automation.GetMetricsSnapshot();
        Log.Debug("[UiRoot] GetAutomationMetricsSnapshot returning snapshot");
        return snapshot;
    }

    internal void ForceFullRedrawForSurfaceReset()
    {
        Log.Information("[UiRoot] ForceFullRedrawForSurfaceReset entry");
        _hasRenderInvalidation = true;
        Log.Debug("[UiRoot] ForceFullRedrawForSurfaceReset set _hasRenderInvalidation=true");

        _mustDrawNextFrame = true;
        Log.Debug("[UiRoot] ForceFullRedrawForSurfaceReset set _mustDrawNextFrame=true");

        _dirtyRegions.MarkFullFrameDirty(dueToFragmentation: false);
        Log.Information("[UiRoot] ForceFullRedrawForSurfaceReset marked full frame dirty dueToFragmentation=false");
    }

    internal void RecordForcedDrawForSurfaceReset()
    {
        Log.Debug("[UiRoot] RecordForcedDrawForSurfaceReset entry with _scheduledDrawReasons={ScheduledDrawReasons}, DrawSkippedFrameCount={DrawSkippedFrameCount}",
            _scheduledDrawReasons, DrawSkippedFrameCount);

        if (_scheduledDrawReasons != UiRedrawReason.None)
        {
            Log.Debug("[UiRoot] RecordForcedDrawForSurfaceReset early exit: _scheduledDrawReasons != None, returning");
            return;
        }

        if (DrawSkippedFrameCount > 0)
        {
            Log.Debug("[UiRoot] RecordForcedDrawForSurfaceReset decrementing DrawSkippedFrameCount from {OldCount} to {NewCount}",
                DrawSkippedFrameCount, DrawSkippedFrameCount - 1);
            DrawSkippedFrameCount--;
        }

        DrawExecutedFrameCount++;
        Log.Debug("[UiRoot] RecordForcedDrawForSurfaceReset incremented DrawExecutedFrameCount to {DrawExecutedFrameCount}", DrawExecutedFrameCount);

        LastShouldDrawReasons = UiRedrawReason.Resize;
        Log.Debug("[UiRoot] RecordForcedDrawForSurfaceReset set LastShouldDrawReasons=Resize");

        _scheduledDrawReasons = UiRedrawReason.Resize;
        Log.Information("[UiRoot] RecordForcedDrawForSurfaceReset completed with _scheduledDrawReasons={ScheduledDrawReasons}", _scheduledDrawReasons);
    }

    public void Update(GameTime gameTime, Viewport viewport)
    {
        Log.Debug("[UiRoot] Update entry with gameTime={GameTime}, viewport={Viewport}", gameTime.TotalGameTime, viewport);

        Dispatcher.VerifyAccess();
        Log.Debug("[UiRoot] Update dispatcher access verified");

        Automation.BeginFrame();
        Log.Debug("[UiRoot] Update Automation.BeginFrame called");

        var updateStart = Stopwatch.GetTimestamp();

        ResetUpdatePhaseState();
        Log.Debug("[UiRoot] Update ResetUpdatePhaseState called");

        LastInputPhaseMs = ExecuteUpdatePhase(
            UiUpdatePhase.InputAndEvents,
            () => RunInputAndEventsPhase(gameTime));
        Log.Debug("[UiRoot] Update completed InputAndEvents phase in {DurationMs}ms", LastInputPhaseMs);

        LastBindingPhaseMs = ExecuteUpdatePhase(
            UiUpdatePhase.BindingAndDeferred,
            RunBindingAndDeferredPhase);
        Log.Debug("[UiRoot] Update completed BindingAndDeferred phase in {DurationMs}ms", LastBindingPhaseMs);

        LastLayoutPhaseMs = ExecuteUpdatePhase(
            UiUpdatePhase.Layout,
            () => RunLayoutPhase(viewport));
        Log.Debug("[UiRoot] Update completed Layout phase in {DurationMs}ms", LastLayoutPhaseMs);

        LastAnimationPhaseMs = ExecuteUpdatePhase(
            UiUpdatePhase.Animation,
            () => RunAnimationPhase(gameTime));
        Log.Debug("[UiRoot] Update completed Animation phase in {DurationMs}ms", LastAnimationPhaseMs);

        LastRenderSchedulingPhaseMs = ExecuteUpdatePhase(
            UiUpdatePhase.RenderScheduling,
            () => RunRenderSchedulingPhase(viewport));
        Log.Debug("[UiRoot] Update completed RenderScheduling phase in {DurationMs}ms", LastRenderSchedulingPhaseMs);

        LastUpdateMs = Stopwatch.GetElapsedTime(updateStart).TotalMilliseconds;
        Log.Debug("[UiRoot] Update total elapsed: {LastUpdateMs}ms", LastUpdateMs);

        Automation.EndFrameAndFlush();
        Log.Debug("[UiRoot] Update Automation.EndFrameAndFlush called");

        Log.Information("[UiRoot] Update completed frame in {LastUpdateMs}ms with phases: InputAndEvents={InputAndEventsMs}ms, BindingAndDeferred={BindingAndDeferredMs}ms, Layout={LayoutMs}ms, Animation={AnimationMs}ms, RenderScheduling={RenderSchedulingMs}ms",
            LastUpdateMs, LastInputPhaseMs, LastBindingPhaseMs, LastLayoutPhaseMs, LastAnimationPhaseMs, LastRenderSchedulingPhaseMs);
    }

    public void EnqueueDeferredOperation(Action operation)
    {
        Log.Debug("[UiRoot] EnqueueDeferredOperation entry with operation={Operation}", operation?.Method?.Name ?? "null");
        Dispatcher.EnqueueDeferred(operation);
        Log.Debug("[UiRoot] EnqueueDeferredOperation completed");
    }

    public void EnqueueTextInput(char character)
    {
        Log.Debug("[UiRoot] EnqueueTextInput entry with character={Character}", character);
        _inputManager.EnqueueTextInput(character);
        Log.Debug("[UiRoot] EnqueueTextInput completed");
    }

    internal void RebuildRenderListForTests()
    {
        Log.Debug("[UiRoot] RebuildRenderListForTests entry");
        RebuildRetainedRenderList();
        Log.Debug("[UiRoot] RebuildRenderListForTests completed");
    }

    internal IReadOnlyList<UIElement> GetRetainedVisualOrderForTests()
    {
        Log.Debug("[UiRoot] GetRetainedVisualOrderForTests entry with _retainedRenderList.Count={Count}", _retainedRenderList.Count);
        var visuals = new List<UIElement>(_retainedRenderList.Count);
        for (var i = 0; i < _retainedRenderList.Count; i++)
        {
            Log.Debug("[UiRoot] GetRetainedVisualOrderForTests adding visual[{Index}]={VisualType}", i, _retainedRenderList[i].Visual.GetType().Name);
            visuals.Add(_retainedRenderList[i].Visual);
        }

        Log.Debug("[UiRoot] GetRetainedVisualOrderForTests returning {Count} visuals", visuals.Count);
        return visuals;
    }

    internal IReadOnlyList<UIElement> GetDirtyRenderQueueSnapshotForTests()
    {
        Log.Debug("[UiRoot] GetDirtyRenderQueueSnapshotForTests entry with _dirtyRenderQueue.Count={Count}", _dirtyRenderQueue.Count);
        var snapshot = new List<UIElement>(_dirtyRenderQueue);
        Log.Debug("[UiRoot] GetDirtyRenderQueueSnapshotForTests returning snapshot with {Count} elements", snapshot.Count);
        return snapshot;
    }

    internal IReadOnlyList<LayoutRect> GetDirtyRegionsSnapshotForTests()
    {
        Log.Debug("[UiRoot] GetDirtyRegionsSnapshotForTests entry with _dirtyRegions.RegionCount={RegionCount}", _dirtyRegions.RegionCount);
        var snapshot = new List<LayoutRect>(_dirtyRegions.Regions);
        Log.Debug("[UiRoot] GetDirtyRegionsSnapshotForTests returning snapshot with {Count} regions", snapshot.Count);
        return snapshot;
    }

    internal bool IsFullDirtyForTests()
    {
        Log.Debug("[UiRoot] IsFullDirtyForTests entry");
        var result = _dirtyRegions.IsFullFrameDirty;
        Log.Debug("[UiRoot] IsFullDirtyForTests returning {Result}", result);
        return result;
    }

    internal double GetDirtyCoverageForTests()
    {
        Log.Debug("[UiRoot] GetDirtyCoverageForTests entry");
        var coverage = _dirtyRegions.GetDirtyAreaCoverage();
        Log.Debug("[UiRoot] GetDirtyCoverageForTests returning coverage={Coverage}", coverage);
        return coverage;
    }

    internal void SetDirtyRegionViewportForTests(LayoutRect viewport)
    {
        Log.Debug("[UiRoot] SetDirtyRegionViewportForTests entry with viewport={Viewport}", viewport);
        _dirtyRegions.SetViewport(viewport);
        Log.Debug("[UiRoot] SetDirtyRegionViewportForTests completed");
    }

    internal void ResetDirtyStateForTests()
    {
        Log.Debug("[UiRoot] ResetDirtyStateForTests entry");
        _dirtyRegions.Clear();
        Log.Debug("[UiRoot] ResetDirtyStateForTests cleared dirty regions");

        ClearDirtyRenderQueue();
        Log.Debug("[UiRoot] ResetDirtyStateForTests cleared dirty render queue");

        ResetRetainedSyncTrackingState();
        Log.Debug("[UiRoot] ResetDirtyStateForTests completed");
    }

    internal void SynchronizeRetainedRenderListForTests()
    {
        Log.Debug("[UiRoot] SynchronizeRetainedRenderListForTests entry");
        SynchronizeRetainedRenderList();
        Log.Debug("[UiRoot] SynchronizeRetainedRenderListForTests completed");
    }

    internal bool IsRenderListFullRebuildPendingForTests()
    {
        Log.Debug("[UiRoot] IsRenderListFullRebuildPendingForTests entry");
        var result = _renderListNeedsFullRebuild;
        Log.Debug("[UiRoot] IsRenderListFullRebuildPendingForTests returning {Result}", result);
        return result;
    }

    internal int GetRetainedNodeSubtreeEndIndexForTests(UIElement visual)
    {
        Log.Debug("[UiRoot] GetRetainedNodeSubtreeEndIndexForTests entry with visual={VisualType}", visual?.GetType().Name ?? "null");

        if (!_renderNodeIndices.TryGetValue(visual, out var nodeIndex))
        {
            Log.Warning("[UiRoot] GetRetainedNodeSubtreeEndIndexForTests visual not tracked, throwing ArgumentException");
            throw new ArgumentException("Visual is not tracked in retained render list.", nameof(visual));
        }

        var result = _retainedRenderList[nodeIndex].SubtreeEndIndexExclusive;
        Log.Debug("[UiRoot] GetRetainedNodeSubtreeEndIndexForTests returning {Result}", result);
        return result;
    }

    internal UiRedrawReason GetScheduledDrawReasonsForTests()
    {
        Log.Debug("[UiRoot] GetScheduledDrawReasonsForTests entry");
        var result = _scheduledDrawReasons;
        Log.Debug("[UiRoot] GetScheduledDrawReasonsForTests returning {Result}", result);
        return result;
    }

    internal void RemoveRetainedNodeIndexForTests(UIElement visual)
    {
        Log.Debug("[UiRoot] RemoveRetainedNodeIndexForTests entry with visual={VisualType}", visual?.GetType().Name ?? "null");
        var removed = _renderNodeIndices.Remove(visual);
        Log.Debug("[UiRoot] RemoveRetainedNodeIndexForTests removed={Removed}", removed);
    }

    internal void CompleteDrawStateForTests()
    {
        Log.Debug("[UiRoot] CompleteDrawStateForTests entry");
        _hasMeasureInvalidation = false;
        Log.Debug("[UiRoot] CompleteDrawStateForTests _hasMeasureInvalidation=false");

        _hasArrangeInvalidation = false;
        Log.Debug("[UiRoot] CompleteDrawStateForTests _hasArrangeInvalidation=false");

        _hasRenderInvalidation = false;
        Log.Debug("[UiRoot] CompleteDrawStateForTests _hasRenderInvalidation=false");

        _hasCaretBlinkInvalidation = false;
        Log.Debug("[UiRoot] CompleteDrawStateForTests _hasCaretBlinkInvalidation=false");

        _mustDrawNextFrame = false;
        Log.Debug("[UiRoot] CompleteDrawStateForTests _mustDrawNextFrame=false");

        _scheduledDrawReasons = UiRedrawReason.None;
        Log.Debug("[UiRoot] CompleteDrawStateForTests _scheduledDrawReasons=None");

        ResetRetainedSyncTrackingState();
        Log.Debug("[UiRoot] CompleteDrawStateForTests completed");
    }

    internal void ApplyRenderInvalidationCleanupForTests()
    {
        Log.Debug("[UiRoot] ApplyRenderInvalidationCleanupForTests entry");
        ApplyRenderInvalidationCleanupAfterDraw();
        Log.Debug("[UiRoot] ApplyRenderInvalidationCleanupForTests completed");
    }

    internal IReadOnlyList<UIElement> GetRetainedDrawOrderForClipForTests(LayoutRect clipRect)
    {
        Log.Debug("[UiRoot] GetRetainedDrawOrderForClipForTests entry with clipRect={ClipRect}", clipRect);
        var visuals = new List<UIElement>();
        AppendRetainedDrawOrderForClip(clipRect, visuals);
        Log.Debug("[UiRoot] GetRetainedDrawOrderForClipForTests returning {Count} visuals", visuals.Count);
        return visuals;
    }

    internal (int NodesVisited, int NodesDrawn, int LocalClipPushCount) GetRetainedTraversalMetricsForClipForTests(LayoutRect clipRect)
    {
        Log.Debug("[UiRoot] GetRetainedTraversalMetricsForClipForTests entry with clipRect={ClipRect}", clipRect);
        var metrics = TraverseRetainedNodesWithinClip(spriteBatch: null, clipRect);
        var result = (metrics.NodesVisited, metrics.NodesDrawn, metrics.ClipPushCount);
        Log.Debug("[UiRoot] GetRetainedTraversalMetricsForClipForTests returning NodesVisited={NodesVisited}, NodesDrawn={NodesDrawn}, ClipPushCount={ClipPushCount}",
            result.NodesVisited, result.NodesDrawn, result.ClipPushCount);
        return result;
    }

    internal void SetAnimationActiveForTests(bool isActive)
    {
        Log.Debug("[UiRoot] SetAnimationActiveForTests entry with isActive={IsActive}", isActive);
        _forceAnimationActiveForTests = isActive;
        Log.Debug("[UiRoot] SetAnimationActiveForTests completed");
    }

    internal IReadOnlyList<UiUpdatePhase> GetLastUpdatePhaseOrderForTests()
    {
        Log.Debug("[UiRoot] GetLastUpdatePhaseOrderForTests entry");
        var result = new List<UiUpdatePhase>(_lastUpdatePhaseOrder);
        Log.Debug("[UiRoot] GetLastUpdatePhaseOrderForTests returning {Count} phases", result.Count);
        return result;
    }

    internal void SetFocusedElementForTests(UIElement? element)
    {
        Log.Debug("[UiRoot] SetFocusedElementForTests entry with element={ElementType}", element?.GetType().Name ?? "null");
        _inputState.FocusedElement = element;
        Log.Debug("[UiRoot] SetFocusedElementForTests set _inputState.FocusedElement");

        FocusManager.SetFocus(element);
        Log.Debug("[UiRoot] SetFocusedElementForTests called FocusManager.SetFocus");
    }

    internal bool TryGetLastPointerResolveHitTestMetricsForTests(out HitTestMetrics metrics)
    {
        Log.Debug("[UiRoot] TryGetLastPointerResolveHitTestMetricsForTests entry");

        if (_lastPointerResolveHitTestMetrics.HasValue)
        {
            Log.Debug("[UiRoot] TryGetLastPointerResolveHitTestMetricsForTests found cached metrics");
            metrics = _lastPointerResolveHitTestMetrics.Value;
            Log.Debug("[UiRoot] TryGetLastPointerResolveHitTestMetricsForTests returning true");
            return true;
        }

        Log.Debug("[UiRoot] TryGetLastPointerResolveHitTestMetricsForTests no cached metrics, returning false");
        metrics = default;
        return false;
    }

    private int GetRetainedHighCostVisualCount()
    {
        Log.Debug("[UiRoot] GetRetainedHighCostVisualCount entry with _retainedRenderList.Count={Count}", _retainedRenderList.Count);

        if (_retainedRenderList.Count == 0)
        {
            Log.Debug("[UiRoot] GetRetainedHighCostVisualCount early exit: list is empty, returning 0");
            return 0;
        }

        var result = _retainedRenderList[0].SubtreeHighCostVisualCount;
        Log.Debug("[UiRoot] GetRetainedHighCostVisualCount returning {Result}", result);
        return result;
    }

    private void EnsureVisualIndexCurrent()
    {
        Log.Debug("[UiRoot] EnsureVisualIndexCurrent entry");
        _visualIndex.EnsureCurrent(_visualRoot);
        Log.Debug("[UiRoot] EnsureVisualIndexCurrent completed");
    }

    private void MarkVisualIndexDirty()
    {
        Log.Debug("[UiRoot] MarkVisualIndexDirty entry");
        _visualIndex.MarkDirty();
        Log.Debug("[UiRoot] MarkVisualIndexDirty marked index dirty");

        BumpInputCacheVersion();
        Log.Debug("[UiRoot] MarkVisualIndexDirty bumped input cache version");

        InvalidateKeyboardMenuScopeCache();
        Log.Debug("[UiRoot] MarkVisualIndexDirty invalidated keyboard menu scope cache");

        InvalidateActiveUpdateParticipants();
        Log.Debug("[UiRoot] MarkVisualIndexDirty completed");
    }

    private void BumpInputCacheVersion()
    {
        Log.Debug("[UiRoot] BumpInputCacheVersion entry with _inputCacheVersion={OldVersion}", _inputCacheVersion);
        _inputCacheVersion++;
        Log.Debug("[UiRoot] BumpInputCacheVersion incremented to {NewVersion}", _inputCacheVersion);

        _inputConnectionCache.Clear();
        Log.Debug("[UiRoot] BumpInputCacheVersion cleared _inputConnectionCache, count before clear was {Count}", _inputConnectionCache.Count);

        _inputAncestorCache.Clear();
        Log.Debug("[UiRoot] BumpInputCacheVersion cleared _inputAncestorCache, count before clear was {Count}", _inputAncestorCache.Count);
    }

    private void InvalidateKeyboardMenuScopeCache()
    {
        Log.Debug("[UiRoot] InvalidateKeyboardMenuScopeCache entry");
        _hasCachedKeyboardMenuScope = false;
        Log.Debug("[UiRoot] InvalidateKeyboardMenuScopeCache set _hasCachedKeyboardMenuScope=false");

        _cachedKeyboardMenuScope = default;
        Log.Debug("[UiRoot] InvalidateKeyboardMenuScopeCache reset _cachedKeyboardMenuScope to default");

        _cachedKeyboardMenuScopeVisualIndexVersion = -1;
        Log.Debug("[UiRoot] InvalidateKeyboardMenuScopeCache set _cachedKeyboardMenuScopeVisualIndexVersion=-1");

        _cachedKeyboardMenuScopeFocusedElement = null;
        Log.Debug("[UiRoot] InvalidateKeyboardMenuScopeCache set _cachedKeyboardMenuScopeFocusedElement=null");
    }

    private void InvalidateActiveUpdateParticipants()
    {
        Log.Debug("[UiRoot] InvalidateActiveUpdateParticipants entry with _activeUpdateParticipantsDirty={IsDirty}", _activeUpdateParticipantsDirty);
        _activeUpdateParticipantsDirty = true;
        Log.Debug("[UiRoot] InvalidateActiveUpdateParticipants completed");
    }

    internal void NotifyMenuStateMutation()
    {
        Log.Debug("[UiRoot] NotifyMenuStateMutation entry");
        InvalidateKeyboardMenuScopeCache();
        Log.Debug("[UiRoot] NotifyMenuStateMutation completed");
    }

    internal void NotifyOverlayOpened(UIElement overlay)
    {
        Log.Debug("[UiRoot] NotifyOverlayOpened entry with overlay={OverlayType}", overlay?.GetType().Name ?? "null");

        RegisterOpenOverlay(overlay);
        Log.Debug("[UiRoot] NotifyOverlayOpened registered overlay");

        InvalidateOverlayInteractionCaches(clearOverlayOwnedHover: true);
        Log.Debug("[UiRoot] NotifyOverlayOpened completed");
    }

    internal void NotifyOverlayClosed(UIElement overlay)
    {
        Log.Debug("[UiRoot] NotifyOverlayClosed entry with overlay={OverlayType}", overlay?.GetType().Name ?? "null");

        UnregisterOpenOverlay(overlay);
        Log.Debug("[UiRoot] NotifyOverlayClosed unregistered overlay");

        InvalidateOverlayInteractionCaches(clearOverlayOwnedHover: true);
        Log.Debug("[UiRoot] NotifyOverlayClosed completed");
    }

    private void RegisterOpenOverlay(UIElement overlay)
    {
        Log.Debug("[UiRoot] RegisterOpenOverlay entry with overlay={OverlayType}, _openOverlayVisuals.Count={OpenOverlayCount}",
            overlay?.GetType().Name ?? "null", _openOverlayVisuals.Count);

        for (var i = 0; i < _openOverlayVisuals.Count; i++)
        {
            if (ReferenceEquals(_openOverlayVisuals[i], overlay))
            {
                Log.Debug("[UiRoot] RegisterOpenOverlay found existing overlay at index {Index}, jumping to registerContextMenu", i);
                goto registerContextMenu;
            }
        }

        Log.Debug("[UiRoot] RegisterOpenOverlay adding overlay to _openOverlayVisuals");
        _openOverlayVisuals.Add(overlay);
        Log.Debug("[UiRoot] RegisterOpenOverlay added overlay, new count={Count}", _openOverlayVisuals.Count);

    registerContextMenu:
        if (overlay is ContextMenu contextMenu)
        {
            Log.Debug("[UiRoot] RegisterOpenOverlay overlay is ContextMenu, setting _lastKnownOpenContextMenu");
            _lastKnownOpenContextMenu = contextMenu;

            for (var i = 0; i < _openContextMenus.Count; i++)
            {
                if (ReferenceEquals(_openContextMenus[i], contextMenu))
                {
                    Log.Debug("[UiRoot] RegisterOpenOverlay found existing context menu at index {Index}, returning early", i);
                    return;
                }
            }

            Log.Debug("[UiRoot] RegisterOpenOverlay adding context menu to _openContextMenus");
            _openContextMenus.Add(contextMenu);
            Log.Debug("[UiRoot] RegisterOpenOverlay added context menu, new count={Count}", _openContextMenus.Count);
        }

        Log.Debug("[UiRoot] RegisterOpenOverlay completed");
    }

    private void UnregisterOpenOverlay(UIElement overlay)
    {
        Log.Debug("[UiRoot] UnregisterOpenOverlay entry with overlay={OverlayType}, _openOverlayVisuals.Count={OpenOverlayCount}",
            overlay?.GetType().Name ?? "null", _openOverlayVisuals.Count);

        for (var i = _openOverlayVisuals.Count - 1; i >= 0; i--)
        {
            if (ReferenceEquals(_openOverlayVisuals[i], overlay))
            {
                Log.Debug("[UiRoot] UnregisterOpenOverlay removing overlay at index {Index}", i);
                _openOverlayVisuals.RemoveAt(i);
                Log.Debug("[UiRoot] UnregisterOpenOverlay removed overlay, new count={Count}", _openOverlayVisuals.Count);
            }
        }

        if (overlay is ContextMenu contextMenu)
        {
            Log.Debug("[UiRoot] UnregisterOpenOverlay overlay is ContextMenu");

            for (var i = _openContextMenus.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(_openContextMenus[i], contextMenu))
                {
                    Log.Debug("[UiRoot] UnregisterOpenOverlay removing context menu at index {Index}", i);
                    _openContextMenus.RemoveAt(i);
                    Log.Debug("[UiRoot] UnregisterOpenOverlay removed context menu, new count={Count}", _openContextMenus.Count);
                }
            }

            if (ReferenceEquals(_lastKnownOpenContextMenu, contextMenu))
            {
                Log.Debug("[UiRoot] UnregisterOpenOverlay clearing _lastKnownOpenContextMenu");
                _lastKnownOpenContextMenu = null;
            }
        }

        Log.Debug("[UiRoot] UnregisterOpenOverlay completed");
    }

    private void BumpPointerResolveStateVersion()
    {
        Log.Debug("[UiRoot] BumpPointerResolveStateVersion entry with _pointerResolveStateVersion={OldVersion}", _pointerResolveStateVersion);
        _pointerResolveStateVersion++;
        Log.Debug("[UiRoot] BumpPointerResolveStateVersion incremented to {NewVersion}", _pointerResolveStateVersion);
    }

    private bool IsElementConnectedToVisualRootCore(UIElement? element)
    {
        Log.Debug("[UiRoot] IsElementConnectedToVisualRootCore entry with element={ElementType}", element?.GetType().Name ?? "null");

        var result = element != null &&
               (ReferenceEquals(element, _visualRoot) ||
                ReferenceEquals(element.GetVisualRoot(), _visualRoot));

        Log.Debug("[UiRoot] IsElementConnectedToVisualRootCore element={ElementType}, _visualRoot={VisualRootType}, returning {Result}",
            element?.GetType().Name ?? "null", _visualRoot.GetType().Name, result);
        return result;
    }

    private static void AccumulateVisualTreeMetrics(UIElement visual, int depth, ref VisualTreeMetricsAccumulator accumulator)
    {
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics entry with visual={VisualType}, depth={Depth}", visual?.GetType().Name ?? "null", depth);

        accumulator.VisualCount++;
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics VisualCount={VisualCount}", accumulator.VisualCount);

        accumulator.MaxDepth = Math.Max(accumulator.MaxDepth, depth);
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics MaxDepth={MaxDepth}", accumulator.MaxDepth);

        accumulator.UpdateCallCount += visual.UpdateCallCount;
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics UpdateCallCount={UpdateCallCount}", accumulator.UpdateCallCount);

        accumulator.DrawCallCount += visual.DrawCallCount;
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics DrawCallCount={DrawCallCount}", accumulator.DrawCallCount);

        accumulator.MeasureInvalidationCount += visual.MeasureInvalidationCount;
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics MeasureInvalidationCount={MeasureInvalidationCount}", accumulator.MeasureInvalidationCount);

        accumulator.ArrangeInvalidationCount += visual.ArrangeInvalidationCount;
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics ArrangeInvalidationCount={ArrangeInvalidationCount}", accumulator.ArrangeInvalidationCount);

        accumulator.RenderInvalidationCount += visual.RenderInvalidationCount;
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics RenderInvalidationCount={RenderInvalidationCount}", accumulator.RenderInvalidationCount);

        if (IsHighCostVisual(visual))
        {
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics visual is high cost, incrementing HighCostVisualCount");
            accumulator.HighCostVisualCount++;
        }

        if (visual is FrameworkElement frameworkElement)
        {
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics visual is FrameworkElement, updating framework metrics");
            accumulator.FrameworkElementCount++;
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics FrameworkElementCount={FrameworkElementCount}", accumulator.FrameworkElementCount);

            accumulator.MeasureCallCount += frameworkElement.MeasureCallCount;
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics MeasureCallCount={MeasureCallCount}", accumulator.MeasureCallCount);

            accumulator.ArrangeCallCount += frameworkElement.ArrangeCallCount;
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics ArrangeCallCount={ArrangeCallCount}", accumulator.ArrangeCallCount);

            accumulator.MeasureWorkCount += frameworkElement.MeasureWorkCount;
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics MeasureWorkCount={MeasureWorkCount}", accumulator.MeasureWorkCount);

            accumulator.ArrangeWorkCount += frameworkElement.ArrangeWorkCount;
            Log.Debug("[UiRoot] AccumulateVisualTreeMetrics ArrangeWorkCount={ArrangeWorkCount}", accumulator.ArrangeWorkCount);
        }

        var children = visual.GetVisualChildren();
        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics processing {ChildCount} children", children.Count());

        foreach (var child in children)
        {
            AccumulateVisualTreeMetrics(child, depth + 1, ref accumulator);
        }

        Log.Debug("[UiRoot] AccumulateVisualTreeMetrics completed for visual={VisualType}, depth={Depth}", visual?.GetType().Name ?? "null", depth);
    }

    private struct VisualTreeMetricsAccumulator
    {
        public int VisualCount;
        public int FrameworkElementCount;
        public int HighCostVisualCount;
        public int MaxDepth;
        public long MeasureCallCount;
        public long ArrangeCallCount;
        public long MeasureWorkCount;
        public long ArrangeWorkCount;
        public long UpdateCallCount;
        public long DrawCallCount;
        public long MeasureInvalidationCount;
        public long ArrangeInvalidationCount;
        public long RenderInvalidationCount;
    }

    private readonly record struct CachedInputConnectionState(int Version, bool IsConnected);

    private sealed record CachedInputAncestorChain(int Version, UIElement[] Chain);
}
