using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class TextElement : DependencyObject
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TextElement>();

    private TextElement? _parent;

    public static readonly DependencyProperty StyleProperty =
        DependencyProperty.Register(
            nameof(Style),
            typeof(Style),
            typeof(TextElement),
            new FrameworkPropertyMetadata(null));

    public TextElement? Parent => _parent;

    public Style? Style
    {
        get => GetValue<Style>(StyleProperty);
        set => SetValue(StyleProperty, value);
    }

    public event EventHandler? Changed;

    internal void SetParent(TextElement? parent)
    {
        Log.Debug("[TextElement] SetParent called with parent={Parent}", parent?.GetType().Name);
        _parent = parent;
    }

    protected void RaiseChanged()
    {
        Log.Debug("[TextElement] RaiseChanged called");
        Changed?.Invoke(this, EventArgs.Empty);
        if (_parent != null)
        {
            Log.Debug("[TextElement] RaiseChanged propagating to parent");
            _parent.RaiseChanged();
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[TextElement] OnDependencyPropertyChanged called for property={PropertyName}, oldValue={OldValue}, newValue={NewValue}",
            args.Property?.Name, args.OldValue?.GetType().Name, args.NewValue?.GetType().Name);
        base.OnDependencyPropertyChanged(args);
        if (args.Property != StyleProperty)
        {
            Log.Debug("[TextElement] OnDependencyPropertyChanged early return - property is not StyleProperty");
            return;
        }

        if (args.OldValue is Style oldStyle)
        {
            Log.Debug("[TextElement] OnDependencyPropertyChanged detaching oldStyle");
            oldStyle.Detach(this);
        }
        else
        {
            Log.Debug("[TextElement] OnDependencyPropertyChanged oldValue is not a Style");
        }

        if (args.NewValue is Style newStyle)
        {
            Log.Debug("[TextElement] OnDependencyPropertyChanged applying newStyle");
            newStyle.Apply(this);
        }
        else
        {
            Log.Debug("[TextElement] OnDependencyPropertyChanged newValue is not a Style");
        }
    }
}

public abstract class Inline : TextElement;

public abstract class Block : TextElement;

public sealed class FlowDocument : TextElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<FlowDocument>();

    public FlowDocument()
    {
        Log.Debug("[FlowDocument] Constructor called");
        Blocks = new TextElementCollection<FlowDocument, Block>(this, RaiseChanged);
        Log.Information("[FlowDocument] FlowDocument created with Blocks collection");
    }

    public TextElementCollection<FlowDocument, Block> Blocks { get; }
}

public sealed class Section : Block
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Section>();

    public Section()
    {
        Log.Debug("[Section] Constructor called");
        Blocks = new TextElementCollection<Section, Block>(this, RaiseChanged);
        Log.Information("[Section] Section created with Blocks collection");
    }

    public TextElementCollection<Section, Block> Blocks { get; }
}

public sealed class Paragraph : Block
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Paragraph>();

    public Paragraph()
    {
        Log.Debug("[Paragraph] Constructor called");
        Inlines = new TextElementCollection<Paragraph, Inline>(this, RaiseChanged);
        Log.Information("[Paragraph] Paragraph created with Inlines collection");
    }

    public TextElementCollection<Paragraph, Inline> Inlines { get; }
}

public sealed class Run : Inline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Run>();

    private string _text = string.Empty;
    private Color? _foreground;

    public Run()
    {
        Log.Debug("[Run] Constructor called");
    }

    public Run(string? text)
    {
        Log.Debug("[Run] Constructor called with text={Text}", text ?? "(null)");
        _text = text ?? string.Empty;
        Log.Information("[Run] Run created with text={Text}", _text);
    }

    public string Text
    {
        get => _text;
        set
        {
            var next = value ?? string.Empty;
            Log.Debug("[Run] Text setter called with value={Value}, current={Current}", next, _text);
            if (string.Equals(_text, next, StringComparison.Ordinal))
            {
                Log.Debug("[Run] Text setter early return - value unchanged");
                return;
            }

            _text = next;
            Log.Information("[Run] Text changed to={Text}", _text);
            RaiseChanged();
        }
    }

    public Color? Foreground
    {
        get => _foreground;
        set
        {
            Log.Debug("[Run] Foreground setter called with value={Value}, current={Current}", value, _foreground);
            if (_foreground.Equals(value))
            {
                Log.Debug("[Run] Foreground setter early return - value unchanged");
                return;
            }

            _foreground = value;
            Log.Information("[Run] Foreground changed");
            RaiseChanged();
        }
    }
}

public class Span : Inline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Span>();

    public Span()
    {
        Log.Debug("[Span] Constructor called");
        Inlines = new TextElementCollection<Span, Inline>(this, RaiseChanged);
        Log.Information("[Span] Span created with Inlines collection");
    }

    public TextElementCollection<Span, Inline> Inlines { get; }
}

public sealed class Bold : Span;

public sealed class Italic : Span;

public sealed class Underline : Span;

public sealed class Hyperlink : Span, ICommandSource
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Hyperlink>();

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            "Foreground",
            typeof(Color),
            typeof(Hyperlink),
            new FrameworkPropertyMetadata(Color.White));

    public static readonly DependencyProperty TextDecorationsProperty =
        DependencyProperty.Register(
            "TextDecorations",
            typeof(string),
            typeof(Hyperlink),
            new FrameworkPropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            "IsMouseOver",
            typeof(bool),
            typeof(Hyperlink),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(
            nameof(Command),
            typeof(System.Windows.Input.ICommand),
            typeof(Hyperlink),
            new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty CommandParameterProperty =
        DependencyProperty.Register(
            nameof(CommandParameter),
            typeof(object),
            typeof(Hyperlink),
            new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty CommandTargetProperty =
        DependencyProperty.Register(
            nameof(CommandTarget),
            typeof(UIElement),
            typeof(Hyperlink),
            new FrameworkPropertyMetadata(null));

    public Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set
        {
            Log.Debug("[Hyperlink] Foreground setter called with value={Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public string TextDecorations
    {
        get => GetValue<string>(TextDecorationsProperty) ?? string.Empty;
        set
        {
            Log.Debug("[Hyperlink] TextDecorations setter called with value={TextDecorations}", value);
            SetValue(TextDecorationsProperty, value);
        }
    }

    public bool IsMouseOver
    {
        get => GetValue<bool>(IsMouseOverProperty);
        set
        {
            Log.Debug("[Hyperlink] IsMouseOver setter called with value={IsMouseOver}", value);
            SetValue(IsMouseOverProperty, value);
        }
    }

    public System.Windows.Input.ICommand? Command
    {
        get => GetValue<System.Windows.Input.ICommand>(CommandProperty);
        set
        {
            Log.Debug("[Hyperlink] Command setter called");
            SetValue(CommandProperty, value);
        }
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set
        {
            Log.Debug("[Hyperlink] CommandParameter setter called");
            SetValue(CommandParameterProperty, value);
        }
    }

    public UIElement? CommandTarget
    {
        get => GetValue<UIElement>(CommandTargetProperty);
        set
        {
            Log.Debug("[Hyperlink] CommandTarget setter called");
            SetValue(CommandTargetProperty, value);
        }
    }

    public string? NavigateUri { get; set; }
}

public sealed class LineBreak : Inline;

public sealed class InlineUIContainer : Inline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<InlineUIContainer>();

    public InlineUIContainer()
    {
        Log.Debug("[InlineUIContainer] Constructor called");
    }

    public UIElement? Child { get; set; }
}

public sealed class BlockUIContainer : Block
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BlockUIContainer>();

    public BlockUIContainer()
    {
        Log.Debug("[BlockUIContainer] Constructor called");
    }

    public UIElement? Child { get; set; }
}

public sealed class List : Block
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<List>();

    public List()
    {
        Log.Debug("[List] Constructor called");
        Items = new TextElementCollection<List, ListItem>(this, RaiseChanged);
        Log.Information("[List] List created with Items collection");
    }

    public TextElementCollection<List, ListItem> Items { get; }

    public bool IsOrdered { get; set; }
}

public sealed class ListItem : TextElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ListItem>();

    public ListItem()
    {
        Log.Debug("[ListItem] Constructor called");
        Blocks = new TextElementCollection<ListItem, Block>(this, RaiseChanged);
        Log.Information("[ListItem] ListItem created with Blocks collection");
    }

    public TextElementCollection<ListItem, Block> Blocks { get; }
}

public sealed class Table : Block
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Table>();

    public Table()
    {
        Log.Debug("[Table] Constructor called");
        RowGroups = new TextElementCollection<Table, TableRowGroup>(this, RaiseChanged);
        Log.Information("[Table] Table created with RowGroups collection");
    }

    public TextElementCollection<Table, TableRowGroup> RowGroups { get; }
}

public sealed class TableRowGroup : TextElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TableRowGroup>();

    public TableRowGroup()
    {
        Log.Debug("[TableRowGroup] Constructor called");
        Rows = new TextElementCollection<TableRowGroup, TableRow>(this, RaiseChanged);
        Log.Information("[TableRowGroup] TableRowGroup created with Rows collection");
    }

    public TextElementCollection<TableRowGroup, TableRow> Rows { get; }
}

public sealed class TableRow : TextElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TableRow>();

    public TableRow()
    {
        Log.Debug("[TableRow] Constructor called");
        Cells = new TextElementCollection<TableRow, TableCell>(this, RaiseChanged);
        Log.Information("[TableRow] TableRow created with Cells collection");
    }

    public TextElementCollection<TableRow, TableCell> Cells { get; }
}

public sealed class TableCell : TextElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TableCell>();

    private int _rowSpan = 1;
    private int _columnSpan = 1;

    public TableCell()
    {
        Log.Debug("[TableCell] Constructor called");
        Blocks = new TextElementCollection<TableCell, Block>(this, RaiseChanged);
        Log.Information("[TableCell] TableCell created with Blocks collection");
    }

    public TextElementCollection<TableCell, Block> Blocks { get; }

    public int RowSpan
    {
        get => _rowSpan;
        set
        {
            Log.Debug("[TableCell] RowSpan setter called with value={Value}, current={Current}", value, _rowSpan);
            var clamped = Math.Max(1, value);
            if (_rowSpan == clamped)
            {
                Log.Debug("[TableCell] RowSpan setter early return - clamped value same as current");
                return;
            }

            _rowSpan = clamped;
            Log.Information("[TableCell] RowSpan changed to={RowSpan}", _rowSpan);
            RaiseChanged();
        }
    }

    public int ColumnSpan
    {
        get => _columnSpan;
        set
        {
            Log.Debug("[TableCell] ColumnSpan setter called with value={Value}, current={Current}", value, _columnSpan);
            var clamped = Math.Max(1, value);
            if (_columnSpan == clamped)
            {
                Log.Debug("[TableCell] ColumnSpan setter early return - clamped value same as current");
                return;
            }

            _columnSpan = clamped;
            Log.Information("[TableCell] ColumnSpan changed to={ColumnSpan}", _columnSpan);
            RaiseChanged();
        }
    }
}

public sealed class TextElementCollection<TParent, TChild> : IList<TChild>, IList
    where TParent : TextElement
    where TChild : TextElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TextElementCollection<TParent, TChild>>();

    private readonly TParent _parent;
    private readonly Action _onChanged;
    private readonly System.Collections.Generic.List<TChild> _items = [];

    public TextElementCollection(TParent parent, Action onChanged)
    {
        Log.Debug("[TextElementCollection] Constructor called with parent={ParentType}", typeof(TParent).Name);
        _parent = parent;
        _onChanged = onChanged;
        Log.Information("[TextElementCollection] TextElementCollection created for parent={ParentType}, child={ChildType}",
            typeof(TParent).Name, typeof(TChild).Name);
    }

    public int Count => _items.Count;

    public bool IsReadOnly => false;

    bool IList.IsReadOnly => false;

    bool IList.IsFixedSize => false;

    object ICollection.SyncRoot => this;

    bool ICollection.IsSynchronized => false;

    public TChild this[int index]
    {
        get
        {
            Log.Debug("[TextElementCollection] Indexer getter called with index={Index}", index);
            return _items[index];
        }
        set
        {
            Log.Debug("[TextElementCollection] Indexer setter called with index={Index}, value={ValueType}", index, typeof(TChild).Name);
            ArgumentNullException.ThrowIfNull(value);
            EnsureCanAttach(value);
            Detach(_items[index]);
            _items[index] = value;
            value.SetParent(_parent);
            Log.Information("[TextElementCollection] Indexer set item at index={Index}", index);
            _onChanged();
        }
    }

    object? IList.this[int index]
    {
        get
        {
            Log.Debug("[TextElementCollection] IList indexer getter called with index={Index}", index);
            return this[index];
        }
        set
        {
            Log.Debug("[TextElementCollection] IList indexer setter called with index={Index}", index);
            if (value is not TChild typed)
            {
                Log.Warning("[TextElementCollection] IList indexer set failed - type mismatch: expected={ExpectedType}, got={ActualType}",
                    typeof(TChild).Name, value?.GetType().Name ?? "null");
                throw new ArgumentException($"Value must be of type '{typeof(TChild).Name}'.", nameof(value));
            }

            this[index] = typed;
        }
    }

    public void Add(TChild item)
    {
        Log.Debug("[TextElementCollection] Add called with item={ItemType}", typeof(TChild).Name);
        ArgumentNullException.ThrowIfNull(item);
        EnsureCanAttach(item);
        _items.Add(item);
        item.SetParent(_parent);
        Log.Information("[TextElementCollection] Added item, count={Count}", _items.Count);
        _onChanged();
    }

    public void Clear()
    {
        Log.Debug("[TextElementCollection] Clear called, count before clear={Count}", _items.Count);
        for (var i = 0; i < _items.Count; i++)
        {
            Detach(_items[i]);
        }

        _items.Clear();
        Log.Information("[TextElementCollection] Cleared all items");
        _onChanged();
    }

    public bool Contains(TChild item)
    {
        Log.Debug("[TextElementCollection] Contains called with item={ItemType}, result={Result}", typeof(TChild).Name, _items.Contains(item));
        return _items.Contains(item);
    }

    public void CopyTo(TChild[] array, int arrayIndex)
    {
        Log.Debug("[TextElementCollection] CopyTo called with arrayIndex={ArrayIndex}", arrayIndex);
        _items.CopyTo(array, arrayIndex);
    }

    void ICollection.CopyTo(Array array, int index)
    {
        Log.Debug("[TextElementCollection] ICollection.CopyTo called with index={Index}", index);
        if (array is TChild[] typed)
        {
            CopyTo(typed, index);
            Log.Debug("[TextElementCollection] ICollection.CopyTo completed using typed array path");
            return;
        }

        for (var i = 0; i < _items.Count; i++)
        {
            array.SetValue(_items[i], index + i);
        }
        Log.Debug("[TextElementCollection] ICollection.CopyTo completed using reflection path");
    }

    public IEnumerator<TChild> GetEnumerator()
    {
        Log.Debug("[TextElementCollection] GetEnumerator called");
        return _items.GetEnumerator();
    }

    public int IndexOf(TChild item)
    {
        Log.Debug("[TextElementCollection] IndexOf called with item={ItemType}", typeof(TChild).Name);
        return _items.IndexOf(item);
    }

    int IList.Add(object? value)
    {
        Log.Debug("[TextElementCollection] IList.Add called");
        if (value is not TChild typed)
        {
            Log.Warning("[TextElementCollection] IList.Add failed - type mismatch: expected={ExpectedType}, got={ActualType}",
                typeof(TChild).Name, value?.GetType().Name ?? "null");
            throw new ArgumentException($"Value must be of type '{typeof(TChild).Name}'.", nameof(value));
        }

        Add(typed);
        Log.Information("[TextElementCollection] IList.Add succeeded, count={Count}", _items.Count);
        return _items.Count - 1;
    }

    bool IList.Contains(object? value)
    {
        Log.Debug("[TextElementCollection] IList.Contains called");
        return value is TChild typed && Contains(typed);
    }

    int IList.IndexOf(object? value)
    {
        Log.Debug("[TextElementCollection] IList.IndexOf called");
        return value is TChild typed ? IndexOf(typed) : -1;
    }

    public void Insert(int index, TChild item)
    {
        Log.Debug("[TextElementCollection] Insert called with index={Index}, item={ItemType}", index, typeof(TChild).Name);
        ArgumentNullException.ThrowIfNull(item);
        EnsureCanAttach(item);
        _items.Insert(index, item);
        item.SetParent(_parent);
        Log.Information("[TextElementCollection] Inserted item at index={Index}, count={Count}", index, _items.Count);
        _onChanged();
    }

    void IList.Insert(int index, object? value)
    {
        Log.Debug("[TextElementCollection] IList.Insert called with index={Index}", index);
        if (value is not TChild typed)
        {
            Log.Warning("[TextElementCollection] IList.Insert failed - type mismatch: expected={ExpectedType}, got={ActualType}",
                typeof(TChild).Name, value?.GetType().Name ?? "null");
            throw new ArgumentException($"Value must be of type '{typeof(TChild).Name}'.", nameof(value));
        }

        Insert(index, typed);
    }

    public bool Remove(TChild item)
    {
        Log.Debug("[TextElementCollection] Remove called with item={ItemType}", typeof(TChild).Name);
        if (!_items.Remove(item))
        {
            Log.Debug("[TextElementCollection] Remove early return - item not found in collection");
            return false;
        }

        Detach(item);
        Log.Information("[TextElementCollection] Removed item, count={Count}", _items.Count);
        _onChanged();
        return true;
    }

    void IList.Remove(object? value)
    {
        Log.Debug("[TextElementCollection] IList.Remove called");
        if (value is TChild typed)
        {
            Remove(typed);
        }
        else
        {
            Log.Debug("[TextElementCollection] IList.Remove skipped - value is not of type {Type}", typeof(TChild).Name);
        }
    }

    public void RemoveAt(int index)
    {
        Log.Debug("[TextElementCollection] RemoveAt called with index={Index}", index);
        var item = _items[index];
        _items.RemoveAt(index);
        Detach(item);
        Log.Information("[TextElementCollection] Removed item at index={Index}, count={Count}", index, _items.Count);
        _onChanged();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        Log.Debug("[TextElementCollection] IEnumerable.GetEnumerator called");
        return GetEnumerator();
    }

    private static void Detach(TChild item)
    {
        Log.Debug("[TextElementCollection] Detach called for item={ItemType}", typeof(TChild).Name);
        item.SetParent(null);
    }

    private static void EnsureCanAttach(TChild item)
    {
        Log.Debug("[TextElementCollection] EnsureCanAttach called for item={ItemType}", typeof(TChild).Name);
        if (item.Parent != null)
        {
            Log.Warning("[TextElementCollection] EnsureCanAttach failed - item already has a parent={ParentType}",
                item.Parent.GetType().Name);
            throw new InvalidOperationException("TextElement already has a parent.");
        }
    }
}

public static class FlowDocumentPlainText
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(FlowDocumentPlainText));

    public static string GetText(FlowDocument document)
    {
        Log.Debug("[FlowDocumentPlainText] GetText called with document={DocumentType}", document?.GetType().Name);
        ArgumentNullException.ThrowIfNull(document);
        var lines = new System.Collections.Generic.List<string>();
        foreach (var paragraph in EnumerateParagraphs(document))
        {
            Log.Debug("[FlowDocumentPlainText] GetText processing paragraph");
            lines.Add(GetInlineText(paragraph.Inlines));
        }

        Log.Debug("[FlowDocumentPlainText] GetText collected {LineCount} lines", lines.Count);
        if (lines.Count == 0)
        {
            Log.Debug("[FlowDocumentPlainText] GetText early return - no lines");
            return string.Empty;
        }

        var result = string.Join(Environment.NewLine, lines);
        Log.Information("[FlowDocumentPlainText] GetText completed with {LineCount} lines", lines.Count);
        return result;
    }

    public static void SetText(FlowDocument document, string? text)
    {
        Log.Debug("[FlowDocumentPlainText] SetText called with document={DocumentType}, textLength={TextLength}",
            document?.GetType().Name, text?.Length ?? 0);
        ArgumentNullException.ThrowIfNull(document);
        var normalized = (text ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        Log.Debug("[FlowDocumentPlainText] SetText normalized text length={Length}", normalized.Length);
        document.Blocks.Clear();
        var paragraphs = normalized.Split('\n');
        Log.Debug("[FlowDocumentPlainText] SetText split into {ParagraphCount} paragraphs", paragraphs.Length);
        if (paragraphs.Length == 0)
        {
            Log.Debug("[FlowDocumentPlainText] SetText early return - no paragraphs");
            return;
        }

        foreach (var paragraphText in paragraphs)
        {
            Log.Debug("[FlowDocumentPlainText] SetText creating paragraph with text={Text}", paragraphText);
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(new Run(paragraphText));
            document.Blocks.Add(paragraph);
        }
        Log.Information("[FlowDocumentPlainText] SetText completed with {ParagraphCount} paragraphs", paragraphs.Length);
    }

    internal static IEnumerable<Paragraph> EnumerateParagraphs(FlowDocument document)
    {
        Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs called with document={DocumentType}", document?.GetType().Name);
        ArgumentNullException.ThrowIfNull(document);
        foreach (var paragraph in EnumerateParagraphs(document.Blocks))
        {
            yield return paragraph;
        }
    }

    internal static string GetInlineText(IEnumerable<Inline> inlines)
    {
        Log.Debug("[FlowDocumentPlainText] GetInlineText called");
        var buffer = new System.Text.StringBuilder();
        AppendInlineText(inlines, buffer);
        var result = buffer.ToString();
        Log.Debug("[FlowDocumentPlainText] GetInlineText completed with length={Length}", result.Length);
        return result;
    }

    private static void AppendInlineText(IEnumerable<Inline> inlines, System.Text.StringBuilder buffer)
    {
        Log.Debug("[FlowDocumentPlainText] AppendInlineText called");
        foreach (var inline in inlines)
        {
            Log.Debug("[FlowDocumentPlainText] AppendInlineText processing inline type={InlineType}", inline.GetType().Name);
            switch (inline)
            {
                case Run run:
                    buffer.Append(run.Text);
                    Log.Debug("[FlowDocumentPlainText] AppendInlineText appended Run text={Text}", run.Text);
                    break;
                case LineBreak:
                    buffer.Append(Environment.NewLine);
                    Log.Debug("[FlowDocumentPlainText] AppendInlineText appended LineBreak");
                    break;
                case Span span:
                    Log.Debug("[FlowDocumentPlainText] AppendInlineText recursing into Span");
                    AppendInlineText(span.Inlines, buffer);
                    break;
                case InlineUIContainer:
                    buffer.Append('\uFFFC');
                    Log.Debug("[FlowDocumentPlainText] AppendInlineText appended InlineUIContainer placeholder");
                    break;
                default:
                    Log.Warning("[FlowDocumentPlainText] AppendInlineText encountered unknown inline type={InlineType}", inline.GetType().Name);
                    break;
            }
        }
    }

    private static IEnumerable<Paragraph> EnumerateParagraphs(IEnumerable<Block> blocks)
    {
        Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs(IEnumerable<Block>) called");
        foreach (var block in blocks)
        {
            Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs(IEnumerable<Block>) processing block type={BlockType}", block.GetType().Name);
            foreach (var paragraph in EnumerateParagraphs(block))
            {
                yield return paragraph;
            }
        }
    }

    private static IEnumerable<Paragraph> EnumerateParagraphs(Block block)
    {
        Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs(Block) called with block type={BlockType}", block.GetType().Name);
        switch (block)
        {
            case Paragraph paragraph:
                Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs matched Paragraph");
                yield return paragraph;
                yield break;
            case Section section:
                Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs matched Section, recursing into Blocks");
                foreach (var nested in EnumerateParagraphs(section.Blocks))
                {
                    yield return nested;
                }

                yield break;
            case List list:
                Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs matched List, processing {ItemCount} items", list.Items.Count);
                foreach (var item in list.Items)
                {
                    foreach (var nested in EnumerateParagraphs(item.Blocks))
                    {
                        yield return nested;
                    }
                }

                yield break;
            case Table table:
                Log.Debug("[FlowDocumentPlainText] EnumerateParagraphs matched Table, processing row groups");
                foreach (var rowGroup in table.RowGroups)
                {
                    foreach (var row in rowGroup.Rows)
                    {
                        foreach (var cell in row.Cells)
                        {
                            foreach (var nested in EnumerateParagraphs(cell.Blocks))
                            {
                                yield return nested;
                            }
                        }
                    }
                }

                yield break;
            default:
                Log.Warning("[FlowDocumentPlainText] EnumerateParagraphs matched default/unhandled block type={BlockType}", block.GetType().Name);
                yield break;
        }
    }
}
