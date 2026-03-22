using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class UiRootVisualIndex
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UiRootVisualIndex>();

    private readonly Dictionary<UIElement, UiIndexedVisualNode> _nodesByVisual = new();
    private readonly List<UiIndexedVisualNode> _nodes = new();
    private readonly List<UIElement> _topLevelVisuals = new();
    private readonly List<UIElement> _overlayVisuals = new();
    private readonly List<Menu> _menus = new();
    private readonly List<ContextMenu> _contextMenus = new();
    private readonly List<UIElement> _wheelCapableVisuals = new();
    private readonly List<UiIndexedUpdateParticipant> _updateParticipants = new();
    private UIElement? _root;

    public bool IsDirty { get; private set; } = true;

    public int Version { get; private set; }

    public IReadOnlyList<UiIndexedVisualNode> Nodes => _nodes;

    public IReadOnlyList<UIElement> TopLevelVisuals => _topLevelVisuals;

    public IReadOnlyList<UIElement> OverlayVisuals => _overlayVisuals;

    public IReadOnlyList<Menu> Menus => _menus;

    public IReadOnlyList<ContextMenu> ContextMenus => _contextMenus;

    public IReadOnlyList<UIElement> WheelCapableVisuals => _wheelCapableVisuals;

    public IReadOnlyList<UiIndexedUpdateParticipant> UpdateParticipants => _updateParticipants;

    public void MarkDirty()
    {
        Log.Debug("[UiRootVisualIndex] MarkDirty called, setting IsDirty=true");
        IsDirty = true;
    }

    public void EnsureCurrent(UIElement root)
    {
        Log.Debug("[UiRootVisualIndex] EnsureCurrent called with root={Root}, IsDirty={IsDirty}, _root={CachedRoot}", root, IsDirty, _root);
        if (!IsDirty && ReferenceEquals(_root, root))
        {
            Log.Debug("[UiRootVisualIndex] EnsureCurrent early return - not dirty and root unchanged");
            return;
        }

        Rebuild(root);
    }

    public bool TryGetNode(UIElement visual, out UiIndexedVisualNode node)
    {
        Log.Debug("[UiRootVisualIndex] TryGetNode called for visual={Visual}", visual);
        var result = _nodesByVisual.TryGetValue(visual, out node);
        Log.Debug("[UiRootVisualIndex] TryGetNode result={Found} for visual={Visual}", result, visual);
        return result;
    }

    private void Rebuild(UIElement root)
    {
        Log.Information("[UiRootVisualIndex] Rebuild started for root={Root}", root);
        _root = root;
        Log.Debug("[UiRootVisualIndex] Clearing all collections, nodeCount={NodeCount}", _nodes.Count);
        _nodesByVisual.Clear();
        _nodes.Clear();
        _topLevelVisuals.Clear();
        _overlayVisuals.Clear();
        _menus.Clear();
        _contextMenus.Clear();
        _wheelCapableVisuals.Clear();
        _updateParticipants.Clear();

        var finalIndex = BuildSubtree(root, parent: null, topLevelRootChild: null, depth: 0, preorderIndex: 0);
        Log.Debug("[UiRootVisualIndex] BuildSubtree completed with finalIndex={FinalIndex}", finalIndex);

        Version++;
        IsDirty = false;
        Log.Information("[UiRootVisualIndex] Rebuild completed, Version={Version}, nodeCount={NodeCount}", Version, _nodes.Count);
    }

    private int BuildSubtree(
        UIElement visual,
        UIElement? parent,
        UIElement? topLevelRootChild,
        int depth,
        int preorderIndex)
    {
        Log.Debug("[UiRootVisualIndex] BuildSubtree entered: visual={Visual}, parent={Parent}, depth={Depth}, preorderIndex={PreorderIndex}", visual, parent, depth, preorderIndex);
        var node = new UiIndexedVisualNode(
            visual,
            parent,
            topLevelRootChild,
            preorderIndex,
            preorderIndex + 1,
            depth);
        _nodesByVisual[visual] = node;
        _nodes.Add(node);
        Log.Debug("[UiRootVisualIndex] BuildSubtree: added node for visual={Visual}, totalNodes={TotalNodes}", visual, _nodes.Count);
        if (depth == 1)
        {
            Log.Debug("[UiRootVisualIndex] BuildSubtree: depth==1, adding visual={Visual} to TopLevelVisuals", visual);
            _topLevelVisuals.Add(visual);
            topLevelRootChild = visual;
        }

        Classify(node);

        var nextIndex = preorderIndex + 1;
        var childCount = 0;
        foreach (var child in visual.GetVisualChildren())
        {
            childCount++;
            nextIndex = BuildSubtree(child, visual, topLevelRootChild, depth + 1, nextIndex);
        }
        Log.Debug("[UiRootVisualIndex] BuildSubtree: processed {ChildCount} children for visual={Visual}", childCount, visual);

        var finalized = node with { SubtreeEndIndexExclusive = nextIndex };
        _nodesByVisual[visual] = finalized;
        _nodes[finalized.PreorderIndex] = finalized;
        Log.Debug("[UiRootVisualIndex] BuildSubtree exiting: visual={Visual}, nextIndex={NextIndex}", visual, nextIndex);
        return nextIndex;
    }

    private void Classify(UiIndexedVisualNode node)
    {
        Log.Debug("[UiRootVisualIndex] Classify called for visual={Visual}", node.Visual);
        switch (node.Visual)
        {
            case Popup:
                Log.Debug("[UiRootVisualIndex] Classify: visual={Visual} classified as Popup, adding to OverlayVisuals", node.Visual);
                _overlayVisuals.Add(node.Visual);
                break;
            case ContextMenu contextMenu:
                Log.Debug("[UiRootVisualIndex] Classify: visual={Visual} classified as ContextMenu, adding to OverlayVisuals and ContextMenus", node.Visual);
                _overlayVisuals.Add(node.Visual);
                _contextMenus.Add(contextMenu);
                break;
            default:
                Log.Debug("[UiRootVisualIndex] Classify: visual={Visual} no overlay classification", node.Visual);
                break;
        }

        if (node.Visual is Menu menu)
        {
            Log.Debug("[UiRootVisualIndex] Classify: visual={Visual} classified as Menu, adding to Menus", node.Visual);
            _menus.Add(menu);
        }

        if (node.Visual is ITextInputControl or ScrollViewer)
        {
            Log.Debug("[UiRootVisualIndex] Classify: visual={Visual} is ITextInputControl or ScrollViewer, adding to WheelCapableVisuals", node.Visual);
            _wheelCapableVisuals.Add(node.Visual);
        }

        if (node.Visual is IUiRootUpdateParticipant participant)
        {
            Log.Debug("[UiRootVisualIndex] Classify: visual={Visual} implements IUiRootUpdateParticipant, adding to UpdateParticipants", node.Visual);
            _updateParticipants.Add(new UiIndexedUpdateParticipant(node.Visual, participant));
        }
    }
}

internal readonly record struct UiIndexedVisualNode(
    UIElement Visual,
    UIElement? Parent,
    UIElement? TopLevelRootChild,
    int PreorderIndex,
    int SubtreeEndIndexExclusive,
    int Depth);

internal readonly record struct UiIndexedUpdateParticipant(
    UIElement Visual,
    IUiRootUpdateParticipant Participant);
