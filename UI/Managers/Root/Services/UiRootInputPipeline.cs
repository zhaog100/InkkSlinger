using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    private readonly record struct ContextMenuOpenPerfSnapshot(
        int MenuMeasureInvalidationCount,
        int MenuArrangeInvalidationCount,
        int MenuRenderInvalidationCount,
        int RootMeasureInvalidationCount,
        int RootArrangeInvalidationCount,
        int RootRenderInvalidationCount);

    private const double WheelPreciseRetargetCooldownMs = 90d;
    private const float WheelPointerMoveThresholdSquared = 4f;
    private const float ClickPointerReuseThresholdSquared = 9f;
    private string _lastPointerResolvePath = "None";
    private HitTestMetrics? _lastPointerResolveHitTestMetrics;
    private ContextMenu? _lastKnownOpenContextMenu;
    private int _overlayCandidateVersion;
    private OverlayCandidate _cachedTopOverlayCandidate;
    private int _cachedTopOverlayCandidateVersion = -1;
    private bool _cachedTopOverlayCandidateHasValue;
    private bool _hasCachedTopOverlayCandidate;
    private bool _suppressNextLeftReleaseAfterOverlayDismiss;
    private bool _suppressNextRightReleaseAfterOverlayDismiss;
    private bool _suppressCurrentLeftPressGesture;
    private bool _suppressCurrentRightPressGesture;
    private UIElement? _toolTipHoverTarget;
    private ToolTip? _activeToolTip;
    private UIElement? _activeToolTipTarget;
    private double _toolTipHoverElapsedMs;
    private double _activeToolTipElapsedMs;
    private double _timeSinceToolTipClosedMs = double.PositiveInfinity;
    private double _lastInputPointerMoveCapturedDataGridHandlerMs;
    private double _lastInputPointerMoveCapturedTextInputHandlerMs;
    private double _lastInputPointerMoveCapturedScrollViewerHandlerMs;
    private double _lastInputPointerMoveCapturedSliderHandlerMs;
    private double _lastInputPointerMoveCapturedPopupHandlerMs;
    private double _lastInputPointerMoveHyperlinkHandlerMs;
    private double _lastInputPointerMoveContextMenuItemHandlerMs;
    private double _lastInputPointerMoveMenuItemHandlerMs;
    private double _lastInputPointerMoveMenuFocusRestoreMs;
    private double _lastInputPointerRouteOuterContextMenuProbeMs;
    private double _lastInputPointerRouteOuterGateMs;
    private double _lastInputPointerRouteOuterDispatchCallMs;
    private int _lastInputPointerRouteDispatchCount;

    private void RunInputAndEventsPhase(GameTime gameTime)
    {
        Log.Debug("[UiRootInputPipeline] RunInputAndEventsPhase entered with gameTime={GameTime}", gameTime.TotalGameTime);
        _lastInputHitTestCount = 0;
        _lastInputRoutedEventCount = 0;
        _lastInputKeyEventCount = 0;
        _lastInputTextEventCount = 0;
        _lastInputPointerEventCount = 0;
        _lastInputCaptureMs = 0d;
        _lastInputDispatchMs = 0d;
        _lastInputPointerDispatchMs = 0d;
        _lastInputPointerTargetResolveMs = 0d;
        _lastInputHoverUpdateMs = 0d;
        _lastInputPointerRouteMs = 0d;
        _lastInputPointerMoveDispatchMs = 0d;
        _lastInputPointerMoveRoutedEventsMs = 0d;
        _lastInputPointerMoveHandlerMs = 0d;
        _lastInputPointerMovePreviewEventMs = 0d;
        _lastInputPointerMoveBubbleEventMs = 0d;
        _lastInputPointerMoveCapturedDataGridHandlerMs = 0d;
        _lastInputPointerMoveCapturedTextInputHandlerMs = 0d;
        _lastInputPointerMoveCapturedScrollViewerHandlerMs = 0d;
        _lastInputPointerMoveCapturedSliderHandlerMs = 0d;
        _lastInputPointerMoveCapturedPopupHandlerMs = 0d;
        _lastInputPointerMoveHyperlinkHandlerMs = 0d;
        _lastInputPointerMoveContextMenuItemHandlerMs = 0d;
        _lastInputPointerMoveMenuItemHandlerMs = 0d;
        _lastInputPointerMoveMenuFocusRestoreMs = 0d;
        _lastInputPointerRouteOuterContextMenuProbeMs = 0d;
        _lastInputPointerRouteOuterGateMs = 0d;
        _lastInputPointerRouteOuterDispatchCallMs = 0d;
        _lastInputPointerRouteDispatchCount = 0;
        _lastInputPointerResolveContextMenuCheckMs = 0d;
        _lastInputPointerResolveContextMenuOverlayCandidateMs = 0d;
        _lastInputPointerResolveContextMenuCachedMenuMs = 0d;
        _lastInputPointerResolveHoverReuseCheckMs = 0d;
        _lastInputPointerResolveFinalHitTestMs = 0d;
        _lastInputToolTipLifecycleMs = 0d;
        _lastInputCommandRequeryMs = 0d;
        _lastInputKeyDispatchMs = 0d;
        _lastInputTextDispatchMs = 0d;
        _lastVisualUpdateMs = 0d;
        _clickCpuResolveCachedCount = 0;
        _clickCpuResolveCapturedCount = 0;
        _clickCpuResolveHoveredCount = 0;
        _clickCpuResolveHitTestCount = 0;

        var captureStart = Stopwatch.GetTimestamp();
        var delta = _inputManager.Capture();
        _lastInputCaptureMs = Stopwatch.GetElapsedTime(captureStart).TotalMilliseconds;
        Log.Debug("[UiRootInputPipeline] Input captured, IsEmpty={IsEmpty}", delta.IsEmpty);
        var dispatchStart = Stopwatch.GetTimestamp();
        ProcessInputDelta(delta);
        if (ShouldTickToolTipLifecycle())
        {
            Log.Debug("[UiRootInputPipeline] Ticking tool tip lifecycle");
            var tooltipStart = Stopwatch.GetTimestamp();
            TickToolTipLifecycle(gameTime.ElapsedGameTime.TotalMilliseconds);
            _lastInputToolTipLifecycleMs = Stopwatch.GetElapsedTime(tooltipStart).TotalMilliseconds;
        }
        _lastInputDispatchMs = Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds;

        var updateStart = Stopwatch.GetTimestamp();
        RunFrameUpdateParticipants(gameTime);
        _lastVisualUpdateMs = Stopwatch.GetElapsedTime(updateStart).TotalMilliseconds;
        Log.Debug("[UiRootInputPipeline] RunInputAndEventsPhase completed");
    }

    internal void RunInputDeltaForTests(InputDelta delta)
    {
        Log.Debug("[UiRootInputPipeline] RunInputDeltaForTests entered with delta, IsEmpty={IsEmpty}", delta.IsEmpty);
        RunInputDeltaForTests(delta, 0d);
        Log.Debug("[UiRootInputPipeline] RunInputDeltaForTests completed");
    }

    internal void RunInputDeltaForTests(InputDelta delta, double elapsedMs)
    {
        Log.Debug("[UiRootInputPipeline] RunInputDeltaForTests entered with delta, elapsedMs={ElapsedMs}", delta.IsEmpty, elapsedMs);
        _lastInputHitTestCount = 0;
        _lastInputRoutedEventCount = 0;
        _lastInputKeyEventCount = 0;
        _lastInputTextEventCount = 0;
        _lastInputPointerEventCount = 0;
        _lastInputCaptureMs = 0d;
        _lastInputDispatchMs = 0d;
        _lastInputPointerDispatchMs = 0d;
        _lastInputPointerTargetResolveMs = 0d;
        _lastInputHoverUpdateMs = 0d;
        _lastInputPointerRouteMs = 0d;
        _lastInputPointerMoveDispatchMs = 0d;
        _lastInputPointerMoveRoutedEventsMs = 0d;
        _lastInputPointerMoveHandlerMs = 0d;
        _lastInputPointerMovePreviewEventMs = 0d;
        _lastInputPointerMoveBubbleEventMs = 0d;
        _lastInputPointerMoveCapturedDataGridHandlerMs = 0d;
        _lastInputPointerMoveCapturedTextInputHandlerMs = 0d;
        _lastInputPointerMoveCapturedScrollViewerHandlerMs = 0d;
        _lastInputPointerMoveCapturedSliderHandlerMs = 0d;
        _lastInputPointerMoveCapturedPopupHandlerMs = 0d;
        _lastInputPointerMoveHyperlinkHandlerMs = 0d;
        _lastInputPointerMoveContextMenuItemHandlerMs = 0d;
        _lastInputPointerMoveMenuItemHandlerMs = 0d;
        _lastInputPointerMoveMenuFocusRestoreMs = 0d;
        _lastInputPointerRouteOuterContextMenuProbeMs = 0d;
        _lastInputPointerRouteOuterGateMs = 0d;
        _lastInputPointerRouteOuterDispatchCallMs = 0d;
        _lastInputPointerRouteDispatchCount = 0;
        _lastInputPointerResolveContextMenuCheckMs = 0d;
        _lastInputPointerResolveContextMenuOverlayCandidateMs = 0d;
        _lastInputPointerResolveContextMenuCachedMenuMs = 0d;
        _lastInputPointerResolveHoverReuseCheckMs = 0d;
        _lastInputPointerResolveFinalHitTestMs = 0d;
        _lastInputToolTipLifecycleMs = 0d;
        _lastInputCommandRequeryMs = 0d;
        _lastInputKeyDispatchMs = 0d;
        _lastInputTextDispatchMs = 0d;
        _clickCpuResolveCachedCount = 0;
        _clickCpuResolveCapturedCount = 0;
        _clickCpuResolveHoveredCount = 0;
        _clickCpuResolveHitTestCount = 0;
        var dispatchStart = Stopwatch.GetTimestamp();
        ProcessInputDelta(delta);
        if (ShouldTickToolTipLifecycle())
        {
            var tooltipStart = Stopwatch.GetTimestamp();
            TickToolTipLifecycle(Math.Max(0d, elapsedMs));
            _lastInputToolTipLifecycleMs = Stopwatch.GetElapsedTime(tooltipStart).TotalMilliseconds;
        }
        _lastInputDispatchMs = Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds;
        Log.Debug("[UiRootInputPipeline] RunInputDeltaForTests completed");
    }

    private void ProcessInputDelta(InputDelta delta)
    {
        Log.Debug("[UiRootInputPipeline] ProcessInputDelta entered, PointerPosition={PointerPosition}", delta.Current.PointerPosition);
        _inputState.LastPointerPosition = delta.Current.PointerPosition;
        _lastPointerResolvePath = "None";
        _lastPointerResolveHitTestMetrics = null;
        var pointerStart = Stopwatch.GetTimestamp();
        _inputState.CurrentModifiers = GetModifiers(delta.Current.Keyboard);
        if (delta.IsEmpty)
        {
            Log.Debug("[UiRootInputPipeline] Delta is empty, bypassing input processing");
            _lastPointerResolvePath = "NoInputBypass";
            _lastInputPointerDispatchMs = Stopwatch.GetElapsedTime(pointerStart).TotalMilliseconds;
            return;
        }

        var clickResolveHitTests = 0;
        var pointerResolveStart = Stopwatch.GetTimestamp();
        var clickHitTestsBeforeResolve = _lastInputHitTestCount;
        var pointerTarget = ResolvePointerTarget(delta);
        Log.Debug("[UiRootInputPipeline] Pointer target resolved, path={Path}", _lastPointerResolvePath);
        if (delta.LeftPressed || delta.LeftReleased || delta.RightPressed || delta.RightReleased)
        {
            clickResolveHitTests = Math.Max(0, _lastInputHitTestCount - clickHitTestsBeforeResolve);
        }
        _lastInputPointerTargetResolveMs = Stopwatch.GetElapsedTime(pointerResolveStart).TotalMilliseconds;
        var hoverTicks = 0L;
        var pointerRouteTicks = 0L;
        if (delta.PointerMoved)
        {
            Log.Debug("[UiRootInputPipeline] Processing pointer move");
            var moveHitTestsBefore = _lastInputHitTestCount;
            var previousHovered = _inputState.HoveredElement;
            var hoverStart = Stopwatch.GetTimestamp();
            UpdateHover(pointerTarget);
            hoverTicks += Stopwatch.GetTimestamp() - hoverStart;
            var contextMenuMoveHandled = false;
            if (_inputState.CapturedPointerElement == null &&
                TryResolveContextMenuMenuItemTarget(delta.Current.PointerPosition, pointerTarget, out var contextMenuHoverItem))
            {
                Log.Debug("[UiRootInputPipeline] Handling context menu hover item pointer move");
                var hoverHandleStart = Stopwatch.GetTimestamp();
                contextMenuHoverItem.HandlePointerMoveFromInput();
                _lastInputPointerMoveHandlerMs += Stopwatch.GetElapsedTime(hoverHandleStart).TotalMilliseconds;
                contextMenuMoveHandled = true;
            }

            var outerContextMenuProbeStart = Stopwatch.GetTimestamp();
            var hasOpenContextMenu = _lastKnownOpenContextMenu is { IsOpen: true } || TryFindOpenContextMenu(out _);
            _lastInputPointerRouteOuterContextMenuProbeMs += Stopwatch.GetElapsedTime(outerContextMenuProbeStart).TotalMilliseconds;
            var outerGateStart = Stopwatch.GetTimestamp();
            var shouldRouteMove = !contextMenuMoveHandled &&
                                  (hasOpenContextMenu ||
                                  !ReferenceEquals(previousHovered, _inputState.HoveredElement) ||
                                  _inputState.CapturedPointerElement != null);
            _lastInputPointerRouteOuterGateMs += Stopwatch.GetElapsedTime(outerGateStart).TotalMilliseconds;
            Log.Debug("[UiRootInputPipeline] Should route move={ShouldRouteMove}, hasOpenContextMenu={HasOpenContextMenu}", shouldRouteMove, hasOpenContextMenu);
            if (shouldRouteMove)
            {
                var routeStart = Stopwatch.GetTimestamp();
                DispatchPointerMove(pointerTarget, delta.Current.PointerPosition);
                _lastInputPointerRouteOuterDispatchCallMs += Stopwatch.GetElapsedTime(routeStart).TotalMilliseconds;
                _lastInputPointerRouteDispatchCount++;
                pointerRouteTicks += Stopwatch.GetTimestamp() - routeStart;
            }
            if (UseSoftwareCursor)
            {
                Log.Debug("[UiRootInputPipeline] Software cursor active, marking frame for redraw");
                _mustDrawNextFrame = true;
            }
        }

        if (delta.LeftPressed)
        {
            Log.Information("[UiRootInputPipeline] Left button pressed at {PointerPosition}", delta.Current.PointerPosition);
            DismissToolTipForPointerInteraction();
            _suppressCurrentLeftPressGesture = false;
            _lastClickDownTarget = pointerTarget;
            _lastClickDownPointerPosition = delta.Current.PointerPosition;
            _hasLastClickDownPointerPosition = true;
            var routeStart = Stopwatch.GetTimestamp();
            DispatchMouseDown(pointerTarget, delta.Current.PointerPosition, MouseButton.Left);
            if (!_suppressCurrentLeftPressGesture)
            {
                _ = InputGestureService.Execute(
                    MouseButton.Left,
                    _inputState.CurrentModifiers,
                    _inputState.FocusedElement,
                    _visualRoot);
            }
            clickResolveHitTests = 0;
            pointerRouteTicks += Stopwatch.GetTimestamp() - routeStart;
        }

        if (delta.LeftReleased)
        {
            Log.Information("[UiRootInputPipeline] Left button released at {PointerPosition}", delta.Current.PointerPosition);
            var routeStart = Stopwatch.GetTimestamp();
            DispatchMouseUp(pointerTarget, delta.Current.PointerPosition, MouseButton.Left);
            clickResolveHitTests = 0;
            _lastClickUpTarget = pointerTarget;
            _lastClickUpPointerPosition = delta.Current.PointerPosition;
            _hasLastClickUpPointerPosition = true;
            _lastClickDownTarget = null;
            _hasLastClickDownPointerPosition = false;
            pointerRouteTicks += Stopwatch.GetTimestamp() - routeStart;
        }

        if (delta.RightPressed)
        {
            Log.Information("[UiRootInputPipeline] Right button pressed at {PointerPosition}", delta.Current.PointerPosition);
            DismissToolTipForPointerInteraction();
            _suppressCurrentRightPressGesture = false;
            var routeStart = Stopwatch.GetTimestamp();
            DispatchMouseDown(pointerTarget, delta.Current.PointerPosition, MouseButton.Right);
            if (!_suppressCurrentRightPressGesture)
            {
                _ = InputGestureService.Execute(
                    MouseButton.Right,
                    _inputState.CurrentModifiers,
                    _inputState.FocusedElement,
                    _visualRoot);
            }
            clickResolveHitTests = 0;
            pointerRouteTicks += Stopwatch.GetTimestamp() - routeStart;
        }

        if (delta.MiddlePressed)
        {
            Log.Information("[UiRootInputPipeline] Middle button pressed at {PointerPosition}", delta.Current.PointerPosition);
            DismissToolTipForPointerInteraction();
            _ = InputGestureService.Execute(
                MouseButton.Middle,
                _inputState.CurrentModifiers,
                _inputState.FocusedElement,
                _visualRoot);
        }

        if (delta.RightReleased)
        {
            Log.Information("[UiRootInputPipeline] Right button released at {PointerPosition}", delta.Current.PointerPosition);
            var routeStart = Stopwatch.GetTimestamp();
            DispatchMouseUp(pointerTarget, delta.Current.PointerPosition, MouseButton.Right);
            clickResolveHitTests = 0;
            pointerRouteTicks += Stopwatch.GetTimestamp() - routeStart;
        }

        if (delta.WheelDelta != 0)
        {
            Log.Information("[UiRootInputPipeline] Mouse wheel delta={WheelDelta} at {PointerPosition}", delta.WheelDelta, delta.Current.PointerPosition);
            var routeStart = Stopwatch.GetTimestamp();
            DispatchMouseWheel(pointerTarget, delta.Current.PointerPosition, delta.WheelDelta);
            pointerRouteTicks += Stopwatch.GetTimestamp() - routeStart;
        }
        _lastInputHoverUpdateMs = (double)hoverTicks * 1000d / Stopwatch.Frequency;
        _lastInputPointerRouteMs = (double)pointerRouteTicks * 1000d / Stopwatch.Frequency;
        _lastInputPointerDispatchMs = Stopwatch.GetElapsedTime(pointerStart).TotalMilliseconds;

        var keyStart = Stopwatch.GetTimestamp();
        for (var i = 0; i < delta.PressedKeys.Count; i++)
        {
            DispatchKeyDown(delta.PressedKeys[i], _inputState.CurrentModifiers);
        }

        for (var i = 0; i < delta.ReleasedKeys.Count; i++)
        {
            DispatchKeyUp(delta.ReleasedKeys[i], _inputState.CurrentModifiers);
        }
        _lastInputKeyDispatchMs = Stopwatch.GetElapsedTime(keyStart).TotalMilliseconds;

        var textStart = Stopwatch.GetTimestamp();
        for (var i = 0; i < delta.TextInput.Count; i++)
        {
            DispatchTextInput(delta.TextInput[i]);
        }
        _lastInputTextDispatchMs = Stopwatch.GetElapsedTime(textStart).TotalMilliseconds;

        if (ShouldInvalidateCommandRequeryForInput(delta))
        {
            Log.Debug("[UiRootInputPipeline] Invalidating command requery suggested");
            var commandRequeryStart = Stopwatch.GetTimestamp();
            CommandManager.InvalidateRequerySuggested();
            _lastInputCommandRequeryMs = Stopwatch.GetElapsedTime(commandRequeryStart).TotalMilliseconds;
        }

        Log.Debug("[UiRootInputPipeline] ProcessInputDelta completed");
    }

    private static bool ShouldInvalidateCommandRequeryForInput(InputDelta delta)
    {
        Log.Debug("[UiRootInputPipeline] ShouldInvalidateCommandRequeryForInput checking");
        if (delta.LeftPressed || delta.LeftReleased ||
            delta.RightPressed || delta.RightReleased ||
            delta.MiddlePressed || delta.MiddleReleased)
        {
            Log.Debug("[UiRootInputPipeline] ShouldInvalidateCommandRequeryForInput returning true (mouse button state changed)");
            return true;
        }

        if (delta.PressedKeys.Count > 0 || delta.ReleasedKeys.Count > 0 || delta.TextInput.Count > 0)
        {
            Log.Debug("[UiRootInputPipeline] ShouldInvalidateCommandRequeryForInput returning true (keyboard/text input present)");
            return true;
        }

        Log.Debug("[UiRootInputPipeline] ShouldInvalidateCommandRequeryForInput returning false");
        return false;
    }

    private UIElement? ResolvePointerTarget(InputDelta delta)
    {
        Log.Debug("[UiRootInputPipeline] ResolvePointerTarget entered");
        _lastPointerResolvePath = "None";
        _lastPointerResolveHitTestMetrics = null;
        var pointerPosition = delta.Current.PointerPosition;
        var requiresPreciseTarget =
            delta.LeftPressed || delta.LeftReleased ||
            delta.RightPressed || delta.RightReleased;

        Log.Debug("[UiRootInputPipeline] ResolvePointerTarget requiresPreciseTarget={RequiresPreciseTarget}", requiresPreciseTarget);

        if (_inputState.CapturedPointerElement != null)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using captured element");
            if (delta.LeftPressed || delta.LeftReleased)
            {
                _clickCpuResolveCapturedCount++;
            }

            return FinalizePointerResolve("Captured", _inputState.CapturedPointerElement);
        }

        if (delta.LeftPressed &&
            !delta.PointerMoved &&
            _lastClickUpTarget != null &&
            IsElementConnectedToVisualRoot(_lastClickUpTarget) &&
            _hasLastClickUpPointerPosition &&
            Vector2.DistanceSquared(_lastClickUpPointerPosition, pointerPosition) <= ClickPointerReuseThresholdSquared)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget reusing last click up target");
            _clickCpuResolveCachedCount++;
            return FinalizePointerResolve("ReuseLastClickUp", _lastClickUpTarget);
        }

        if (delta.LeftReleased &&
            !delta.PointerMoved &&
            _lastClickDownTarget != null &&
            IsElementConnectedToVisualRoot(_lastClickDownTarget) &&
            _hasLastClickDownPointerPosition &&
            Vector2.DistanceSquared(_lastClickDownPointerPosition, pointerPosition) <= ClickPointerReuseThresholdSquared)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget reusing last click down target");
            _clickCpuResolveCachedCount++;
            return FinalizePointerResolve("ReuseLastClickDown", _lastClickDownTarget);
        }

        var bypassClickTargetShortcuts = requiresPreciseTarget && ShouldBypassClickTargetShortcuts(pointerPosition);
        if (requiresPreciseTarget &&
            !bypassClickTargetShortcuts &&
            !delta.PointerMoved &&
            TryReuseCachedPointerResolveTarget(pointerPosition, out var cachedPointerTarget) &&
            cachedPointerTarget != null)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget reusing cached pointer target");
            _clickCpuResolveCachedCount++;
            return FinalizePointerResolve("PointerResolveCacheReuse", cachedPointerTarget);
        }

        if (!requiresPreciseTarget)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget checking context menu");
            var contextMenuCheckStart = Stopwatch.GetTimestamp();
            var hasOpenContextMenu = TryFindOpenContextMenu(out _);
            _lastInputPointerResolveContextMenuCheckMs += Stopwatch.GetElapsedTime(contextMenuCheckStart).TotalMilliseconds;
            if (hasOpenContextMenu)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget found open context menu, doing hit test");
                _lastInputHitTestCount++;
                var contextMenuHitTestStart = Stopwatch.GetTimestamp();
                var contextMenuHit = VisualTreeHelper.HitTest(_visualRoot, pointerPosition);
                _lastInputPointerResolveFinalHitTestMs += Stopwatch.GetElapsedTime(contextMenuHitTestStart).TotalMilliseconds;
                return FinalizePointerResolve("ContextMenuOpenHitTest", contextMenuHit);
            }

            var hoverReuseCheckStart = Stopwatch.GetTimestamp();
            var canReuseHoveredTarget =
                _inputState.HoveredElement != null &&
                (delta.WheelDelta != 0 || ShouldReuseHoveredTargetForPointerMove(_inputState.HoveredElement)) &&
                PointerInsideHoveredTargetForReuse(_inputState.HoveredElement, pointerPosition);
            _lastInputPointerResolveHoverReuseCheckMs += Stopwatch.GetElapsedTime(hoverReuseCheckStart).TotalMilliseconds;
            if (canReuseHoveredTarget)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget reusing hovered target");
                // Do not refresh click-target reuse cache from hover-reuse paths.
                // Hover can be stale while pointer moves without precise retargeting.
                return FinalizePointerResolve("HoverReuse", _inputState.HoveredElement, updatePointerCache: false);
            }
        }

        if (!requiresPreciseTarget && !delta.PointerMoved && delta.WheelDelta == 0)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget returning hovered element with no input");
            return FinalizePointerResolve("HoverNoInput", _inputState.HoveredElement, updatePointerCache: false);
        }

        if (requiresPreciseTarget && !bypassClickTargetShortcuts)
        {
            Log.Debug("[UiRootInputPipeline] ResolvePointerTarget doing precise click target resolution");
            if (TryResolveItemsHostContainerTarget(pointerPosition, out var fastContainerTarget, out _, out var skipCachedAnchorPaths) &&
                fastContainerTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using items host container fast path");
                _clickCpuResolveCachedCount++;
                return FinalizePointerResolve("ItemsHostContainerFastPath", fastContainerTarget);
            }

            if (TryResolvePreciseClickTargetWithinHoveredSubtree(pointerPosition, out var hoveredSubtreeTarget) &&
                hoveredSubtreeTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using hovered subtree hit test");
                _clickCpuResolveHoveredCount++;
                return FinalizePointerResolve("HoveredSubtreeHitTest", hoveredSubtreeTarget);
            }

            if (!skipCachedAnchorPaths &&
                TryResolvePreciseClickTargetWithinAnchorSubtree(_cachedClickTarget, pointerPosition, out var cachedAnchorTarget) &&
                cachedAnchorTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using cached anchor subtree hit test");
                _clickCpuResolveCachedCount++;
                return FinalizePointerResolve("CachedAnchorSubtreeHitTest", cachedAnchorTarget);
            }

            if (!skipCachedAnchorPaths &&
                _cachedClickTarget != null &&
                TryResolveClickTargetFromCandidate(_cachedClickTarget, pointerPosition, out var cachedClickTarget) &&
                cachedClickTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using cached click candidate");
                _clickCpuResolveCachedCount++;
                return FinalizePointerResolve("CachedClickCandidate", cachedClickTarget);
            }

            if (TryResolveClickTargetFromHovered(pointerPosition, out var hoveredClickTarget) &&
                hoveredClickTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using hovered click candidate");
                _clickCpuResolveHoveredCount++;
                return FinalizePointerResolve("HoveredClickCandidate", hoveredClickTarget);
            }

            if (!skipCachedAnchorPaths &&
                TryGetClickHostAnchor(_cachedClickTarget, out var cachedHostAnchor) &&
                TryResolvePreciseClickTargetWithinAnchorSubtree(cachedHostAnchor, pointerPosition, out var cachedHostTarget) &&
                cachedHostTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using cached host subtree hit test");
                _clickCpuResolveCachedCount++;
                return FinalizePointerResolve("CachedHostSubtreeHitTest", cachedHostTarget);
            }

            if (HasMultipleTopLevelVisualChildren() &&
                TryResolveTopLevelSubtreeHitTest(pointerPosition, out var topLevelSubtreeTarget, out _) &&
                topLevelSubtreeTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] ResolvePointerTarget using top level subtree hit test");
                return FinalizePointerResolve("TopLevelSubtreeHitTest", topLevelSubtreeTarget);
            }
        }

        _lastInputHitTestCount++;
        if (requiresPreciseTarget)
        {
            _clickCpuResolveHitTestCount++;
        }

        var finalPath = bypassClickTargetShortcuts ? "OverlayBypassHitTest" : "HitTest";
        Log.Debug("[UiRootInputPipeline] ResolvePointerTarget doing final hit test, path={Path}", finalPath);
        var finalHitTestStart = Stopwatch.GetTimestamp();
        var hit = VisualTreeHelper.HitTest(_visualRoot, pointerPosition, out var metrics);
        _lastInputPointerResolveFinalHitTestMs += Stopwatch.GetElapsedTime(finalHitTestStart).TotalMilliseconds;
        _lastPointerResolveHitTestMetrics = metrics;
        return FinalizePointerResolve(finalPath, hit);
    }

    private bool ShouldBypassClickTargetShortcuts(Vector2 pointerPosition)
    {
        Log.Debug("[UiRootInputPipeline] ShouldBypassClickTargetShortcuts checking overlay state");
        // Cached click-target shortcuts are unsafe while any overlay is open because
        // submenus can render outside root overlay bounds.
        _ = pointerPosition;
        var result = TryGetTopOverlayCandidate(out _);
        Log.Debug("[UiRootInputPipeline] ShouldBypassClickTargetShortcuts returning {Result}", result);
        return result;
    }

    private bool TryReuseCachedPointerResolveTarget(Vector2 pointerPosition, out UIElement? target)
    {
        Log.Debug("[UiRootInputPipeline] TryReuseCachedPointerResolveTarget entered");
        target = null;
        if (!_hasCachedPointerResolveTarget || _cachedPointerResolveTarget == null)
        {
            Log.Debug("[UiRootInputPipeline] TryReuseCachedPointerResolveTarget no cached target");
            return false;
        }

        if (!IsElementConnectedToVisualRoot(_cachedPointerResolveTarget))
        {
            Log.Debug("[UiRootInputPipeline] TryReuseCachedPointerResolveTarget cached target disconnected, clearing");
            _hasCachedPointerResolveTarget = false;
            _cachedPointerResolveTarget = null;
            return false;
        }

        if (Vector2.DistanceSquared(_cachedPointerResolvePointerPosition, pointerPosition) > ClickPointerReuseThresholdSquared)
        {
            Log.Debug("[UiRootInputPipeline] TryReuseCachedPointerResolveTarget pointer moved too far");
            return false;
        }

        var stateStamp = GetPointerResolveStateStamp();
        if (stateStamp != _cachedPointerResolveStateStamp)
        {
            Log.Debug("[UiRootInputPipeline] TryReuseCachedPointerResolveTarget state stamp mismatch");
            return false;
        }

        Log.Debug("[UiRootInputPipeline] TryReuseCachedPointerResolveTarget cache hit");
        target = _cachedPointerResolveTarget;
        return true;
    }

    private void UpdateCachedPointerResolveTarget(Vector2 pointerPosition, UIElement? target)
    {
        Log.Debug("[UiRootInputPipeline] UpdateCachedPointerResolveTarget entered with target={TargetType}", target?.GetType().Name ?? "null");
        if (target == null || !IsElementConnectedToVisualRoot(target))
        {
            Log.Debug("[UiRootInputPipeline] UpdateCachedPointerResolveTarget clearing cache");
            _hasCachedPointerResolveTarget = false;
            _cachedPointerResolveTarget = null;
            return;
        }

        _cachedPointerResolveTarget = target;
        _cachedPointerResolvePointerPosition = pointerPosition;
        _cachedPointerResolveStateStamp = GetPointerResolveStateStamp();
        _hasCachedPointerResolveTarget = true;
        Log.Debug("[UiRootInputPipeline] UpdateCachedPointerResolveTarget cached target updated");
    }

    private UIElement? FinalizePointerResolve(string path, UIElement? target, bool updatePointerCache = true)
    {
        Log.Debug("[UiRootInputPipeline] FinalizePointerResolve path={Path}, target={TargetType}, updateCache={UpdateCache}", path, target?.GetType().Name ?? "null", updatePointerCache);
        _lastPointerResolvePath = path;
        if (updatePointerCache)
        {
            UpdateCachedPointerResolveTarget(_inputState.LastPointerPosition, target);
        }
        return target;
    }

    private int GetPointerResolveStateStamp()
    {
        return _pointerResolveStateVersion;
    }

    private void UpdateHover(UIElement? hovered)
    {
        Log.Debug("[UiRootInputPipeline] UpdateHover entered with hovered={HoveredType}", hovered?.GetType().Name ?? "null");
        hovered = ResolveHostedHoverTargetWithinTextInputSubtree(hovered);
        hovered = PromoteHoverTarget(hovered);
        var previousHovered = _inputState.HoveredElement;
        if (ReferenceEquals(previousHovered, hovered))
        {
            Log.Debug("[UiRootInputPipeline] UpdateHover early exit - same element");
            return;
        }

        Log.Debug("[UiRootInputPipeline] UpdateHover changing from {PreviousType} to {NewType}", previousHovered?.GetType().Name ?? "null", hovered?.GetType().Name ?? "null");
        SetHoverState(previousHovered, isMouseOver: false);

        _inputState.HoveredElement = hovered;
        RefreshCachedWheelTargets(hovered);
        RefreshCachedClickTarget(hovered);
        SetHoverState(hovered, isMouseOver: true);

        var pointerPosition = _inputState.LastPointerPosition;
        if (previousHovered != null)
        {
            Log.Debug("[UiRootInputPipeline] UpdateHover raising MouseLeave on {Type}", previousHovered.GetType().Name);
            _lastInputRoutedEventCount++;
            previousHovered.RaiseRoutedEventInternal(
                UIElement.MouseLeaveEvent,
                new MouseRoutedEventArgs(UIElement.MouseLeaveEvent, pointerPosition, MouseButton.Left, _inputState.CurrentModifiers));
        }

        if (hovered != null)
        {
            Log.Debug("[UiRootInputPipeline] UpdateHover raising MouseEnter on {Type}", hovered.GetType().Name);
            _lastInputRoutedEventCount++;
            hovered.RaiseRoutedEventInternal(
                UIElement.MouseEnterEvent,
                new MouseRoutedEventArgs(UIElement.MouseEnterEvent, pointerPosition, MouseButton.Left, _inputState.CurrentModifiers));
        }

        UpdateToolTipHoverTarget(hovered);
    }

    private UIElement? ResolveHostedHoverTargetWithinTextInputSubtree(UIElement? hovered)
    {
        Log.Debug("[UiRootInputPipeline] ResolveHostedHoverTargetWithinTextInputSubtree entered with hovered={HoveredType}", hovered?.GetType().Name ?? "null");
        if (hovered == null)
        {
            Log.Debug("[UiRootInputPipeline] ResolveHostedHoverTargetWithinTextInputSubtree returning null (hovered is null)");
            return null;
        }

        if (!TryResolveHoverTargetWithinTextInputSubtree(hovered, _inputState.LastPointerPosition, out var hostedHoverTarget) ||
            hostedHoverTarget == null)
        {
            Log.Debug("[UiRootInputPipeline] ResolveHostedHoverTargetWithinTextInputSubtree returning original hovered");
            return hovered;
        }

        Log.Debug("[UiRootInputPipeline] ResolveHostedHoverTargetWithinTextInputSubtree returning hosted target {Type}", hostedHoverTarget.GetType().Name);
        return hostedHoverTarget;
    }

    private UIElement? PromoteHoverTarget(UIElement? hovered)
    {
        Log.Debug("[UiRootInputPipeline] PromoteHoverTarget entered with hovered={HoveredType}", hovered?.GetType().Name ?? "null");
        if (hovered == null)
        {
            Log.Debug("[UiRootInputPipeline] PromoteHoverTarget returning null (hovered is null)");
            return hovered;
        }

        for (var current = hovered; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (IsHoverHostElement(current))
            {
                Log.Debug("[UiRootInputPipeline] PromoteHoverTarget promoting to {Type}", current.GetType().Name);
                return current;
            }
        }

        Log.Debug("[UiRootInputPipeline] PromoteHoverTarget no promotion needed");
        return hovered;
    }

    private static bool IsHoverHostElement(UIElement element)
    {
        return element is ITextInputControl or Button or Thumb or GridSplitter or ListBoxItem or DataGridRow or TabItem or TreeViewItem;
    }

    private static void SetHoverState(UIElement? element, bool isMouseOver)
    {
        Log.Debug("[UiRootInputPipeline] SetHoverState element={ElementType}, isMouseOver={IsMouseOver}", element?.GetType().Name ?? "null", isMouseOver);
        switch (element)
        {
            case null:
                return;
            case ITextInputControl textInput:
            {
                textInput.SetMouseOverFromInput(isMouseOver);
                return;
            }
            case Button button:
            {
                button.SetMouseOverFromInput(isMouseOver);
                return;
            }
            case Thumb thumb:
            {
                thumb.SetMouseOverFromInput(isMouseOver);
                return;
            }
            case GridSplitter gridSplitter:
            {
                gridSplitter.SetMouseOverFromInput(isMouseOver);
                return;
            }
            case ListBoxItem listBoxItem:
            {
                if (listBoxItem.IsMouseOver != isMouseOver)
                {
                    Log.Debug("[UiRootInputPipeline] SetHoverState ListBoxItem IsMouseOver changing to {IsMouseOver}", isMouseOver);
                    listBoxItem.IsMouseOver = isMouseOver;
                }
                return;
            }
            case DataGridRow dataGridRow:
            {
                if (dataGridRow.IsMouseOver != isMouseOver)
                {
                    Log.Debug("[UiRootInputPipeline] SetHoverState DataGridRow IsMouseOver changing to {IsMouseOver}", isMouseOver);
                    dataGridRow.IsMouseOver = isMouseOver;
                }
                return;
            }
            case TabItem tabItem:
            {
                if (tabItem.IsMouseOver != isMouseOver)
                {
                    Log.Debug("[UiRootInputPipeline] SetHoverState TabItem IsMouseOver changing to {IsMouseOver}", isMouseOver);
                    tabItem.IsMouseOver = isMouseOver;
                }
                return;
            }
            case TreeViewItem treeViewItem:
            {
                if (treeViewItem.IsMouseOver != isMouseOver)
                {
                    Log.Debug("[UiRootInputPipeline] SetHoverState TreeViewItem IsMouseOver changing to {IsMouseOver}", isMouseOver);
                    treeViewItem.IsMouseOver = isMouseOver;
                }
                return;
            }
        }
    }

    private void DismissToolTipForPointerInteraction()
    {
        Log.Debug("[UiRootInputPipeline] DismissToolTipForPointerInteraction entered");
        _toolTipHoverTarget = null;
        _toolTipHoverElapsedMs = 0d;
        CloseActiveToolTip();
        Log.Debug("[UiRootInputPipeline] DismissToolTipForPointerInteraction completed");
    }

    private void UpdateToolTipHoverTarget(UIElement? hovered)
    {
        Log.Debug("[UiRootInputPipeline] UpdateToolTipHoverTarget entered with hovered={HoveredType}", hovered?.GetType().Name ?? "null");
        if (TryResolveToolTipSourceFromHover(hovered, out var resolvedTarget))
        {
            Log.Debug("[UiRootInputPipeline] UpdateToolTipHoverTarget resolved tooltip source {Type}", resolvedTarget.GetType().Name);
            if (ReferenceEquals(_toolTipHoverTarget, resolvedTarget))
            {
                Log.Debug("[UiRootInputPipeline] UpdateToolTipHoverTarget same target, no change");
                return;
            }

            _toolTipHoverTarget = resolvedTarget;
            _toolTipHoverElapsedMs = 0d;
            if (_activeToolTipTarget != null &&
                !ReferenceEquals(_activeToolTipTarget, resolvedTarget))
            {
                Log.Debug("[UiRootInputPipeline] UpdateToolTipHoverTarget different target, closing active tooltip");
                CloseActiveToolTip();
            }

            return;
        }

        Log.Debug("[UiRootInputPipeline] UpdateToolTipHoverTarget no tooltip source found");
        _toolTipHoverTarget = null;
        _toolTipHoverElapsedMs = 0d;
        CloseActiveToolTip();
    }

    private bool ShouldTickToolTipLifecycle()
    {
        var result = _activeToolTip != null ||
               _toolTipHoverTarget != null ||
               _timeSinceToolTipClosedMs != double.PositiveInfinity;
        Log.Debug("[UiRootInputPipeline] ShouldTickToolTipLifecycle returning {Result}", result);
        return result;
    }

    private void TickToolTipLifecycle(double elapsedMs)
    {
        Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle entered with elapsedMs={ElapsedMs}", elapsedMs);
        if (_timeSinceToolTipClosedMs != double.PositiveInfinity)
        {
            _timeSinceToolTipClosedMs += elapsedMs;
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle time since closed: {TimeSinceClosed}ms", _timeSinceToolTipClosedMs);
        }

        if (_activeToolTip != null)
        {
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle active tooltip present");
            if (!_activeToolTip.IsOpen)
            {
                Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle active tooltip closed, closing");
                CloseActiveToolTip();
                return;
            }

            _activeToolTipElapsedMs += elapsedMs;
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle active tooltip elapsed: {ElapsedMs}ms", _activeToolTipElapsedMs);
            if (_activeToolTipTarget == null ||
                !IsElementConnectedToVisualRoot(_activeToolTipTarget) ||
                !_activeToolTipTarget.IsEnabled ||
                !ReferenceEquals(_toolTipHoverTarget, _activeToolTipTarget))
            {
                Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle active tooltip target invalid, closing");
                CloseActiveToolTip();
                return;
            }

            var showDuration = ToolTipService.GetShowDuration(_activeToolTipTarget);
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle showDuration={ShowDuration}ms, elapsed={ElapsedMs}ms", showDuration, _activeToolTipElapsedMs);
            if (_activeToolTipElapsedMs >= showDuration)
            {
                Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle show duration reached, closing tooltip");
                _toolTipHoverTarget = null;
                _toolTipHoverElapsedMs = 0d;
                CloseActiveToolTip();
                return;
            }
        }

        if (_toolTipHoverTarget == null ||
            _activeToolTip != null ||
            !IsElementConnectedToVisualRoot(_toolTipHoverTarget) ||
            !_toolTipHoverTarget.IsEnabled)
        {
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle no valid hover target for new tooltip");
            return;
        }

        var initialDelay = ToolTipService.GetInitialShowDelay(_toolTipHoverTarget);
        var betweenDelay = ToolTipService.GetBetweenShowDelay(_toolTipHoverTarget);
        var requiredDelay = _timeSinceToolTipClosedMs <= betweenDelay ? 0 : initialDelay;
        _toolTipHoverElapsedMs += elapsedMs;
        Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle requiredDelay={RequiredDelay}ms, hoverElapsed={HoverElapsedMs}ms", requiredDelay, _toolTipHoverElapsedMs);
        if (_toolTipHoverElapsedMs < requiredDelay)
        {
            return;
        }

        if (!TryBuildToolTipForTarget(_toolTipHoverTarget, out var tooltip) ||
            tooltip == null)
        {
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle could not build tooltip");
            return;
        }

        var host = FindHostPanelForElement(_toolTipHoverTarget);
        if (host == null)
        {
            Log.Debug("[UiRootInputPipeline] TickToolTipLifecycle no host panel found");
            return;
        }

        Log.Information("[UiRootInputPipeline] TickToolTipLifecycle showing tooltip for {TargetType}", _toolTipHoverTarget.GetType().Name);
        tooltip.ShowFor(host, _toolTipHoverTarget);
        _activeToolTip = tooltip;
        _activeToolTipTarget = _toolTipHoverTarget;
        _activeToolTipElapsedMs = 0d;
    }

    private static bool TryResolveToolTipSourceFromHover(UIElement? hovered, out UIElement target)
    {
        for (var current = hovered; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (!ToolTipService.GetIsEnabled(current))
            {
                continue;
            }

            if (ToolTipService.GetToolTip(current) != null)
            {
                target = current;
                return true;
            }
        }

        target = null!;
        return false;
    }

    private static bool TryBuildToolTipForTarget(UIElement target, out ToolTip tooltip)
    {
        var toolTipValue = ToolTipService.GetToolTip(target);
        switch (toolTipValue)
        {
            case null:
                tooltip = null!;
                return false;
            case ToolTip providedToolTip:
                tooltip = providedToolTip;
                return true;
            case UIElement element:
                throw new InvalidOperationException(
                    $"ToolTipService.ToolTip does not support UIElement values ('{element.GetType().Name}') " +
                    "because reparenting live visuals is unsafe. Use a ToolTip instance instead.");
            default:
                tooltip = new ToolTip
                {
                    Content = new Label
                    {
                        Content = toolTipValue.ToString() ?? string.Empty
                    }
                };
                return true;
        }
    }

    private void CloseActiveToolTip()
    {
        Log.Debug("[UiRootInputPipeline] CloseActiveToolTip entered");
        if (_activeToolTip == null)
        {
            Log.Debug("[UiRootInputPipeline] CloseActiveToolTip no active tooltip");
            return;
        }

        Log.Information("[UiRootInputPipeline] CloseActiveToolTip closing tooltip");
        _activeToolTip.Close();
        _activeToolTip = null;
        _activeToolTipTarget = null;
        _activeToolTipElapsedMs = 0d;
        _timeSinceToolTipClosedMs = 0d;
    }

    private void DispatchPointerMove(UIElement? target, Vector2 pointerPosition)
    {
        Log.Debug("[UiRootInputPipeline] DispatchPointerMove entered target={TargetType}, position={Position}", target?.GetType().Name ?? "null", pointerPosition);
        var routedTarget = _inputState.CapturedPointerElement ?? target;
        if (routedTarget == null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove no routed target, early exit");
            return;
        }

        var dispatchStart = Stopwatch.GetTimestamp();
        _lastInputPointerEventCount++;
        var routedEventsStart = Stopwatch.GetTimestamp();
        _lastInputRoutedEventCount += 2;
        var previewStart = Stopwatch.GetTimestamp();
        routedTarget.RaiseRoutedEventInternal(UIElement.PreviewMouseMoveEvent, new MouseRoutedEventArgs(UIElement.PreviewMouseMoveEvent, pointerPosition, MouseButton.Left, _inputState.CurrentModifiers));
        _lastInputPointerMovePreviewEventMs += Stopwatch.GetElapsedTime(previewStart).TotalMilliseconds;
        var bubbleStart = Stopwatch.GetTimestamp();
        routedTarget.RaiseRoutedEventInternal(UIElement.MouseMoveEvent, new MouseRoutedEventArgs(UIElement.MouseMoveEvent, pointerPosition, MouseButton.Left, _inputState.CurrentModifiers));
        _lastInputPointerMoveBubbleEventMs += Stopwatch.GetElapsedTime(bubbleStart).TotalMilliseconds;
        _lastInputPointerMoveRoutedEventsMs += Stopwatch.GetElapsedTime(routedEventsStart).TotalMilliseconds;

        if (_inputState.CapturedPointerElement is DataGrid dragDataGrid)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling DataGrid capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragDataGrid.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
            _lastInputPointerMoveCapturedDataGridHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement is ITextInputControl dragTextInput)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling ITextInputControl capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragTextInput.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
            _lastInputPointerMoveCapturedTextInputHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement is Thumb dragThumb)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling Thumb capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragThumb.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement is GridSplitter dragGridSplitter)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling GridSplitter capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragGridSplitter.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement is ScrollViewer dragScrollViewer)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling ScrollViewer capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragScrollViewer.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
            _lastInputPointerMoveCapturedScrollViewerHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement is Slider dragSlider)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling Slider capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragSlider.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
            _lastInputPointerMoveCapturedSliderHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement is Popup dragPopup)
        {
            Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling Popup capture");
            var handlerStart = Stopwatch.GetTimestamp();
            dragPopup.HandlePointerMoveFromInput(pointerPosition);
            var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            _lastInputPointerMoveHandlerMs += elapsed;
            _lastInputPointerMoveCapturedPopupHandlerMs += elapsed;
        }
        else if (_inputState.CapturedPointerElement == null)
        {
            if (target is IHyperlinkHoverHost hyperlinkHoverHost)
            {
                Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling hyperlink hover host");
                var handlerStart = Stopwatch.GetTimestamp();
                hyperlinkHoverHost.UpdateHoveredHyperlinkFromPointer(pointerPosition);
                var elapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
                _lastInputPointerMoveHandlerMs += elapsed;
                _lastInputPointerMoveHyperlinkHandlerMs += elapsed;
            }

            var resolved = TryResolveContextMenuMenuItemTarget(pointerPosition, target, out var contextMenuMenuItem);
            if (resolved)
            {
                Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling context menu menu item");
                var hoverHandleStart = Stopwatch.GetTimestamp();
                contextMenuMenuItem.HandlePointerMoveFromInput();
                var elapsed = Stopwatch.GetElapsedTime(hoverHandleStart).TotalMilliseconds;
                _lastInputPointerMoveHandlerMs += elapsed;
                _lastInputPointerMoveContextMenuItemHandlerMs += elapsed;
                _lastInputPointerMoveDispatchMs += Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds;
                return;
            }

            if (target is MenuItem menuItem)
            {
                Log.Debug("[UiRootInputPipeline] DispatchPointerMove handling MenuItem");
                var handlerStart = Stopwatch.GetTimestamp();
                menuItem.HandlePointerMoveFromInput();
                var handlerElapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
                _lastInputPointerMoveHandlerMs += handlerElapsed;
                _lastInputPointerMoveMenuItemHandlerMs += handlerElapsed;
                if (menuItem.OwnerMenu is { } ownerMenu)
                {
                    var focusRestoreStart = Stopwatch.GetTimestamp();
                    TrySynchronizeMenuFocusRestore(ownerMenu);
                    _lastInputPointerMoveMenuFocusRestoreMs += Stopwatch.GetElapsedTime(focusRestoreStart).TotalMilliseconds;
                }

                _lastInputPointerMoveDispatchMs += Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds;
                return;
            }
        }

        _lastInputPointerMoveDispatchMs += Stopwatch.GetElapsedTime(dispatchStart).TotalMilliseconds;
        Log.Debug("[UiRootInputPipeline] DispatchPointerMove completed");
    }

    private void DispatchMouseDown(UIElement? target, Vector2 pointerPosition, MouseButton button)
    {
        Log.Debug("[UiRootInputPipeline] DispatchMouseDown target={TargetType}, position={Position}, button={Button}", target?.GetType().Name ?? "null", pointerPosition, button);
        if (TryFindMenuInMenuMode(out var activeMenu) &&
            (target == null || !activeMenu.ContainsElement(target)))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown closing menus in menu mode");
            activeMenu.CloseAllSubmenus(restoreFocus: true);
            TrySynchronizeMenuFocusRestore(activeMenu);
        }

        if (button == MouseButton.Left &&
            target is ComboBox preDismissComboBox &&
            preDismissComboBox.IsDropDownOpen &&
            preDismissComboBox.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown ComboBox handled pointer down");
            SetFocus(preDismissComboBox);
            return;
        }

        var dismissResult = TryDismissOverlayOnOutsidePointerDown(pointerPosition, target);
        if (dismissResult.Consumed)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown overlay dismissed, suppressing gesture");
            if (button == MouseButton.Left)
            {
                _suppressCurrentLeftPressGesture = true;
                _suppressNextLeftReleaseAfterOverlayDismiss = true;
            }
            else if (button == MouseButton.Right)
            {
                _suppressCurrentRightPressGesture = true;
                _suppressNextRightReleaseAfterOverlayDismiss = true;
            }

            return;
        }

        if (target == null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown no target, early exit");
            return;
        }

        if (button == MouseButton.Left &&
            target is not Button &&
            TryFindAncestor<Button>(target, out var ancestorButton) &&
            ancestorButton != null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown promoting to ancestor Button");
            target = ancestorButton;
        }

        UpdateHover(target);

        UIElement? textInputTarget = null;
        if (button == MouseButton.Left &&
            TryFindWheelTextInputAncestor(target, out var ancestorTextInput) &&
            ancestorTextInput != null)
        {
            textInputTarget = ancestorTextInput;
        }

        RefreshCachedClickTarget(target);

        _lastInputPointerEventCount++;
        _lastInputRoutedEventCount += 2;
        target.RaiseRoutedEventInternal(UIElement.PreviewMouseDownEvent, new MouseRoutedEventArgs(UIElement.PreviewMouseDownEvent, pointerPosition, button, _inputState.CurrentModifiers));
        target.RaiseRoutedEventInternal(UIElement.MouseDownEvent, new MouseRoutedEventArgs(UIElement.MouseDownEvent, pointerPosition, button, _inputState.CurrentModifiers));
        var dataGridFocusTarget = target != null &&
                                  TryFindAncestor<DataGrid>(target, out var focusedDataGrid) &&
                                  focusedDataGrid != null &&
                                  (target is not ITextInputControl || focusedDataGrid.ShouldRetainFocusForInputTarget(target))
            ? focusedDataGrid
            : null;
        var expanderTarget = target is Expander directExpander
            ? directExpander
            : (target != null && TryFindAncestor<Expander>(target, out var ancestorExpander)
                ? ancestorExpander
                : null);

        if (target is not Menu && target is not MenuItem)
        {
            SetFocus(dataGridFocusTarget ?? textInputTarget ?? target);
        }

        if (target is MenuItem menuItemTarget)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown handling MenuItem");
            _ = menuItemTarget.HandlePointerDownFromInput();
            if (menuItemTarget.OwnerMenu is { } ownerMenu)
            {
                TrySynchronizeMenuFocusRestore(ownerMenu);
            }
            return;
        }

        if (button == MouseButton.Left &&
            TryResolveContextMenuMenuItemTarget(pointerPosition, target, out var contextMenuMenuItem))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown handling context menu menu item");
            _ = contextMenuMenuItem.HandlePointerDownFromInput(); return;
        }

        if (button == MouseButton.Left &&
            target != null &&
            dataGridFocusTarget != null &&
            dataGridFocusTarget.HandlePointerDownFromInput(target, pointerPosition, _inputState.CurrentModifiers, out var captureDataGrid))
        {
            if (captureDataGrid)
            {
                Log.Debug("[UiRootInputPipeline] DispatchMouseDown DataGrid capturing pointer");
                CapturePointer(dataGridFocusTarget);
            }
        }
        else if (button == MouseButton.Left && target is Button pressedButton)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown Button pressed");
            pressedButton.SetPressedFromInput(true);
            CapturePointer(target);
        }
        else if (button == MouseButton.Left && target is ComboBox comboBox &&
                 comboBox.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown ComboBox handled");
        }
        else if (button == MouseButton.Left && target is Popup popup &&
                 popup.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown Popup captured");
            CapturePointer(target);
        }
        else if (button == MouseButton.Left && target is Thumb thumb &&
                 thumb.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown Thumb captured");
            CapturePointer(target);
        }
        else if (button == MouseButton.Left && target is GridSplitter gridSplitter &&
                 gridSplitter.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown GridSplitter captured");
            CapturePointer(target);
        }
        else if (button == MouseButton.Left && target is Slider slider &&
                 slider.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown Slider captured");
            CapturePointer(target);
        }
        else if (button == MouseButton.Left &&
                 expanderTarget != null &&
                 expanderTarget.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown Expander captured");
            CapturePointer(expanderTarget);
        }
        else if (button == MouseButton.Left && textInputTarget is ITextInputControl textInput)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown ITextInputControl captured");
            textInput.HandlePointerDownFromInput(pointerPosition, extendSelection: (_inputState.CurrentModifiers & ModifierKeys.Shift) != 0);
            CapturePointer(textInputTarget);
        }
        else if (button == MouseButton.Left && target is ScrollViewer scrollViewer &&
                 scrollViewer.HandlePointerDownFromInput(pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseDown ScrollViewer captured");
            CapturePointer(scrollViewer);
        }
        Log.Debug("[UiRootInputPipeline] DispatchMouseDown completed");
    }

    private void DispatchMouseUp(UIElement? target, Vector2 pointerPosition, MouseButton button)
    {
        Log.Debug("[UiRootInputPipeline] DispatchMouseUp target={TargetType}, position={Position}, button={Button}", target?.GetType().Name ?? "null", pointerPosition, button);
        if (button == MouseButton.Left &&
            _suppressNextLeftReleaseAfterOverlayDismiss)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp suppressing left release after overlay dismiss");
            _suppressNextLeftReleaseAfterOverlayDismiss = false;
            return;
        }

        if (button == MouseButton.Right &&
            _suppressNextRightReleaseAfterOverlayDismiss)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp suppressing right release after overlay dismiss");
            _suppressNextRightReleaseAfterOverlayDismiss = false;
            return;
        }

        var routedTarget = _inputState.CapturedPointerElement ?? target;
        if (routedTarget == null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp no routed target, early exit");
            return;
        }

        RefreshCachedClickTarget(routedTarget);

        _lastInputPointerEventCount++;
        _lastInputRoutedEventCount += 2;
        routedTarget.RaiseRoutedEventInternal(UIElement.PreviewMouseUpEvent, new MouseRoutedEventArgs(UIElement.PreviewMouseUpEvent, pointerPosition, button, _inputState.CurrentModifiers));
        routedTarget.RaiseRoutedEventInternal(UIElement.MouseUpEvent, new MouseRoutedEventArgs(UIElement.MouseUpEvent, pointerPosition, button, _inputState.CurrentModifiers));
        if (_inputState.CapturedPointerElement is DataGrid capturedDataGrid && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp DataGrid handle pointer up");
            _ = capturedDataGrid.HandlePointerUpFromInput(pointerPosition);
        }
        else if (_inputState.CapturedPointerElement is Button pressedButton && button == MouseButton.Left)
        {
            var shouldInvoke = ReferenceEquals(target, pressedButton) ||
                               (target != null &&
                                TryFindAncestor<Button>(target, out var ancestorButton) &&
                                ReferenceEquals(ancestorButton, pressedButton));
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp Button released, shouldInvoke={ShouldInvoke}", shouldInvoke);
            pressedButton.SetPressedFromInput(false);
            if (shouldInvoke)
            {
                pressedButton.InvokeFromInput();
            }
        }
        else if (_inputState.CapturedPointerElement is ITextInputControl textInput && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp ITextInputControl handle pointer up");
            textInput.HandlePointerUpFromInput();
        }
        else if (_inputState.CapturedPointerElement is Thumb thumb && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp Thumb handle pointer up");
            thumb.HandlePointerUpFromInput();
        }
        else if (_inputState.CapturedPointerElement is GridSplitter gridSplitter && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp GridSplitter handle pointer up");
            gridSplitter.HandlePointerUpFromInput();
        }
        else if (_inputState.CapturedPointerElement is ScrollViewer scrollViewer && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp ScrollViewer handle pointer up");
            scrollViewer.HandlePointerUpFromInput();
        }
        else if (_inputState.CapturedPointerElement is Slider slider && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp Slider handle pointer up");
            slider.HandlePointerUpFromInput();
        }
        else if (_inputState.CapturedPointerElement is Expander expander && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp Expander handle pointer up");
            expander.HandlePointerUpFromInput(pointerPosition);
        }
        else if (_inputState.CapturedPointerElement is Popup popup && button == MouseButton.Left)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp Popup handle pointer up");
            popup.HandlePointerUpFromInput(pointerPosition);
            if (!popup.IsOpen)
            {
                TrySynchronizePopupFocusRestore(popup);
            }
        }
        else if (_inputState.CapturedPointerElement == null && target is MenuItem menuItemTarget)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp MenuItem handle pointer up");
            _ = menuItemTarget.HandlePointerUpFromInput();
            if (menuItemTarget.OwnerMenu is { } ownerMenu)
            {
                TrySynchronizeMenuFocusRestore(ownerMenu);
            }
        }
        else if (button == MouseButton.Left &&
                 _inputState.CapturedPointerElement == null &&
                 TryResolveContextMenuMenuItemTarget(pointerPosition, target, out var contextMenuMenuItem))
        {
            var invokeStart = Stopwatch.GetTimestamp();
            var handled = contextMenuMenuItem.HandlePointerUpFromInput();
        }

        ReleasePointer(_inputState.CapturedPointerElement);

        if (button == MouseButton.Right)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseUp right button, trying context menu");
            _ = TryOpenContextMenuFromPointer(target, pointerPosition);
        }
        Log.Debug("[UiRootInputPipeline] DispatchMouseUp completed");
    }

    private void DispatchMouseWheel(UIElement? target, Vector2 pointerPosition, int delta)
    {
        Log.Debug("[UiRootInputPipeline] DispatchMouseWheel target={TargetType}, position={Position}, delta={Delta}", target?.GetType().Name ?? "null", pointerPosition, delta);
        var resolvedTarget = target ?? _inputState.HoveredElement;
        if (resolvedTarget == null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel no resolved target, early exit");
            return;
        }

        EnsureCachedWheelTargetsAreCurrent(pointerPosition);
        if (_cachedWheelTextInputTarget != null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel using cached wheel text input target");
            resolvedTarget = _cachedWheelTextInputTarget;
        }
        else if (_cachedWheelScrollViewerTarget != null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel using cached wheel scroll viewer target");
            resolvedTarget = _cachedWheelScrollViewerTarget;
        }

        var hasCachedWheelTarget = _cachedWheelTextInputTarget != null || _cachedWheelScrollViewerTarget != null;
        var hasWheelCapableAncestor = TryFindWheelTextInputAncestor(resolvedTarget, out _) ||
                                      TryFindAncestor<ScrollViewer>(resolvedTarget, out _);
        var pointerInsideResolvedTarget = PointerLikelyInsideElement(resolvedTarget, pointerPosition);
        var pointerInsideCachedTarget =
            (_cachedWheelTextInputTarget != null && PointerLikelyInsideElement(_cachedWheelTextInputTarget, pointerPosition)) ||
            (_cachedWheelScrollViewerTarget != null && PointerLikelyInsideElement(_cachedWheelScrollViewerTarget, pointerPosition));
        var needsPreciseTarget = (!pointerInsideResolvedTarget && !pointerInsideCachedTarget) ||
                                 (!hasCachedWheelTarget && !hasWheelCapableAncestor);
        var pointerMovedSinceLastWheel = !_hasLastWheelPointerPosition ||
                                         Vector2.DistanceSquared(_lastWheelPointerPosition, pointerPosition) > WheelPointerMoveThresholdSquared;
        var cooldownElapsed = _lastWheelPreciseRetargetTimestamp == 0L ||
                              Stopwatch.GetElapsedTime(_lastWheelPreciseRetargetTimestamp).TotalMilliseconds >= WheelPreciseRetargetCooldownMs;
        var cachedViewerAtEdge = _cachedWheelScrollViewerTarget != null &&
                                 !CanScrollViewerInWheelDirection(_cachedWheelScrollViewerTarget, delta);
        var shouldPreciseRetarget = needsPreciseTarget &&
                                    (!hasCachedWheelTarget || pointerMovedSinceLastWheel || cooldownElapsed || cachedViewerAtEdge);
        Log.Debug("[UiRootInputPipeline] DispatchMouseWheel shouldPreciseRetarget={ShouldPreciseRetarget}", shouldPreciseRetarget);
        if (shouldPreciseRetarget)
        {
            if (TryFindWheelCapableTargetAtPointer(pointerPosition, out var fastWheelTarget) &&
                fastWheelTarget != null)
            {
                Log.Debug("[UiRootInputPipeline] DispatchMouseWheel using fast wheel target");
                resolvedTarget = fastWheelTarget;
                RefreshCachedWheelTargets(fastWheelTarget);
            }
            else
            {
                _lastInputHitTestCount++;
                var preciseTarget = VisualTreeHelper.HitTest(_visualRoot, pointerPosition);
                if (preciseTarget != null)
                {
                    Log.Debug("[UiRootInputPipeline] DispatchMouseWheel using precise hit test target");
                    resolvedTarget = preciseTarget;
                    RefreshCachedWheelTargets(preciseTarget);
                }
                else
                {
                    Log.Debug("[UiRootInputPipeline] DispatchMouseWheel precise hit test returned null");
                }
            }

            _lastWheelPreciseRetargetTimestamp = Stopwatch.GetTimestamp();
        }

        _lastInputPointerEventCount++;
        if (HasWheelRoutedEventHandlers(resolvedTarget))
        {
            _lastInputRoutedEventCount += 2;
            resolvedTarget.RaiseRoutedEventInternal(UIElement.PreviewMouseWheelEvent, new MouseWheelRoutedEventArgs(UIElement.PreviewMouseWheelEvent, pointerPosition, delta));
            resolvedTarget.RaiseRoutedEventInternal(UIElement.MouseWheelEvent, new MouseWheelRoutedEventArgs(UIElement.MouseWheelEvent, pointerPosition, delta));
        }

        if (TryFindOpenContextMenu(out var openContextMenu) &&
            openContextMenu.HandleMouseWheelFromInput(pointerPosition, delta))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel context menu handled wheel");
            RefreshHoverAfterWheelContentMutation(pointerPosition);
            TrackWheelPointerPosition(pointerPosition);
            return;
        }

        if (TryHandleTextInputWheel(_cachedWheelTextInputTarget, delta))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel text input handled wheel");
            RefreshHoverAfterWheelContentMutation(pointerPosition);
            TrackWheelPointerPosition(pointerPosition);
            return;
        }

        if (_cachedWheelScrollViewerTarget != null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel cached scroll viewer handling");
            var cachedViewer = _cachedWheelScrollViewerTarget;
            var beforeHorizontal = cachedViewer.HorizontalOffset;
            var beforeVertical = cachedViewer.VerticalOffset;
            var handled = cachedViewer.HandleMouseWheelFromInput(delta);
            if (handled)
            {
                RefreshHoverAfterWheelContentMutation(pointerPosition, cachedViewer);
            }
            else
            {
                RefreshHoverAfterWheel(pointerPosition);
            }
            TrackWheelPointerPosition(pointerPosition);
            return;
        }

        if (TryFindWheelTextInputAncestor(resolvedTarget, out var textInput) &&
            textInput != null &&
            TryHandleTextInputWheel(textInput, delta))
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel wheel text input ancestor handled wheel");
            _cachedWheelTextInputTarget = textInput;
            _cachedWheelScrollViewerTarget = null;
            TrackWheelPointerPosition(pointerPosition);
            return;
        }

        if (TryFindAncestor<ScrollViewer>(resolvedTarget, out var scrollViewer) && scrollViewer != null)
        {
            Log.Debug("[UiRootInputPipeline] DispatchMouseWheel scroll viewer ancestor handling");
            _cachedWheelScrollViewerTarget = scrollViewer;
            _cachedWheelTextInputTarget = null;
            var handled = scrollViewer.HandleMouseWheelFromInput(delta);
            if (handled)
            {
                RefreshHoverAfterWheelContentMutation(pointerPosition, scrollViewer);
            }
            else
            {
                RefreshHoverAfterWheel(pointerPosition);
            }
        }
        TrackWheelPointerPosition(pointerPosition);
        Log.Debug("[UiRootInputPipeline] DispatchMouseWheel completed");
    }

    private void RefreshHoverAfterWheel(Vector2 pointerPosition)
    {
        Log.Debug("[UiRootInputPipeline] RefreshHoverAfterWheel entered position={Position}", pointerPosition);
        _hasCachedPointerResolveTarget = false;
        _cachedPointerResolveTarget = null;

        var existingHovered = _inputState.HoveredElement;
        if (existingHovered != null && PointerInsideHoveredTargetForReuse(existingHovered, pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] RefreshHoverAfterWheel can reuse existing hovered");
            return;
        }

        _lastInputHitTestCount++;
        var hoverTarget = VisualTreeHelper.HitTest(_visualRoot, pointerPosition);
        Log.Debug("[UiRootInputPipeline] RefreshHoverAfterWheel hit test result={HitType}", hoverTarget?.GetType().Name ?? "null");
        UpdateHover(hoverTarget);
    }

    private void RefreshPointerTargetsAfterLayoutMutation()
    {
        Log.Debug("[UiRootInputPipeline] RefreshPointerTargetsAfterLayoutMutation entered");
        _hasCachedPointerResolveTarget = false;
        _cachedPointerResolveTarget = null;
        _cachedClickTarget = null;
        _lastClickDownTarget = null;
        _hasLastClickDownPointerPosition = false;
        _lastClickUpTarget = null;
        _hasLastClickUpPointerPosition = false;
        _cachedWheelTextInputTarget = null;
        _cachedWheelScrollViewerTarget = null;
        BumpPointerResolveStateVersion();
        Log.Debug("[UiRootInputPipeline] RefreshPointerTargetsAfterLayoutMutation completed");
    }

    private void RefreshHoverAfterWheelContentMutation(Vector2 pointerPosition, UIElement? mutationRoot = null)
    {
        Log.Debug("[UiRootInputPipeline] RefreshHoverAfterWheelContentMutation entered position={Position}, mutationRoot={RootType}", pointerPosition, mutationRoot?.GetType().Name ?? "null");
        _hasCachedPointerResolveTarget = false;
        _cachedPointerResolveTarget = null;

        UIElement? hoverTarget = null;
        if (mutationRoot != null && IsElementConnectedToVisualRoot(mutationRoot))
        {
            hoverTarget = VisualTreeHelper.HitTest(mutationRoot, pointerPosition);
        }

        if (hoverTarget == null)
        {
            hoverTarget = VisualTreeHelper.HitTest(_visualRoot, pointerPosition);
        }

        UpdateHover(hoverTarget);
    }

    private void EnsureCachedWheelTargetsAreCurrent(Vector2 pointerPosition)
    {
        if (_cachedWheelTextInputTarget != null &&
            !PointerLikelyInsideElement(_cachedWheelTextInputTarget, pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] EnsureCachedWheelTargetsAreCurrent clearing text input target");
            _cachedWheelTextInputTarget = null;
        }

        if (_cachedWheelScrollViewerTarget != null &&
            !PointerLikelyInsideElement(_cachedWheelScrollViewerTarget, pointerPosition))
        {
            Log.Debug("[UiRootInputPipeline] EnsureCachedWheelTargetsAreCurrent clearing scroll viewer target");
            _cachedWheelScrollViewerTarget = null;
        }
    }

    private bool PointerLikelyInsideElement(UIElement element, Vector2 pointerPosition)
    {
        if (RequiresPrecisePointerContainmentCheck(element))
        {
            return element.HitTest(pointerPosition);
        }

        if (IsPointInsideElementSlot(element, pointerPosition.X, pointerPosition.Y))
        {
            return true;
        }

        // Fallback for non-framework visuals with custom hit geometry.
        return element is not FrameworkElement && element.HitTest(pointerPosition);
    }

    private bool PointerInsideHoveredTargetForReuse(UIElement hovered, Vector2 pointerPosition)
    {
        if (!IsElementConnectedToVisualRoot(hovered))
        {
            return false;
        }

        return hovered.HitTest(pointerPosition);
    }

    private bool RequiresPrecisePointerContainmentCheck(UIElement element)
    {
        foreach (var current in GetInputAncestorChain(element))
        {
            if (current.TryGetLocalRenderTransformSnapshot(out _) ||
                current.TryGetLocalClipSnapshot(out _))
            {
                return true;
            }
        }

        return false;
    }

    private static bool CanScrollViewerInWheelDirection(ScrollViewer viewer, int delta)
    {
        var maxVertical = MathF.Max(0f, viewer.ExtentHeight - viewer.ViewportHeight);
        if (delta < 0)
        {
            return viewer.VerticalOffset < maxVertical - 0.01f;
        }

        if (delta > 0)
        {
            return viewer.VerticalOffset > 0.01f;
        }

        return false;
    }

    private static bool HasWheelRoutedEventHandlers(UIElement target)
    {
        for (var current = target; current != null; current = current.VisualParent)
        {
            if (current.HasRoutedHandlerForEvent(UIElement.PreviewMouseWheelEvent) ||
                current.HasRoutedHandlerForEvent(UIElement.MouseWheelEvent) ||
                EventManager.HasClassHandlers(current.GetType(), UIElement.PreviewMouseWheelEvent) ||
                EventManager.HasClassHandlers(current.GetType(), UIElement.MouseWheelEvent))
            {
                return true;
            }
        }

        return false;
    }

    private void TrackWheelPointerPosition(Vector2 pointerPosition)
    {
        _lastWheelPointerPosition = pointerPosition;
        _hasLastWheelPointerPosition = true;
    }

    private bool TryFindWheelCapableTargetAtPointer(Vector2 pointerPosition, out UIElement? target)
    {
        var hit = VisualTreeHelper.HitTest(_visualRoot, pointerPosition);
        if (hit != null)
        {
            if (TryFindWheelTextInputAncestor(hit, out var textInput) && textInput != null)
            {
                target = textInput;
                return true;
            }

            if (TryFindAncestor<ScrollViewer>(hit, out var scrollViewer) && scrollViewer != null)
            {
                target = scrollViewer;
                return true;
            }
        }

        target = null;
        return false;
    }

    private void RefreshCachedWheelTargets(UIElement? hovered)
    {
        var resetStart = Stopwatch.GetTimestamp();
        var previousTextInput = _cachedWheelTextInputTarget;
        var previousScrollViewer = _cachedWheelScrollViewerTarget;
        _cachedWheelTextInputTarget = null;
        _cachedWheelScrollViewerTarget = null;
        if (hovered == null)
        {
            return;
        }

        if (TryFindWheelTextInputAncestor(hovered, out var textInput) && textInput != null)
        {
            _cachedWheelTextInputTarget = textInput;
            return;
        }

        if (TryFindAncestor<ScrollViewer>(hovered, out var scrollViewer) && scrollViewer != null)
        {
            _cachedWheelScrollViewerTarget = scrollViewer;
            return;
        }
    }

    private bool TryResolveClickTargetFromHovered(Vector2 pointerPosition, out UIElement? target)
    {
        return TryResolveClickTargetFromCandidate(_inputState.HoveredElement, pointerPosition, out target);
    }

    private bool TryResolveTopLevelSubtreeHitTest(Vector2 pointerPosition, out UIElement? target, out string detail)
    {
        target = null;
        detail = "no-candidate";
        EnsureVisualIndexCurrent();
        var rootChildren = _visualIndex.TopLevelVisuals;

        if (rootChildren.Count == 0)
        {
            detail = "root-children=0";
            return false;
        }

        for (var i = rootChildren.Count - 1; i >= 0; i--)
        {
            var candidate = rootChildren[i];
            if (!IsPointInsideElementSlot(candidate, pointerPosition.X, pointerPosition.Y))
            {
                continue;
            }

            _lastInputHitTestCount++;
            _clickCpuResolveHitTestCount++;
            var hit = VisualTreeHelper.HitTest(candidate, pointerPosition);

            if (hit == null)
            {
                detail = $"childIndex={i}; child={candidate.GetType().Name}; result=null";
                continue;
            }

            if (!IsElementConnectedToVisualRoot(hit))
            {
                detail = $"childIndex={i}; child={candidate.GetType().Name}; result={hit.GetType().Name}; connected=false";
                continue;
            }

            if (TryResolveClickTargetFromCandidate(hit, pointerPosition, out var clickTarget) &&
                clickTarget != null)
            {
                hit = clickTarget;
            }

            target = hit;
            detail = $"childIndex={i}; child={candidate.GetType().Name}; result={hit.GetType().Name}";
            return true;
        }

        detail = $"root-children={rootChildren.Count}; matchedSlots=0";
        return false;
    }

    private bool TryResolvePreciseClickTargetWithinHoveredSubtree(Vector2 pointerPosition, out UIElement? target)
    {
        return TryResolvePreciseClickTargetWithinAnchorSubtree(_inputState.HoveredElement, pointerPosition, out target, hoveredStrictMode: true);
    }

    private bool TryResolvePreciseClickTargetWithinAnchorSubtree(
        UIElement? anchor,
        Vector2 pointerPosition,
        out UIElement? target,
        bool hoveredStrictMode = false)
    {
        target = null;
        if (anchor == null ||
            !IsElementConnectedToVisualRoot(anchor) ||
            IsBroadClickAnchor(anchor) ||
            (hoveredStrictMode && !IsNarrowHoveredAnchor(anchor)) ||
            !PointerLikelyInsideElement(anchor, pointerPosition))
        {
            return false;
        }

        _lastInputHitTestCount++;
        _clickCpuResolveHitTestCount++;
        var hit = VisualTreeHelper.HitTest(anchor, pointerPosition);

        if (hit == null)
        {
            return false;
        }

        target = hit;
        return true;
    }

    private bool TryResolveClickTargetWithinTextInputSubtree(
        UIElement candidate,
        Vector2 pointerPosition,
        out UIElement? target)
    {
        target = null;
        if (!TryFindWheelTextInputAncestor(candidate, out var textInputHost) || textInputHost == null)
        {
            return false;
        }

        _lastInputHitTestCount++;
        _clickCpuResolveHitTestCount++;
        var hit = VisualTreeHelper.HitTest(textInputHost, pointerPosition);
        if (hit == null || ReferenceEquals(hit, textInputHost))
        {
            return false;
        }

        for (var current = hit; current != null && !ReferenceEquals(current, textInputHost); current = current.VisualParent ?? current.LogicalParent)
        {
            if (IsKnownClickCapableElement(current))
            {
                target = current;
                return true;
            }
        }

        return false;
    }

    private bool TryResolveHoverTargetWithinTextInputSubtree(
        UIElement candidate,
        Vector2 pointerPosition,
        out UIElement? target)
    {
        target = null;
        if (!TryFindWheelTextInputAncestor(candidate, out var textInputHost) || textInputHost == null)
        {
            return false;
        }

        _lastInputHitTestCount++;
        var hit = VisualTreeHelper.HitTest(textInputHost, pointerPosition);
        if (hit == null || ReferenceEquals(hit, textInputHost))
        {
            return false;
        }

        for (var current = hit; current != null && !ReferenceEquals(current, textInputHost); current = current.VisualParent ?? current.LogicalParent)
        {
            if (IsHoverHostElement(current))
            {
                target = current;
                return true;
            }
        }

        return false;
    }

    private bool TryResolveClickTargetFromCandidate(UIElement? candidate, Vector2 pointerPosition, out UIElement? target)
    {
        target = null;
        if (candidate == null ||
            !IsElementConnectedToVisualRoot(candidate) ||
            !PointerLikelyInsideElement(candidate, pointerPosition))
        {
            return false;
        }

        // Avoid pinning click targeting to ScrollViewer via cached-hover reuse:
        // for item controls hosted inside ScrollViewer (ListBox/ListView), this can
        // bypass child hit-testing and break per-item click semantics.
        if (candidate is ScrollViewer)
        {
            return false;
        }

        // TreeViewItem layout slots include descendant rows when expanded, so
        // candidate shortcutting can incorrectly pin clicks to the ancestor item.
        // Let precise hit-testing determine the concrete row target.
        if (candidate is TreeViewItem)
        {
            return false;
        }

        if (TryResolveClickTargetWithinTextInputSubtree(candidate, pointerPosition, out var descendantTarget) &&
            descendantTarget != null)
        {
            target = descendantTarget;
            return true;
        }

        foreach (var current in GetInputAncestorChain(candidate))
        {
            if (IsKnownClickCapableElement(current))
            {
                target = current;
                return true;
            }
        }

        return false;
    }

    private bool HasMultipleTopLevelVisualChildren()
    {
        EnsureVisualIndexCurrent();
        return _visualIndex.TopLevelVisuals.Count > 1;
    }

    private bool IsBroadClickAnchor(UIElement anchor)
    {
        if (ReferenceEquals(anchor, _visualRoot))
        {
            return true;
        }

        if (ReferenceEquals(anchor.VisualParent, _visualRoot) &&
            anchor is not Popup &&
            anchor is not ContextMenu)
        {
            return true;
        }

        if (anchor is not FrameworkElement frameworkElement)
        {
            return false;
        }

        var slot = frameworkElement.LayoutSlot;
        var anchorArea = MathF.Max(0f, slot.Width) * MathF.Max(0f, slot.Height);
        if (anchorArea <= 0f)
        {
            return false;
        }

        var rootArea = 0f;
        if (_hasLastLayoutViewport)
        {
            rootArea = MathF.Max(0f, _lastLayoutViewport.Width) * MathF.Max(0f, _lastLayoutViewport.Height);
        }
        else if (_visualRoot is FrameworkElement rootFramework)
        {
            var rootSlot = rootFramework.LayoutSlot;
            rootArea = MathF.Max(0f, rootSlot.Width) * MathF.Max(0f, rootSlot.Height);
        }

        if (rootArea <= 0f)
        {
            return false;
        }

        var areaRatio = anchorArea / rootArea;
        return areaRatio >= 0.20f;
    }

    private bool ShouldReuseHoveredTargetForPointerMove(UIElement hovered)
    {
        if (hovered.RenderTransform != null ||
            hovered.HasRoutedHandlerForEvent(UIElement.MouseEnterEvent) ||
            hovered.HasRoutedHandlerForEvent(UIElement.MouseLeaveEvent))
        {
            return false;
        }

        if (hovered is ScrollViewer or ScrollBar)
        {
            return false;
        }

        if (hovered is ITextInputControl or
            ListBox or ListView or DataGrid or
            MenuItem or ComboBoxItem or TabItem)
        {
            return true;
        }

        if (hovered is not FrameworkElement frameworkElement)
        {
            return false;
        }

        var anchorArea = MathF.Max(0f, frameworkElement.LayoutSlot.Width) * MathF.Max(0f, frameworkElement.LayoutSlot.Height);
        if (anchorArea <= 0f)
        {
            return false;
        }

        var rootArea = 0f;
        if (_hasLastLayoutViewport)
        {
            rootArea = MathF.Max(0f, _lastLayoutViewport.Width) * MathF.Max(0f, _lastLayoutViewport.Height);
        }
        else if (_visualRoot is FrameworkElement rootFramework)
        {
            var rootSlot = rootFramework.LayoutSlot;
            rootArea = MathF.Max(0f, rootSlot.Width) * MathF.Max(0f, rootSlot.Height);
        }

        if (rootArea <= 0f)
        {
            return false;
        }

        var areaRatio = anchorArea / rootArea;
        return hovered is Label && areaRatio < 0.02f;
    }

    private bool IsNarrowHoveredAnchor(UIElement anchor)
    {
        if (anchor is ListBoxItem or ListViewItem or DataGridRow or MenuItem or ComboBoxItem or TabItem or TreeViewItem)
        {
            return true;
        }

        if (anchor is ScrollViewer or Panel or ItemsPresenter)
        {
            return false;
        }

        if (anchor is not FrameworkElement frameworkElement)
        {
            return false;
        }

        var slot = frameworkElement.LayoutSlot;
        var anchorArea = MathF.Max(0f, slot.Width) * MathF.Max(0f, slot.Height);
        if (anchorArea <= 0f)
        {
            return false;
        }

        var rootArea = 0f;
        if (_hasLastLayoutViewport)
        {
            rootArea = MathF.Max(0f, _lastLayoutViewport.Width) * MathF.Max(0f, _lastLayoutViewport.Height);
        }
        else if (_visualRoot is FrameworkElement rootFramework)
        {
            var rootSlot = rootFramework.LayoutSlot;
            rootArea = MathF.Max(0f, rootSlot.Width) * MathF.Max(0f, rootSlot.Height);
        }

        if (rootArea <= 0f)
        {
            return false;
        }

        var areaRatio = anchorArea / rootArea;
        return areaRatio <= 0.08f;
    }

    private static bool IsKnownClickCapableElement(UIElement element)
    {
        return element is Button or ITextInputControl or ScrollViewer or ScrollBar or
            ListBoxItem or ListViewItem or DataGridRow or MenuItem or ComboBoxItem or TabItem or TreeViewItem;
    }

    private bool IsElementConnectedToVisualRoot(UIElement element)
    {
        if (_inputConnectionCache.TryGetValue(element, out var cachedState) &&
            cachedState.Version == _inputCacheVersion)
        {
            return cachedState.IsConnected;
        }

        var isConnected = IsElementConnectedToVisualRootCore(element);
        _inputConnectionCache[element] = new CachedInputConnectionState(_inputCacheVersion, isConnected);
        return isConnected;
    }

    private bool TryResolveItemsHostContainerTarget(
        Vector2 pointerPosition,
        out UIElement? target,
        out string detail,
        out bool skipCachedAnchorPaths)
    {
        target = null;
        detail = "none";
        skipCachedAnchorPaths = false;
        var cachedAnchor = _cachedClickTarget;
        var hoveredAnchor = _inputState.HoveredElement;
        var attemptedCached = false;
        var attemptedHovered = false;
        var cachedDetail = "skipped(anchor=null)";
        var hoveredDetail = "skipped(anchor=null)";

        if (cachedAnchor != null &&
            IsElementConnectedToVisualRoot(cachedAnchor) &&
            TryResolveItemsHostContainerTargetFromAnchor(cachedAnchor, pointerPosition, out target, out cachedDetail))
        {
            detail = $"anchor=cached; {cachedDetail}";
            return true;
        }
        attemptedCached = cachedAnchor != null;
        cachedDetail = attemptedCached ? cachedDetail : "skipped(anchor=null)";

        if (hoveredAnchor != null &&
            IsElementConnectedToVisualRoot(hoveredAnchor) &&
            !ReferenceEquals(cachedAnchor, hoveredAnchor) &&
            TryResolveItemsHostContainerTargetFromAnchor(hoveredAnchor, pointerPosition, out target, out hoveredDetail))
        {
            detail = $"anchor=hovered; {hoveredDetail}";
            return true;
        }
        attemptedHovered = hoveredAnchor != null && !ReferenceEquals(cachedAnchor, hoveredAnchor);
        hoveredDetail = attemptedHovered
            ? hoveredDetail
            : (hoveredAnchor == null ? "skipped(anchor=null)" : "skipped(anchor=same-as-cached)");

        skipCachedAnchorPaths = attemptedCached &&
                                (cachedDetail.Contains("hostBoundsHit=false", StringComparison.Ordinal) ||
                                 cachedDetail.Contains("host=null", StringComparison.Ordinal) ||
                                 cachedDetail.Contains("container=null", StringComparison.Ordinal));
        detail = $"cachedMiss={cachedDetail}; hoveredMiss={hoveredDetail}";
        return false;
    }

    private bool TryResolveItemsHostContainerTargetFromAnchor(
        UIElement? anchor,
        Vector2 pointerPosition,
        out UIElement? target,
        out string detail)
    {
        var phaseStart = Stopwatch.GetTimestamp();
        target = null;
        detail = "unknown";
        if (anchor == null)
        {
            detail = "anchor=null";
            return false;
        }

        if (!IsElementConnectedToVisualRoot(anchor))
        {
            detail = "anchor=detached";
            return false;
        }

        var container = FindNearestItemsContainer(anchor);
        var nearestMs = Stopwatch.GetElapsedTime(phaseStart).TotalMilliseconds;
        if (container == null)
        {
            detail = $"container=null nearest={nearestMs:0.###}ms";
            return false;
        }

        if (!IsElementConnectedToVisualRoot(container))
        {
            detail = $"container={container.GetType().Name} detached nearest={nearestMs:0.###}ms";
            return false;
        }

        if (!IsPointerTargetChainInteractive(container))
        {
            detail = $"container={container.GetType().Name} chainInactive nearest={nearestMs:0.###}ms";
            return false;
        }

        var hostStart = Stopwatch.GetTimestamp();
        var host = container.VisualParent as Panel;
        if (host == null)
        {
            detail = $"container={container.GetType().Name} host=null nearest={nearestMs:0.###}ms";
            return false;
        }
        var hostMs = Stopwatch.GetElapsedTime(hostStart).TotalMilliseconds;

        var probeStart = Stopwatch.GetTimestamp();
        var probeX = pointerPosition.X;
        var probeY = pointerPosition.Y;
        if (TryFindAncestor<ScrollViewer>(host, out var ownerScrollViewer) && ownerScrollViewer != null)
        {
            probeX += ownerScrollViewer.HorizontalOffset;
            probeY += ownerScrollViewer.VerticalOffset;
        }
        var probeMs = Stopwatch.GetElapsedTime(probeStart).TotalMilliseconds;

        var hostBoundsStart = Stopwatch.GetTimestamp();
        if (!IsPointInsideElementSlot(host, probeX, probeY))
        {
            var hostBoundsMs = Stopwatch.GetElapsedTime(hostBoundsStart).TotalMilliseconds;
            detail = $"containerHit=false hostBoundsHit=false nearest={nearestMs:0.###}ms host={hostMs:0.###}ms probe={probeMs:0.###}ms hostBounds={hostBoundsMs:0.###}ms";
            return false;
        }
        var hostBoundsHitMs = Stopwatch.GetElapsedTime(hostBoundsStart).TotalMilliseconds;

        var directContainerStart = Stopwatch.GetTimestamp();
        if (container != null && IsPointInsideElementSlot(container, probeX, probeY))
        {
            target = container;
            var directMs = Stopwatch.GetElapsedTime(directContainerStart).TotalMilliseconds;
            detail = $"containerHit=true hostBoundsHit=true nearest={nearestMs:0.###}ms host={hostMs:0.###}ms probe={probeMs:0.###}ms hostBounds={hostBoundsHitMs:0.###}ms direct={directMs:0.###}ms";
            return true;
        }
        var directMissMs = Stopwatch.GetElapsedTime(directContainerStart).TotalMilliseconds;
        detail = $"containerHit=false hostBoundsHit=true nearest={nearestMs:0.###}ms host={hostMs:0.###}ms probe={probeMs:0.###}ms hostBounds={hostBoundsHitMs:0.###}ms direct={directMissMs:0.###}ms";
        return false;
    }

    private static bool IsPointerTargetChainInteractive(UIElement element)
    {
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (!current.IsVisible || !current.IsEnabled || !current.IsHitTestVisible)
            {
                return false;
            }

            if (current is Popup popup && !popup.IsOpen)
            {
                return false;
            }

            if (current is ContextMenu contextMenu && !contextMenu.IsOpen)
            {
                return false;
            }
        }

        return true;
    }

    private static UIElement? FindNearestItemsContainer(UIElement? element)
    {
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (IsItemsContainerElement(current))
            {
                return current;
            }
        }

        return null;
    }

    private static bool IsItemsContainerElement(UIElement element)
    {
        return element is ListBoxItem or ListViewItem or DataGridRow;
    }

    private static bool TryResolveContainerByEstimatedIndex(IReadOnlyList<UIElement> children, float probeX, float probeY, out UIElement? target)
    {
        target = null;
        if (children.Count == 0)
        {
            return false;
        }

        if (!TryFindContainerRange(children, out var firstContainerIndex, out var lastContainerIndex))
        {
            return false;
        }

        if (children[firstContainerIndex] is not FrameworkElement firstContainer ||
            children[lastContainerIndex] is not FrameworkElement lastContainer)
        {
            return false;
        }

        var containerCount = (lastContainerIndex - firstContainerIndex) + 1;
        if (containerCount <= 0)
        {
            return false;
        }

        var top = firstContainer.LayoutSlot.Y;
        var bottom = lastContainer.LayoutSlot.Y + lastContainer.LayoutSlot.Height;
        var span = MathF.Max(1f, bottom - top);
        var averageHeight = span / containerCount;
        var estimated = firstContainerIndex + (int)((probeY - top) / averageHeight);
        estimated = Math.Clamp(estimated, firstContainerIndex, lastContainerIndex);

        if (IsItemsContainerElement(children[estimated]) && IsPointInsideElementSlot(children[estimated], probeX, probeY))
        {
            target = children[estimated];
            return true;
        }

        const int neighborRadius = 6;
        for (var offset = 1; offset <= neighborRadius; offset++)
        {
            var lower = estimated - offset;
            if (lower >= firstContainerIndex &&
                IsItemsContainerElement(children[lower]) &&
                IsPointInsideElementSlot(children[lower], probeX, probeY))
            {
                target = children[lower];
                return true;
            }

            var upper = estimated + offset;
            if (upper <= lastContainerIndex &&
                IsItemsContainerElement(children[upper]) &&
                IsPointInsideElementSlot(children[upper], probeX, probeY))
            {
                target = children[upper];
                return true;
            }
        }

        return false;
    }

    private static bool TryFindContainerRange(IReadOnlyList<UIElement> children, out int firstIndex, out int lastIndex)
    {
        firstIndex = -1;
        for (var i = 0; i < children.Count; i++)
        {
            if (!IsItemsContainerElement(children[i]))
            {
                continue;
            }

            firstIndex = i;
            break;
        }

        if (firstIndex < 0)
        {
            lastIndex = -1;
            return false;
        }

        lastIndex = -1;
        for (var i = children.Count - 1; i >= 0; i--)
        {
            if (!IsItemsContainerElement(children[i]))
            {
                continue;
            }

            lastIndex = i;
            break;
        }

        return lastIndex >= firstIndex;
    }

    private static bool IsPointInsideElementSlot(UIElement element, float x, float y)
    {
        if (!element.IsVisible || !element.IsEnabled || !element.IsHitTestVisible || element is not FrameworkElement frameworkElement)
        {
            return false;
        }

        var slot = frameworkElement.LayoutSlot;
        return x >= slot.X &&
               x <= slot.X + slot.Width &&
               y >= slot.Y &&
               y <= slot.Y + slot.Height;
    }

    private static bool TryGetClickHostAnchor(UIElement? anchor, out UIElement? hostAnchor)
    {
        hostAnchor = null;
        if (anchor == null)
        {
            return false;
        }

        for (var current = anchor.VisualParent ?? anchor.LogicalParent; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is ScrollViewer)
            {
                continue;
            }

            if (current is Panel)
            {
                hostAnchor = current;
                return true;
            }
        }

        return false;
    }

    private static bool IsClickCapableElement(UIElement element)
    {
        if (element is Button or ITextInputControl or ScrollViewer or ScrollBar or
            ListBoxItem or ListViewItem or DataGridRow or ComboBoxItem or TabItem or TreeViewItem)
        {
            return true;
        }

        return element.HasRoutedHandlerForEvent(UIElement.PreviewMouseDownEvent) ||
               element.HasRoutedHandlerForEvent(UIElement.MouseDownEvent) ||
               element.HasRoutedHandlerForEvent(UIElement.PreviewMouseUpEvent) ||
               element.HasRoutedHandlerForEvent(UIElement.MouseUpEvent) ||
               EventManager.HasClassHandlers(element.GetType(), UIElement.PreviewMouseDownEvent) ||
               EventManager.HasClassHandlers(element.GetType(), UIElement.MouseDownEvent) ||
               EventManager.HasClassHandlers(element.GetType(), UIElement.PreviewMouseUpEvent) ||
               EventManager.HasClassHandlers(element.GetType(), UIElement.MouseUpEvent);
    }

    private void RefreshCachedClickTarget(UIElement? anchor)
    {
        _cachedClickTarget = null;
        if (anchor == null)
        {
            return;
        }

        for (var current = anchor; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (IsClickCapableElement(current))
            {
                _cachedClickTarget = current;
                return;
            }
        }
    }

    private void DispatchKeyDown(Keys key, ModifierKeys modifiers)
    {
        var target = _inputState.FocusedElement ?? _visualRoot;
        var dispatchStart = Stopwatch.GetTimestamp();
        var previousScope = _activeKeyboardMenuScope;
        var hadActiveScope = _hasActiveKeyboardMenuScope;
        try
        {
            _activeKeyboardMenuScope = BuildKeyboardMenuScope();
            _hasActiveKeyboardMenuScope = true;
            _lastInputKeyEventCount++;
            _lastInputRoutedEventCount += 2; var previewArgs = new KeyRoutedEventArgs(UIElement.PreviewKeyDownEvent, key, modifiers);
            target.RaiseRoutedEventInternal(UIElement.PreviewKeyDownEvent, previewArgs);
            if (previewArgs.Handled) return;

            var keyArgs = new KeyRoutedEventArgs(UIElement.KeyDownEvent, key, modifiers);
            target.RaiseRoutedEventInternal(UIElement.KeyDownEvent, keyArgs);
            if (keyArgs.Handled) return;

            if (key == Keys.F10 && modifiers == ModifierKeys.None)
            {
                if (TryResolveScopedMenuForKeyboard(out var menu) &&
                    menu.TryActivateMenuBarFromKeyboard(_inputState.FocusedElement))
                {
                    TrySynchronizeMenuFocusRestore(menu);
                    return;
                }
            }

            if ((modifiers & ModifierKeys.Alt) != 0 && key is >= Keys.A and <= Keys.Z)
            {
                var accessKey = (char)('A' + (int)(key - Keys.A));
                if (TryHandleMenuAccessKey(accessKey))
                {
                    return;
                }

                if (AccessKeyService.TryExecute(accessKey, _visualRoot, _inputState.FocusedElement))
                {
                    return;
                }
            }

            if (TryFindMenuInMenuMode(out var activeMenu) &&
                activeMenu.TryHandleKeyDownFromInput(key, modifiers))
            {
                TrySynchronizeMenuFocusRestore(activeMenu);
                return;
            }

            if ((key == Keys.Apps || (key == Keys.F10 && modifiers == ModifierKeys.Shift)) &&
                TryOpenContextMenuForElement(_inputState.FocusedElement))
            {
                return;
            }

            if (TryFindOpenContextMenu(out var openContextMenu) &&
                openContextMenu.TryHandleKeyDownFromInput(key, modifiers))
            {
                TrySynchronizeContextMenuFocusRestore(openContextMenu);
                return;
            }

            if (key == Keys.Escape &&
                modifiers == ModifierKeys.None &&
                TryDismissTopOverlayOnEscape())
            {
                return;
            }

            if (_inputState.FocusedElement is DataGrid focusedDataGrid &&
                focusedDataGrid.HandleKeyDownFromInput(key, modifiers))
            {
                return;
            }

            if (_inputState.FocusedElement is ITextInputControl focusedTextInput &&
                focusedTextInput.HandleKeyDownFromInput(key, modifiers))
            {
                return;
            }

            if (TryFindFocusedListBox(out var focusedListBox) &&
                focusedListBox.HandleKeyDownFromInput(key, modifiers))
            {
                return;
            }

            if (_inputState.FocusedElement is Button button && (key == Keys.Enter || key == Keys.Space))
            {
                button.InvokeFromInput();
                return;
            }

            if (_inputState.FocusedElement is Menu focusedMenu && focusedMenu.TryHandleKeyDownFromInput(key, modifiers))
            {
                TrySynchronizeMenuFocusRestore(focusedMenu);
                return;
            }

            _ = InputGestureService.Execute(key, modifiers, _inputState.FocusedElement, _visualRoot);
        }
        finally
        {
            _activeKeyboardMenuScope = previousScope;
            _hasActiveKeyboardMenuScope = hadActiveScope;
        }
    }

    private void DispatchKeyUp(Keys key, ModifierKeys modifiers)
    {
        var target = _inputState.FocusedElement ?? _visualRoot;
        var dispatchStart = Stopwatch.GetTimestamp(); _lastInputKeyEventCount++;
        _lastInputRoutedEventCount += 2; target.RaiseRoutedEventInternal(UIElement.PreviewKeyUpEvent, new KeyRoutedEventArgs(UIElement.PreviewKeyUpEvent, key, modifiers)); target.RaiseRoutedEventInternal(UIElement.KeyUpEvent, new KeyRoutedEventArgs(UIElement.KeyUpEvent, key, modifiers));
    }

    private bool TryFindFocusedListBox(out ListBox listBox)
    {
        for (var current = _inputState.FocusedElement; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is ListBox focusedListBox)
            {
                listBox = focusedListBox;
                return true;
            }
        }

        listBox = null!;
        return false;
    }

    private void DispatchTextInput(char character)
    {
        var focused = _inputState.FocusedElement;
        if (focused == null)
        {
            return;
        }

        var dispatchStart = Stopwatch.GetTimestamp(); _lastInputTextEventCount++;
        _lastInputRoutedEventCount += 2; focused.RaiseRoutedEventInternal(UIElement.PreviewTextInputEvent, new TextInputRoutedEventArgs(UIElement.PreviewTextInputEvent, character)); focused.RaiseRoutedEventInternal(UIElement.TextInputEvent, new TextInputRoutedEventArgs(UIElement.TextInputEvent, character));

        if (focused is DataGrid dataGrid)
        {
            _ = dataGrid.HandleTextInputFromInput(character);
        }
        else if (focused is ITextInputControl textInput)
        {
            _ = textInput.HandleTextInputFromInput(character);
        }
    }

    private OverlayDismissResult TryDismissOverlayOnOutsidePointerDown(Vector2 pointerPosition, UIElement? pointerTarget)
    {
        if (!TryGetTopOverlayCandidate(out var candidate) ||
            !candidate.CloseOnOutsidePointerDown)
        {
            return OverlayDismissResult.None;
        }

        if ((pointerTarget != null && IsElementDescendantOf(pointerTarget, candidate.Element)) ||
            candidate.Element.HitTest(pointerPosition))
        {
            return OverlayDismissResult.None;
        }

        return CloseOverlay(candidate.Element, consumePointerClick: true);
    }

    private bool TryDismissTopOverlayOnEscape()
    {
        if (!TryGetTopOverlayCandidate(out var candidate) ||
            !candidate.CloseOnEscape)
        {
            return false;
        }

        return CloseOverlay(candidate.Element, consumePointerClick: false).Dismissed;
    }

    private bool TryGetTopOverlayCandidate(out OverlayCandidate candidate)
    {
        if (_cachedTopOverlayCandidateHasValue &&
            _cachedTopOverlayCandidateVersion == _overlayCandidateVersion)
        {
            candidate = _cachedTopOverlayCandidate;
            return _hasCachedTopOverlayCandidate;
        }

        var hasCandidate = false;
        var bestDepth = int.MinValue;
        var bestZIndex = int.MinValue;
        var bestOrder = int.MinValue;
        var currentCandidate = default(OverlayCandidate);
        EnsureVisualIndexCurrent();
        for (var i = _openOverlayVisuals.Count - 1; i >= 0; i--)
        {
            var overlay = _openOverlayVisuals[i];
            if (!IsOverlayCurrentlyOpen(overlay) || !IsElementConnectedToVisualRoot(overlay))
            {
                UnregisterOpenOverlay(overlay);
                continue;
            }

            _lastOverlayRegistryScanCount++;
            if (!_visualIndex.TryGetNode(overlay, out var node))
            {
                continue;
            }

            var zIndex = Panel.GetZIndex(overlay);
            var isOverlay = false;
            var closeOnOutsidePointerDown = false;
            var closeOnEscape = false;
            switch (overlay)
            {
                case Popup popup when popup.IsOpen:
                    isOverlay = true;
                    closeOnOutsidePointerDown = popup.DismissOnOutsideClick;
                    closeOnEscape = popup.CanClose;
                    break;
                case ContextMenu contextMenu when contextMenu.IsOpen:
                    isOverlay = true;
                    closeOnOutsidePointerDown = !contextMenu.StaysOpen;
                    closeOnEscape = true;
                    break;
            }

            if (!isOverlay)
            {
                continue;
            }

            var overlayCandidate = new OverlayCandidate(overlay, closeOnOutsidePointerDown, closeOnEscape);
            if (IsBetterOverlayCandidate(
                    node.Depth,
                    zIndex,
                    node.PreorderIndex,
                    hasCandidate,
                    bestDepth,
                    bestZIndex,
                    bestOrder))
            {
                hasCandidate = true;
                bestDepth = node.Depth;
                bestZIndex = zIndex;
                bestOrder = node.PreorderIndex;
                currentCandidate = overlayCandidate;
            }
        }

        if (hasCandidate)
        {
            _lastOverlayRegistryHitCount++;
        }

        _cachedTopOverlayCandidateVersion = _overlayCandidateVersion;
        _cachedTopOverlayCandidate = currentCandidate;
        _cachedTopOverlayCandidateHasValue = true;
        _hasCachedTopOverlayCandidate = hasCandidate;
        candidate = currentCandidate;
        return hasCandidate;
    }

    private void InvalidateOverlayCandidateCache()
    {
        _overlayCandidateVersion++;
        _cachedTopOverlayCandidateHasValue = false;
        _hasCachedTopOverlayCandidate = false;
        _cachedTopOverlayCandidate = default;
        _cachedTopOverlayCandidateVersion = -1;
    }

    internal void NotifyOverlayVisualTreeMutation()
    {
        InvalidateOverlayInteractionCaches(clearOverlayOwnedHover: true);
    }

    private void InvalidateOverlayInteractionCaches(bool clearOverlayOwnedHover = false)
    {
        InvalidateOverlayCandidateCache();
        RefreshPointerTargetsAfterLayoutMutation();
        if (clearOverlayOwnedHover)
        {
            ClearHoverStateIfOverlayOwned();
        }
    }

    private void ClearHoverStateIfOverlayOwned()
    {
        var hovered = _inputState.HoveredElement;
        if (!IsOverlayOwnedElement(hovered))
        {
            return;
        }

        UpdateHover(null);
    }

    private static bool IsOverlayOwnedElement(UIElement? element)
    {
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is Popup or ContextMenu)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsElementDescendantOf(UIElement element, UIElement ancestor)
    {
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private OverlayDismissResult CloseOverlay(UIElement overlay, bool consumePointerClick)
    {
        switch (overlay)
        {
            case Popup popup:
                popup.Close();
                TrySynchronizePopupFocusRestore(popup);
                break;
            case ContextMenu contextMenu:
                contextMenu.Close();
                TrySynchronizeContextMenuFocusRestore(contextMenu);
                break;
            default:
                return OverlayDismissResult.None;
        }

        InvalidateOverlayInteractionCaches(clearOverlayOwnedHover: true);

        return new OverlayDismissResult(Dismissed: true, Consumed: consumePointerClick);
    }

    private static bool IsOverlayCurrentlyOpen(UIElement overlay)
    {
        return overlay switch
        {
            Popup popup => popup.IsOpen,
            ContextMenu contextMenu => contextMenu.IsOpen,
            _ => false
        };
    }

    private static bool IsBetterOverlayCandidate(
        int depth,
        int zIndex,
        int order,
        bool hasCandidate,
        int bestDepth,
        int bestZIndex,
        int bestOrder)
    {
        if (!hasCandidate)
        {
            return true;
        }

        if (zIndex != bestZIndex)
        {
            return zIndex > bestZIndex;
        }

        if (depth != bestDepth)
        {
            return depth > bestDepth;
        }

        return order > bestOrder;
    }

    private readonly record struct OverlayCandidate(
        UIElement Element,
        bool CloseOnOutsidePointerDown,
        bool CloseOnEscape);

    private readonly record struct OverlayDismissResult(
        bool Dismissed,
        bool Consumed)
    {
        internal static OverlayDismissResult None => new(Dismissed: false, Consumed: false);
    }

    private void SetFocus(UIElement? element)
    {
        Log.Debug("[UiRootInputPipeline] SetFocus element={ElementType}", element?.GetType().Name ?? "null");
        if (ReferenceEquals(_inputState.FocusedElement, element))
        {
            Log.Debug("[UiRootInputPipeline] SetFocus same element, no change");
            return;
        }

        var old = _inputState.FocusedElement;
        _inputState.FocusedElement = element;
        InvalidateKeyboardMenuScopeCache();
        InvalidateActiveUpdateParticipants();
        FocusManager.SetFocus(element);
        Automation.NotifyFocusChanged(old, element);

        if (old is DataGrid oldDataGrid)
        {
            oldDataGrid.SetFocusedFromInput(false);
            old.RaiseRoutedEventInternal(UIElement.LostFocusEvent, new FocusChangedRoutedEventArgs(UIElement.LostFocusEvent, old, element));
            _lastInputRoutedEventCount++;
        }
        else if (old is ITextInputControl oldTextInput)
        {
            oldTextInput.SetFocusedFromInput(false);
            old.RaiseRoutedEventInternal(UIElement.LostFocusEvent, new FocusChangedRoutedEventArgs(UIElement.LostFocusEvent, old, element));
            _lastInputRoutedEventCount++;
        }

        if (element is DataGrid newDataGrid)
        {
            newDataGrid.SetFocusedFromInput(true);
            element.RaiseRoutedEventInternal(UIElement.GotFocusEvent, new FocusChangedRoutedEventArgs(UIElement.GotFocusEvent, old, element));
            _lastInputRoutedEventCount++;
        }
        else if (element is ITextInputControl newTextInput)
        {
            newTextInput.SetFocusedFromInput(true);
            element.RaiseRoutedEventInternal(UIElement.GotFocusEvent, new FocusChangedRoutedEventArgs(UIElement.GotFocusEvent, old, element));
            _lastInputRoutedEventCount++;
        }
    }

    private void CapturePointer(UIElement? element)
    {
        Log.Debug("[UiRootInputPipeline] CapturePointer element={ElementType}", element?.GetType().Name ?? "null");
        _inputState.CapturedPointerElement = element;
        FocusManager.CapturePointer(element);
    }

    private void ReleasePointer(UIElement? element)
    {
        Log.Debug("[UiRootInputPipeline] ReleasePointer element={ElementType}", element?.GetType().Name ?? "null");
        if (!ReferenceEquals(_inputState.CapturedPointerElement, element))
        {
            Log.Debug("[UiRootInputPipeline] ReleasePointer not captured element, early exit");
            return;
        }

        _inputState.CapturedPointerElement = null;
        FocusManager.ReleasePointer(element);
    }

    private bool TryHandleMenuAccessKey(char accessKey)
    {
        var menus = EnumerateMenusForKeyboardScope();
        for (var i = 0; i < menus.Count; i++)
        {
            var menu = menus[i];
            if (!menu.TryHandleAccessKeyFromInput(accessKey, _inputState.FocusedElement))
            {
                continue;
            }

            TrySynchronizeMenuFocusRestore(menu);
            return true;
        }

        return false;
    }

    private bool TryFindMenuInMenuMode(out Menu menu)
    {
        var menus = EnumerateMenusForKeyboardScope();
        for (var i = 0; i < menus.Count; i++)
        {
            var candidate = menus[i];
            if (!candidate.IsMenuMode)
            {
                continue;
            }

            menu = candidate;
            return true;
        }

        menu = null!;
        return false;
    }

    private bool TryResolveScopedMenuForKeyboard(out Menu menu)
    {
        var menus = EnumerateMenusForKeyboardScope();
        if (menus.Count > 0)
        {
            menu = menus[0];
            return true;
        }

        menu = null!;
        return false;
    }

    private IReadOnlyList<Menu> EnumerateMenusForKeyboardScope()
    {
        if (_hasActiveKeyboardMenuScope)
        {
            return _activeKeyboardMenuScope.Menus;
        }

        return BuildKeyboardMenuScope().Menus;
    }

    private KeyboardMenuScope BuildKeyboardMenuScope()
    {
        EnsureVisualIndexCurrent();
        if (_hasCachedKeyboardMenuScope &&
            _cachedKeyboardMenuScopeVisualIndexVersion == _visualIndex.Version &&
            ReferenceEquals(_cachedKeyboardMenuScopeFocusedElement, _inputState.FocusedElement))
        {
            return _cachedKeyboardMenuScope;
        }

        _lastMenuScopeBuildCount++;
        var allMenus = _visualIndex.Menus;
        if (allMenus.Count == 0)
        {
            var emptyScope = new KeyboardMenuScope(Array.Empty<Menu>());
            _cachedKeyboardMenuScope = emptyScope;
            _hasCachedKeyboardMenuScope = true;
            _cachedKeyboardMenuScopeVisualIndexVersion = _visualIndex.Version;
            _cachedKeyboardMenuScopeFocusedElement = _inputState.FocusedElement;
            return emptyScope;
        }

        var prioritized = new List<Menu>(allMenus.Count);
        if (TryFindAnyMenuInMenuMode(allMenus, out var activeMenuMode))
        {
            AddUniqueMenu(prioritized, activeMenuMode);
        }

        if (TryFindAncestorMenuOfFocusedElement(out var focusedAncestorMenu))
        {
            AddUniqueMenu(prioritized, focusedAncestorMenu);
        }

        if (TryFindHighestZVisibleMenu(allMenus, out var highestZMenu))
        {
            AddUniqueMenu(prioritized, highestZMenu);
        }

        for (var i = 0; i < allMenus.Count; i++)
        {
            AddUniqueMenu(prioritized, allMenus[i]);
        }

        var scope = new KeyboardMenuScope(prioritized);
        _cachedKeyboardMenuScope = scope;
        _hasCachedKeyboardMenuScope = true;
        _cachedKeyboardMenuScopeVisualIndexVersion = _visualIndex.Version;
        _cachedKeyboardMenuScopeFocusedElement = _inputState.FocusedElement;
        return scope;
    }

    private bool TryFindAnyMenuInMenuMode(IReadOnlyList<Menu> menus, out Menu menu)
    {
        menu = null!;
        var found = false;
        var bestZIndex = int.MinValue;
        for (var i = 0; i < menus.Count; i++)
        {
            var candidate = menus[i];
            if (!candidate.IsMenuMode)
            {
                continue;
            }

            var candidateZ = Panel.GetZIndex(candidate);
            if (!found || candidateZ > bestZIndex)
            {
                menu = candidate;
                bestZIndex = candidateZ;
                found = true;
            }
        }

        return found;
    }

    private bool TryFindAncestorMenuOfFocusedElement(out Menu menu)
    {
        for (var current = _inputState.FocusedElement; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is Menu focusedMenu)
            {
                menu = focusedMenu;
                return true;
            }
        }

        menu = null!;
        return false;
    }

    private static bool TryFindHighestZVisibleMenu(IReadOnlyList<Menu> menus, out Menu menu)
    {
        menu = null!;
        var found = false;
        var bestZIndex = int.MinValue;
        for (var i = 0; i < menus.Count; i++)
        {
            var candidate = menus[i];
            if (!candidate.IsVisible)
            {
                continue;
            }

            var candidateZIndex = Panel.GetZIndex(candidate);
            if (!found || candidateZIndex > bestZIndex)
            {
                menu = candidate;
                bestZIndex = candidateZIndex;
                found = true;
            }
        }

        return found;
    }

    private static void AddUniqueMenu(List<Menu> menus, Menu menu)
    {
        for (var i = 0; i < menus.Count; i++)
        {
            if (ReferenceEquals(menus[i], menu))
            {
                return;
            }
        }

        menus.Add(menu);
    }

    private void TrySynchronizeMenuFocusRestore(Menu menu)
    {
        _ = menu.TryConsumePendingFocusRestore(out var focusTarget);
        TryRestoreFocusIfConnected(focusTarget);
    }

    private void TrySynchronizeContextMenuFocusRestore(ContextMenu contextMenu)
    {
        _ = contextMenu.TryConsumePendingFocusRestore(out var focusTarget);
        TryRestoreFocusIfConnected(focusTarget);
    }

    private void TrySynchronizePopupFocusRestore(Popup popup)
    {
        _ = popup.TryConsumePendingFocusRestore(out var focusTarget);
        TryRestoreFocusIfConnected(focusTarget);
    }

    private void TryRestoreFocusIfConnected(UIElement? focusTarget)
    {
        if (focusTarget != null &&
            IsElementDescendantOf(focusTarget, _visualRoot))
        {
            SetFocus(focusTarget);
        }
    }

    private bool TryOpenContextMenuFromPointer(UIElement? target, Vector2 pointerPosition)
    {
        if (target == null)
        {
            return false;
        }

        var contextMenu = FindContextMenuForElement(target);
        if (contextMenu == null)
        {
            return false;
        }

        var host = FindHostPanelForElement(target);
        if (host == null)
        {
            return false;
        }

        CloseAllOpenContextMenus();
        contextMenu.OpenAtPointer(host, pointerPosition, target);
        _lastKnownOpenContextMenu = contextMenu;
        InvalidateOverlayInteractionCaches();
        if (contextMenu.TryHitTestMenuItem(pointerPosition, out var hoveredItem))
        {
            contextMenu.HandlePointerMoveFromInput(hoveredItem);
        }

        return true;
    }

    private bool TryOpenContextMenuForElement(UIElement? target)
    {
        if (target == null)
        {
            return false;
        }

        var contextMenu = FindContextMenuForElement(target);
        if (contextMenu == null)
        {
            return false;
        }

        var host = FindHostPanelForElement(target);
        if (host == null)
        {
            return false;
        }

        var slot = target.LayoutSlot;
        CloseAllOpenContextMenus();
        contextMenu.OpenAt(host, slot.X, slot.Y + slot.Height, target);
        _lastKnownOpenContextMenu = contextMenu;
        InvalidateOverlayInteractionCaches();
        return true;
    }

    private ContextMenuOpenPerfSnapshot CaptureContextMenuOpenPerfSnapshot(ContextMenu menu)
    {
        return new ContextMenuOpenPerfSnapshot(
            MenuMeasureInvalidationCount: menu.MeasureInvalidationCount,
            MenuArrangeInvalidationCount: menu.ArrangeInvalidationCount,
            MenuRenderInvalidationCount: menu.RenderInvalidationCount,
            RootMeasureInvalidationCount: _visualRoot.MeasureInvalidationCount,
            RootArrangeInvalidationCount: _visualRoot.ArrangeInvalidationCount,
            RootRenderInvalidationCount: _visualRoot.RenderInvalidationCount);
    }

    private bool TryFindOpenContextMenu(out ContextMenu contextMenu)
    {
        var cachedMenuStart = Stopwatch.GetTimestamp();
        if (_lastKnownOpenContextMenu is { IsOpen: true } knownOpenContextMenu)
        {
            _lastInputPointerResolveContextMenuCachedMenuMs += Stopwatch.GetElapsedTime(cachedMenuStart).TotalMilliseconds;
            contextMenu = knownOpenContextMenu;
            return true;
        }

        _lastInputPointerResolveContextMenuCachedMenuMs += Stopwatch.GetElapsedTime(cachedMenuStart).TotalMilliseconds;
        if (_lastKnownOpenContextMenu is not null)
        {
            _lastKnownOpenContextMenu = null;
        }

        var overlayCandidateStart = Stopwatch.GetTimestamp();
        EnsureVisualIndexCurrent();
        var found = false;
        var bestDepth = int.MinValue;
        var bestZIndex = int.MinValue;
        var bestOrder = int.MinValue;
        ContextMenu? bestMenu = null;
        for (var i = _openContextMenus.Count - 1; i >= 0; i--)
        {
            var candidateMenu = _openContextMenus[i];
            if (!candidateMenu.IsOpen || !IsElementConnectedToVisualRoot(candidateMenu))
            {
                UnregisterOpenOverlay(candidateMenu);
                continue;
            }

            _lastOverlayRegistryScanCount++;
            if (!_visualIndex.TryGetNode(candidateMenu, out var node))
            {
                continue;
            }

            var zIndex = Panel.GetZIndex(candidateMenu);
            if (!found || IsBetterOverlayCandidate(node.Depth, zIndex, node.PreorderIndex, found, bestDepth, bestZIndex, bestOrder))
            {
                found = true;
                bestDepth = node.Depth;
                bestZIndex = zIndex;
                bestOrder = node.PreorderIndex;
                bestMenu = candidateMenu;
            }
        }

        if (bestMenu != null)
        {
            _lastOverlayRegistryHitCount++;
            _lastInputPointerResolveContextMenuOverlayCandidateMs += Stopwatch.GetElapsedTime(overlayCandidateStart).TotalMilliseconds;
            _lastKnownOpenContextMenu = bestMenu;
            contextMenu = bestMenu;
            return true;
        }

        _lastInputPointerResolveContextMenuOverlayCandidateMs += Stopwatch.GetElapsedTime(overlayCandidateStart).TotalMilliseconds;
        contextMenu = null!;
        return false;
    }

    private void CloseAllOpenContextMenus()
    {
        for (var i = _openContextMenus.Count - 1; i >= 0; i--)
        {
            if (_openContextMenus[i].IsOpen)
            {
                _openContextMenus[i].Close();
            }
        }

        _lastKnownOpenContextMenu = null;
        InvalidateOverlayInteractionCaches(clearOverlayOwnedHover: true);
    }

    private static ContextMenu? FindContextMenuForElement(UIElement start)
    {
        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ContextMenu.GetContextMenu(current) is { } menu)
            {
                return menu;
            }
        }

        return null;
    }

    private static Panel? FindHostPanelForElement(UIElement start)
    {
        Panel? selected = null;
        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is Panel panel)
            {
                selected = panel;
            }
        }

        return selected;
    }

    private bool TryResolveContextMenuMenuItemTarget(Vector2 pointerPosition, UIElement? target, out MenuItem menuItem)
    {
        if (target is ContextMenu contextMenu &&
            contextMenu.IsOpen)
        {
            if (contextMenu.TryHitTestMenuItem(pointerPosition, out menuItem, out _))
            {
                return true;
            }
        }

        if (target is MenuItem targetMenuItem &&
            targetMenuItem.OwnerContextMenu is { IsOpen: true } ownerContextMenu)
        {
            if (ownerContextMenu.TryHitTestMenuItem(pointerPosition, out menuItem, out _))
            {
                return true;
            }
        }

        if (_lastKnownOpenContextMenu is { IsOpen: true } knownOpenContextMenu)
        {
            if (knownOpenContextMenu.TryHitTestMenuItem(pointerPosition, out menuItem, out _))
            {
                return true;
            }
        }
        else
        {
            _lastKnownOpenContextMenu = null;
        }

        var hasOpenContextMenu = TryFindOpenContextMenu(out var openContextMenu);
        if (hasOpenContextMenu)
        {
            if (openContextMenu.TryHitTestMenuItem(pointerPosition, out menuItem, out _))
            {
                return true;
            }
        }

        menuItem = null!;
        return false;
    }

    private static ModifierKeys GetModifiers(KeyboardState keyboard)
    {
        var modifiers = ModifierKeys.None;
        if (keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift))
        {
            modifiers |= ModifierKeys.Shift;
        }

        if (keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl))
        {
            modifiers |= ModifierKeys.Control;
        }

        if (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt))
        {
            modifiers |= ModifierKeys.Alt;
        }

        return modifiers;
    }

    private static bool TryHandleTextInputWheel(UIElement? element, int delta)
    {
        return element switch
        {
            ITextInputControl textInput => textInput.HandleMouseWheelFromInput(delta),
            _ => false
        };
    }

    private ReadOnlySpan<UIElement> GetInputAncestorChain(UIElement start)
    {
        if (_inputAncestorCache.TryGetValue(start, out var cachedChain) &&
            cachedChain.Version == _inputCacheVersion)
        {
            return cachedChain.Chain;
        }

        _inputAncestorBuilder.Clear();
        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            _inputAncestorBuilder.Add(current);
        }

        var chain = _inputAncestorBuilder.ToArray();
        _inputAncestorCache[start] = new CachedInputAncestorChain(_inputCacheVersion, chain);
        return chain;
    }

    private bool TryFindWheelTextInputAncestor(UIElement start, out UIElement? textInput)
    {
        foreach (var current in GetInputAncestorChain(start))
        {
            if (current is ITextInputControl)
            {
                textInput = current;
                return true;
            }
        }

        textInput = null;
        return false;
    }

    private bool TryFindAncestor<TElement>(UIElement start, out TElement? result)
        where TElement : UIElement
    {
        foreach (var current in GetInputAncestorChain(start))
        {
            if (current is TElement typed)
            {
                result = typed;
                return true;
            }
        }

        result = null;
        return false;
    }

    private static TElement? FindFirstVisualOfType<TElement>(UIElement root)
        where TElement : UIElement
    {
        if (root is TElement match)
        {
            return match;
        }

        foreach (var child in root.GetVisualChildren())
        {
            var found = FindFirstVisualOfType<TElement>(child);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private static void CollectVisualsOfType<TElement>(UIElement root, List<TElement> results)
        where TElement : UIElement
    {
        if (root is TElement typed)
        {
            results.Add(typed);
        }

        foreach (var child in root.GetVisualChildren())
        {
            CollectVisualsOfType(child, results);
        }
    }

    private readonly record struct KeyboardMenuScope(IReadOnlyList<Menu> Menus);

}
