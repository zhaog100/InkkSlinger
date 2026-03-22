using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class FlowDocumentSerializer
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(FlowDocumentSerializer));

    public const string ClipboardFormat = "application/x-inkkslinger-flowdocument+xml";

    public static string Serialize(FlowDocument document)
    {
        Log.Debug("[FlowDocumentSerializer] Serialize entry: document={DocumentBlocksCount}", document?.Blocks?.Count ?? -1);
        try
        {
            ArgumentNullException.ThrowIfNull(document);
            var root = new XElement(nameof(FlowDocument));
            var blockCount = 0;
            foreach (var block in document.Blocks)
            {
                root.Add(SerializeBlock(block));
                blockCount++;
                Log.Debug("[FlowDocumentSerializer] Serialize block {BlockIndex} of type {BlockType}", blockCount, block?.GetType()?.Name ?? "null");
            }

            var result = root.ToString(SaveOptions.DisableFormatting);
            Log.Information("[FlowDocumentSerializer] Serialize exit: serialized {BlockCount} blocks, xmlLength={XmlLength}", blockCount, result?.Length ?? 0);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] Serialize failed");
            throw;
        }
    }

    public static FlowDocument Deserialize(string? xml)
    {
        Log.Debug("[FlowDocumentSerializer] Deserialize entry: xml={XmlLength}", xml?.Length ?? -1);
        try
        {
            var document = new FlowDocument();
            if (string.IsNullOrWhiteSpace(xml))
            {
                Log.Debug("[FlowDocumentSerializer] Deserialize: xml is null or whitespace, returning empty document");
                return document;
            }

            var root = XElement.Parse(xml);
            if (!string.Equals(root.Name.LocalName, nameof(FlowDocument), StringComparison.Ordinal))
            {
                Log.Warning("[FlowDocumentSerializer] Deserialize: root element mismatch, expected={Expected}, got={Actual}", nameof(FlowDocument), root.Name.LocalName);
                throw new InvalidOperationException("Root element must be FlowDocument.");
            }

            var blockCount = 0;
            foreach (var child in root.Elements())
            {
                document.Blocks.Add(DeserializeBlock(child));
                blockCount++;
            }

            Log.Information("[FlowDocumentSerializer] Deserialize exit: deserialized {BlockCount} blocks", blockCount);
            return document;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] Deserialize failed");
            throw;
        }
    }

    public static string SerializeRange(FlowDocument document, DocumentTextSelection selection)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeRange entry: document={DocumentBlocksCount}, selection={SelectionHasValue}", document?.Blocks?.Count ?? -1, selection != null);
        try
        {
            ArgumentNullException.ThrowIfNull(document);
            var range = selection.ToRange();
            var startOffset = DocumentPointers.GetDocumentOffset(range.Start);
            var endOffset = DocumentPointers.GetDocumentOffset(range.End);
            Log.Debug("[FlowDocumentSerializer] SerializeRange: startOffset={StartOffset}, endOffset={EndOffset}", startOffset, endOffset);

            var result = SerializeRange(document, startOffset, endOffset);
            Log.Information("[FlowDocumentSerializer] SerializeRange exit: resultLength={ResultLength}", result?.Length ?? 0);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeRange failed");
            throw;
        }
    }

    public static string SerializeRange(FlowDocument document, int startOffset, int endOffset)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeRange(entry) entry: startOffset={StartOffset}, endOffset={EndOffset}", startOffset, endOffset);
        try
        {
            ArgumentNullException.ThrowIfNull(document);
            if (endOffset <= startOffset)
            {
                Log.Warning("[FlowDocumentSerializer] SerializeRange: endOffset <= startOffset, returning default document");
                return Serialize(CreateDefaultFlowDocument());
            }

            var fragment = BuildDocumentFragment(document, startOffset, endOffset);
            var result = Serialize(fragment);
            Log.Information("[FlowDocumentSerializer] SerializeRange exit: fragmentBlocks={FragmentBlocks}, resultLength={ResultLength}", fragment?.Blocks?.Count ?? 0, result?.Length ?? 0);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeRange(entry) failed");
            throw;
        }
    }

    public static FlowDocument DeserializeFragment(string xml)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeFragment entry: xml={XmlLength}", xml?.Length ?? -1);
        try
        {
            if (string.IsNullOrWhiteSpace(xml))
            {
                Log.Debug("[FlowDocumentSerializer] DeserializeFragment: xml is null or whitespace, returning default document");
                return CreateDefaultFlowDocument();
            }

            var root = XElement.Parse(xml);
            if (string.Equals(root.Name.LocalName, nameof(FlowDocument), StringComparison.Ordinal))
            {
                Log.Debug("[FlowDocumentSerializer] DeserializeFragment: root is FlowDocument, deserializing as full document");
                var document = Deserialize(xml);
                EnsureDocumentHasParagraph(document);
                Log.Information("[FlowDocumentSerializer] DeserializeFragment exit: deserialized as FlowDocument, blocks={BlockCount}", document.Blocks.Count);
                return document;
            }

            if (string.Equals(root.Name.LocalName, "FlowDocumentFragment", StringComparison.Ordinal))
            {
                Log.Debug("[FlowDocumentSerializer] DeserializeFragment: root is FlowDocumentFragment");
                var document = new FlowDocument();
                var blockCount = 0;
                foreach (var child in root.Elements())
                {
                    document.Blocks.Add(DeserializeBlock(child));
                    blockCount++;
                }

                EnsureDocumentHasParagraph(document);
                Log.Information("[FlowDocumentSerializer] DeserializeFragment exit: deserialized {BlockCount} blocks as fragment", blockCount);
                return document;
            }

            Log.Error("[FlowDocumentSerializer] DeserializeFragment: unsupported root element {RootElement}", root.Name.LocalName);
            throw new InvalidOperationException(
                $"Root element must be '{nameof(FlowDocument)}' or 'FlowDocumentFragment'.");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeFragment failed");
            throw;
        }
    }

    private static XElement SerializeBlock(Block block)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeBlock entry: blockType={BlockType}", block?.GetType()?.Name ?? "null");
        try
        {
            var result = block switch
            {
                Paragraph paragraph => SerializeParagraph(paragraph),
                Section section => SerializeSection(section),
                BlockUIContainer => new XElement(nameof(BlockUIContainer)),
                List list => SerializeList(list),
                Table table => SerializeTable(table),
                _ => new XElement(block.GetType().Name)
            };

            Log.Debug("[FlowDocumentSerializer] SerializeBlock exit: serialized as {ElementName}", result?.Name?.LocalName ?? "null");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeBlock failed for block type {BlockType}", block?.GetType()?.Name ?? "null");
            throw;
        }
    }

    private static XElement SerializeSection(Section section)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeSection entry: section={SectionBlocksCount}", section?.Blocks?.Count ?? -1);
        try
        {
            var element = new XElement(nameof(Section));
            var blockCount = 0;
            foreach (var block in section.Blocks)
            {
                element.Add(SerializeBlock(block));
                blockCount++;
            }

            Log.Debug("[FlowDocumentSerializer] SerializeSection exit: {BlockCount} blocks serialized", blockCount);
            return element;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeSection failed");
            throw;
        }
    }

    private static XElement SerializeParagraph(Paragraph paragraph)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeParagraph entry: paragraph={ParagraphInlinesCount}", paragraph?.Inlines?.Count ?? -1);
        try
        {
            var element = new XElement(nameof(Paragraph));
            var inlineCount = 0;
            foreach (var inline in paragraph.Inlines)
            {
                element.Add(SerializeInline(inline));
                inlineCount++;
            }

            Log.Debug("[FlowDocumentSerializer] SerializeParagraph exit: {InlineCount} inlines serialized", inlineCount);
            return element;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeParagraph failed");
            throw;
        }
    }

    private static XElement SerializeList(List list)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeList entry: list={ListItemsCount}, isOrdered={IsOrdered}", list?.Items?.Count ?? -1, list?.IsOrdered ?? false);
        try
        {
            var element = new XElement(nameof(List));
            if (list.IsOrdered)
            {
                element.SetAttributeValue(nameof(List.IsOrdered), true);
                Log.Debug("[FlowDocumentSerializer] SerializeList: list is ordered, setting attribute");
            }

            var itemCount = 0;
            foreach (var item in list.Items)
            {
                var itemElement = new XElement(nameof(ListItem));
                var blockCount = 0;
                foreach (var block in item.Blocks)
                {
                    itemElement.Add(SerializeBlock(block));
                    blockCount++;
                }

                element.Add(itemElement);
                itemCount++;
                Log.Debug("[FlowDocumentSerializer] SerializeList: item {ItemIndex} has {BlockCount} blocks", itemCount, blockCount);
            }

            Log.Debug("[FlowDocumentSerializer] SerializeList exit: {ItemCount} items serialized", itemCount);
            return element;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeList failed");
            throw;
        }
    }

    private static XElement SerializeTable(Table table)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeTable entry: table={TableRowGroupsCount}", table?.RowGroups?.Count ?? -1);
        try
        {
            var element = new XElement(nameof(Table));
            var groupCount = 0;
            foreach (var group in table.RowGroups)
            {
                var groupElement = new XElement(nameof(TableRowGroup));
                var rowCount = 0;
                foreach (var row in group.Rows)
                {
                    var rowElement = new XElement(nameof(TableRow));
                    var cellCount = 0;
                    foreach (var cell in row.Cells)
                    {
                        var cellElement = new XElement(nameof(TableCell));
                        if (cell.RowSpan > 1)
                        {
                            cellElement.SetAttributeValue(nameof(TableCell.RowSpan), cell.RowSpan);
                            Log.Debug("[FlowDocumentSerializer] SerializeTable: cell has RowSpan={RowSpan}", cell.RowSpan);
                        }

                        if (cell.ColumnSpan > 1)
                        {
                            cellElement.SetAttributeValue(nameof(TableCell.ColumnSpan), cell.ColumnSpan);
                            Log.Debug("[FlowDocumentSerializer] SerializeTable: cell has ColumnSpan={ColumnSpan}", cell.ColumnSpan);
                        }

                        var blockCount = 0;
                        foreach (var block in cell.Blocks)
                        {
                            cellElement.Add(SerializeBlock(block));
                            blockCount++;
                        }

                        rowElement.Add(cellElement);
                        cellCount++;
                        Log.Debug("[FlowDocumentSerializer] SerializeTable: row {RowIndex} cell {CellIndex} has {BlockCount} blocks", rowCount, cellCount, blockCount);
                    }

                    groupElement.Add(rowElement);
                    rowCount++;
                }

                element.Add(groupElement);
                groupCount++;
                Log.Debug("[FlowDocumentSerializer] SerializeTable: group {GroupIndex} has {RowCount} rows", groupCount, rowCount);
            }

            Log.Debug("[FlowDocumentSerializer] SerializeTable exit: {GroupCount} row groups serialized", groupCount);
            return element;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeTable failed");
            throw;
        }
    }

    private static XElement SerializeInline(Inline inline)
    {
        Log.Debug("[FlowDocumentSerializer] SerializeInline entry: inlineType={InlineType}", inline?.GetType()?.Name ?? "null");
        try
        {
            XElement result;
            switch (inline)
            {
                case Run run:
                    var runElement = new XElement(nameof(Run), new XAttribute(nameof(Run.Text), run.Text));
                    if (run.Foreground.HasValue)
                    {
                        runElement.SetAttributeValue(nameof(Run.Foreground), SerializeColor(run.Foreground.Value));
                        Log.Debug("[FlowDocumentSerializer] SerializeInline: Run has foreground color={Foreground}", SerializeColor(run.Foreground.Value));
                    }

                    result = runElement;
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: Run serialized, text length={TextLength}", run.Text?.Length ?? 0);
                    break;
                case LineBreak:
                    result = new XElement(nameof(LineBreak));
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: LineBreak serialized");
                    break;
                case Hyperlink hyperlink:
                    var hyperlinkElement = new XElement(nameof(Hyperlink));
                    if (!string.IsNullOrWhiteSpace(hyperlink.NavigateUri))
                    {
                        hyperlinkElement.SetAttributeValue(nameof(Hyperlink.NavigateUri), hyperlink.NavigateUri);
                        Log.Debug("[FlowDocumentSerializer] SerializeInline: Hyperlink has NavigateUri={NavigateUri}", hyperlink.NavigateUri);
                    }

                    var hyperlinkInlineCount = 0;
                    foreach (var nested in hyperlink.Inlines)
                    {
                        hyperlinkElement.Add(SerializeInline(nested));
                        hyperlinkInlineCount++;
                    }

                    result = hyperlinkElement;
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: Hyperlink serialized with {InlineCount} nested inlines", hyperlinkInlineCount);
                    break;
                case Bold bold:
                    var boldElement = new XElement(nameof(Bold));
                    var boldInlineCount = 0;
                    foreach (var nested in bold.Inlines)
                    {
                        boldElement.Add(SerializeInline(nested));
                        boldInlineCount++;
                    }

                    result = boldElement;
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: Bold serialized with {InlineCount} nested inlines", boldInlineCount);
                    break;
                case Italic italic:
                    var italicElement = new XElement(nameof(Italic));
                    var italicInlineCount = 0;
                    foreach (var nested in italic.Inlines)
                    {
                        italicElement.Add(SerializeInline(nested));
                        italicInlineCount++;
                    }

                    result = italicElement;
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: Italic serialized with {InlineCount} nested inlines", italicInlineCount);
                    break;
                case Underline underline:
                    var underlineElement = new XElement(nameof(Underline));
                    var underlineInlineCount = 0;
                    foreach (var nested in underline.Inlines)
                    {
                        underlineElement.Add(SerializeInline(nested));
                        underlineInlineCount++;
                    }

                    result = underlineElement;
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: Underline serialized with {InlineCount} nested inlines", underlineInlineCount);
                    break;
                case Span span:
                    var spanElement = new XElement(nameof(Span));
                    var spanInlineCount = 0;
                    foreach (var nested in span.Inlines)
                    {
                        spanElement.Add(SerializeInline(nested));
                        spanInlineCount++;
                    }

                    result = spanElement;
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: Span serialized with {InlineCount} nested inlines", spanInlineCount);
                    break;
                case InlineUIContainer:
                    result = new XElement(nameof(InlineUIContainer));
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: InlineUIContainer serialized");
                    break;
                default:
                    result = new XElement(inline.GetType().Name);
                    Log.Debug("[FlowDocumentSerializer] SerializeInline: unknown inline type {TypeName}, serializing as generic element", inline.GetType().Name);
                    break;
            }

            Log.Debug("[FlowDocumentSerializer] SerializeInline exit: element={ElementName}", result?.Name?.LocalName ?? "null");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SerializeInline failed for inline type {InlineType}", inline?.GetType()?.Name ?? "null");
            throw;
        }
    }

    private static Block DeserializeBlock(XElement element)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeBlock entry: element={ElementName}", element?.Name?.LocalName ?? "null");
        try
        {
            Block result = element.Name.LocalName switch
            {
                nameof(Paragraph) => DeserializeParagraph(element),
                nameof(Section) => DeserializeSection(element),
                nameof(BlockUIContainer) => new BlockUIContainer(),
                nameof(List) => DeserializeList(element),
                nameof(Table) => DeserializeTable(element),
                _ => throw new InvalidOperationException($"Unsupported block element '{element.Name.LocalName}'.")
            };

            Log.Debug("[FlowDocumentSerializer] DeserializeBlock exit: deserialized as {BlockType}", result?.GetType()?.Name ?? "null");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeBlock failed for element {ElementName}", element?.Name?.LocalName ?? "null");
            throw;
        }
    }

    private static Section DeserializeSection(XElement element)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeSection entry: element={ElementName}", element?.Name?.LocalName ?? "null");
        try
        {
            var section = new Section();
            var blockCount = 0;
            foreach (var child in element.Elements())
            {
                section.Blocks.Add(DeserializeBlock(child));
                blockCount++;
            }

            Log.Debug("[FlowDocumentSerializer] DeserializeSection exit: {BlockCount} blocks deserialized", blockCount);
            return section;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeSection failed");
            throw;
        }
    }

    private static Paragraph DeserializeParagraph(XElement element)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeParagraph entry: element={ElementName}", element?.Name?.LocalName ?? "null");
        try
        {
            var paragraph = new Paragraph();
            var inlineCount = 0;
            foreach (var child in element.Elements())
            {
                paragraph.Inlines.Add(DeserializeInline(child));
                inlineCount++;
            }

            if (paragraph.Inlines.Count == 0)
            {
                Log.Debug("[FlowDocumentSerializer] DeserializeParagraph: no inlines found, adding empty Run");
                paragraph.Inlines.Add(new Run(string.Empty));
            }

            Log.Debug("[FlowDocumentSerializer] DeserializeParagraph exit: {InlineCount} inlines deserialized", inlineCount);
            return paragraph;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeParagraph failed");
            throw;
        }
    }

    private static List DeserializeList(XElement element)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeList entry: element={ElementName}", element?.Name?.LocalName ?? "null");
        try
        {
            var list = new List
            {
                IsOrdered = bool.TryParse((string?)element.Attribute(nameof(List.IsOrdered)), out var ordered) && ordered
            };

            Log.Debug("[FlowDocumentSerializer] DeserializeList: IsOrdered={IsOrdered}", list.IsOrdered);

            var itemCount = 0;
            foreach (var itemElement in element.Elements(nameof(ListItem)))
            {
                var item = new ListItem();
                var blockCount = 0;
                foreach (var block in itemElement.Elements())
                {
                    item.Blocks.Add(DeserializeBlock(block));
                    blockCount++;
                }

                list.Items.Add(item);
                itemCount++;
                Log.Debug("[FlowDocumentSerializer] DeserializeList: item {ItemIndex} has {BlockCount} blocks", itemCount, blockCount);
            }

            Log.Debug("[FlowDocumentSerializer] DeserializeList exit: {ItemCount} items deserialized", itemCount);
            return list;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeList failed");
            throw;
        }
    }

    private static Table DeserializeTable(XElement element)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeTable entry: element={ElementName}", element?.Name?.LocalName ?? "null");
        try
        {
            var table = new Table();
            var groupCount = 0;
            foreach (var groupElement in element.Elements(nameof(TableRowGroup)))
            {
                var group = new TableRowGroup();
                var rowCount = 0;
                foreach (var rowElement in groupElement.Elements(nameof(TableRow)))
                {
                    var row = new TableRow();
                    var cellCount = 0;
                    foreach (var cellElement in rowElement.Elements(nameof(TableCell)))
                    {
                        var cell = new TableCell();
                        if (int.TryParse((string?)cellElement.Attribute(nameof(TableCell.RowSpan)), out var rowSpan))
                        {
                            cell.RowSpan = rowSpan;
                            Log.Debug("[FlowDocumentSerializer] DeserializeTable: cell has RowSpan={RowSpan}", rowSpan);
                        }

                        if (int.TryParse((string?)cellElement.Attribute(nameof(TableCell.ColumnSpan)), out var columnSpan))
                        {
                            cell.ColumnSpan = columnSpan;
                            Log.Debug("[FlowDocumentSerializer] DeserializeTable: cell has ColumnSpan={ColumnSpan}", columnSpan);
                        }

                        var blockCount = 0;
                        foreach (var block in cellElement.Elements())
                        {
                            cell.Blocks.Add(DeserializeBlock(block));
                            blockCount++;
                        }

                        row.Cells.Add(cell);
                        cellCount++;
                        Log.Debug("[FlowDocumentSerializer] DeserializeTable: row {RowIndex} cell {CellIndex} has {BlockCount} blocks", rowCount, cellCount, blockCount);
                    }

                    group.Rows.Add(row);
                    rowCount++;
                    Log.Debug("[FlowDocumentSerializer] DeserializeTable: group {GroupIndex} row {RowIndex} has {CellCount} cells", groupCount, rowCount, cellCount);
                }

                table.RowGroups.Add(group);
                groupCount++;
            }

            Log.Debug("[FlowDocumentSerializer] DeserializeTable exit: {GroupCount} row groups deserialized", groupCount);
            return table;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeTable failed");
            throw;
        }
    }

    private static Inline DeserializeInline(XElement element)
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeInline entry: element={ElementName}", element?.Name?.LocalName ?? "null");
        try
        {
            Inline result;
            switch (element.Name.LocalName)
            {
                case nameof(Run):
                    var run = new Run((string?)element.Attribute(nameof(Run.Text)) ?? string.Empty);
                    if (TryParseColor((string?)element.Attribute(nameof(Run.Foreground)), out var runForeground))
                    {
                        run.Foreground = runForeground;
                        Log.Debug("[FlowDocumentSerializer] DeserializeInline: Run has foreground={Foreground}", runForeground);
                    }

                    result = run;
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: Run deserialized, text length={TextLength}", run.Text?.Length ?? 0);
                    break;
                case nameof(LineBreak):
                    result = new LineBreak();
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: LineBreak deserialized");
                    break;
                case nameof(Bold):
                    result = DeserializeSpan(element, new Bold());
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: Bold deserialized");
                    break;
                case nameof(Italic):
                    result = DeserializeSpan(element, new Italic());
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: Italic deserialized");
                    break;
                case nameof(Underline):
                    result = DeserializeSpan(element, new Underline());
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: Underline deserialized");
                    break;
                case nameof(Hyperlink):
                    var hyperlink = new Hyperlink
                    {
                        NavigateUri = (string?)element.Attribute(nameof(Hyperlink.NavigateUri))
                    };
                    result = DeserializeSpan(element, hyperlink);
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: Hyperlink deserialized with NavigateUri={NavigateUri}", hyperlink.NavigateUri ?? "null");
                    break;
                case nameof(Span):
                    result = DeserializeSpan(element, new Span());
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: Span deserialized");
                    break;
                case nameof(InlineUIContainer):
                    result = new InlineUIContainer();
                    Log.Debug("[FlowDocumentSerializer] DeserializeInline: InlineUIContainer deserialized");
                    break;
                default:
                    Log.Error("[FlowDocumentSerializer] DeserializeInline: unsupported inline element {ElementName}", element.Name.LocalName);
                    throw new InvalidOperationException($"Unsupported inline element '{element.Name.LocalName}'.");
            }

            Log.Debug("[FlowDocumentSerializer] DeserializeInline exit: deserialized as {InlineType}", result?.GetType()?.Name ?? "null");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeInline failed for element {ElementName}", element?.Name?.LocalName ?? "null");
            throw;
        }
    }

    private static T DeserializeSpan<T>(XElement element, T span)
        where T : Span
    {
        Log.Debug("[FlowDocumentSerializer] DeserializeSpan entry: spanType={SpanType}, element={ElementName}", typeof(T).Name, element?.Name?.LocalName ?? "null");
        try
        {
            var inlineCount = 0;
            foreach (var child in element.Elements())
            {
                span.Inlines.Add(DeserializeInline(child));
                inlineCount++;
            }

            Log.Debug("[FlowDocumentSerializer] DeserializeSpan exit: {InlineCount} inlines deserialized into {SpanType}", inlineCount, typeof(T).Name);
            return span;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] DeserializeSpan failed for span type {SpanType}", typeof(T).Name);
            throw;
        }
    }

    private static FlowDocument BuildDocumentFragment(FlowDocument source, int startOffset, int endOffset)
    {
        Log.Debug("[FlowDocumentSerializer] BuildDocumentFragment entry: startOffset={StartOffset}, endOffset={EndOffset}", startOffset, endOffset);
        try
        {
            var fragment = new FlowDocument();
            var paragraphs = FlowDocumentPlainText.EnumerateParagraphs(source).ToList();
            var paragraphCount = paragraphs.Count;
            Log.Debug("[FlowDocumentSerializer] BuildDocumentFragment: found {ParagraphCount} paragraphs", paragraphCount);

            var offset = 0;
            var slicedCount = 0;
            for (var i = 0; i < paragraphs.Count; i++)
            {
                var paragraph = paragraphs[i];
                var paragraphLength = GetParagraphLogicalLength(paragraph);
                var paragraphStart = offset;
                var paragraphEnd = paragraphStart + paragraphLength;

                if (startOffset < paragraphEnd && endOffset > paragraphStart)
                {
                    var localStart = Math.Max(0, startOffset - paragraphStart);
                    var localEnd = Math.Min(paragraphLength, endOffset - paragraphStart);
                    Log.Debug("[FlowDocumentSerializer] BuildDocumentFragment: paragraph {ParagraphIndex} overlapped, localStart={LocalStart}, localEnd={LocalEnd}", i, localStart, localEnd);

                    fragment.Blocks.Add(SliceParagraph(paragraph, localStart, localEnd));
                    slicedCount++;
                }

                offset = paragraphEnd;
                if (i < paragraphs.Count - 1)
                {
                    offset += 1;
                }
            }

            EnsureDocumentHasParagraph(fragment);
            Log.Information("[FlowDocumentSerializer] BuildDocumentFragment exit: sliced {SlicedCount} paragraphs, fragment has {BlockCount} blocks", slicedCount, fragment.Blocks.Count);
            return fragment;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] BuildDocumentFragment failed");
            throw;
        }
    }

    private static Paragraph SliceParagraph(Paragraph source, int start, int end)
    {
        Log.Debug("[FlowDocumentSerializer] SliceParagraph entry: start={Start}, end={End}, sourceInlines={SourceInlinesCount}", start, end, source?.Inlines?.Count ?? -1);
        try
        {
            var paragraph = new Paragraph();
            var offset = 0;
            var slicedInlineCount = 0;
            foreach (var inline in source.Inlines)
            {
                var length = GetInlineLogicalLength(inline);
                var inlineStart = offset;
                var inlineEnd = inlineStart + length;
                var overlapStart = Math.Max(start, inlineStart);
                var overlapEnd = Math.Min(end, inlineEnd);
                if (overlapStart < overlapEnd)
                {
                    var sliced = SliceInline(inline, overlapStart - inlineStart, overlapEnd - inlineStart);
                    if (sliced != null)
                    {
                        paragraph.Inlines.Add(sliced);
                        slicedInlineCount++;
                        Log.Debug("[FlowDocumentSerializer] SliceParagraph: sliced inline {InlineIndex} of type {InlineType}", slicedInlineCount, inline?.GetType()?.Name ?? "null");
                    }
                }

                offset = inlineEnd;
            }

            if (paragraph.Inlines.Count == 0)
            {
                Log.Debug("[FlowDocumentSerializer] SliceParagraph: no inlines after slice, adding empty Run");
                paragraph.Inlines.Add(new Run(string.Empty));
            }

            Log.Debug("[FlowDocumentSerializer] SliceParagraph exit: {SlicedInlineCount} inlines in sliced paragraph", slicedInlineCount);
            return paragraph;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SliceParagraph failed");
            throw;
        }
    }

    private static Inline? SliceInline(Inline inline, int localStart, int localEnd)
    {
        Log.Debug("[FlowDocumentSerializer] SliceInline entry: inlineType={InlineType}, localStart={LocalStart}, localEnd={LocalEnd}", inline?.GetType()?.Name ?? "null", localStart, localEnd);
        try
        {
            Inline? result;
            switch (inline)
            {
                case Run run:
                    if (localEnd <= localStart)
                    {
                        Log.Debug("[FlowDocumentSerializer] SliceInline: Run localEnd <= localStart, returning null");
                        return null;
                    }

                    var clampedStart = Math.Clamp(localStart, 0, run.Text.Length);
                    var clampedEnd = Math.Clamp(localEnd, clampedStart, run.Text.Length);
                    var text = run.Text.Substring(clampedStart, clampedEnd - clampedStart);
                    result = new Run(text);
                    Log.Debug("[FlowDocumentSerializer] SliceInline: Run sliced, originalLength={OriginalLength}, slicedLength={SlicedLength}", run.Text.Length, text.Length);
                    break;
                case LineBreak:
                    result = localStart < 1 && localEnd > 0 ? new LineBreak() : null;
                    Log.Debug("[FlowDocumentSerializer] SliceInline: LineBreak sliced, result={Result}", result != null);
                    break;
                case Hyperlink hyperlink:
                    result = SliceSpan(
                        hyperlink,
                        new Hyperlink { NavigateUri = hyperlink.NavigateUri },
                        localStart,
                        localEnd);
                    Log.Debug("[FlowDocumentSerializer] SliceInline: Hyperlink sliced");
                    break;
                case Bold bold:
                    result = SliceSpan(bold, new Bold(), localStart, localEnd);
                    Log.Debug("[FlowDocumentSerializer] SliceInline: Bold sliced");
                    break;
                case Italic italic:
                    result = SliceSpan(italic, new Italic(), localStart, localEnd);
                    Log.Debug("[FlowDocumentSerializer] SliceInline: Italic sliced");
                    break;
                case Underline underline:
                    result = SliceSpan(underline, new Underline(), localStart, localEnd);
                    Log.Debug("[FlowDocumentSerializer] SliceInline: Underline sliced");
                    break;
                case Span span:
                    result = SliceSpan(span, new Span(), localStart, localEnd);
                    Log.Debug("[FlowDocumentSerializer] SliceInline: Span sliced");
                    break;
                case InlineUIContainer:
                    result = localStart < 1 && localEnd > 0 ? new InlineUIContainer() : null;
                    Log.Debug("[FlowDocumentSerializer] SliceInline: InlineUIContainer sliced, result={Result}", result != null);
                    break;
                default:
                    Log.Debug("[FlowDocumentSerializer] SliceInline: unknown inline type {InlineType}, returning null", inline?.GetType()?.Name ?? "null");
                    return null;
            }

            Log.Debug("[FlowDocumentSerializer] SliceInline exit: result={ResultType}", result?.GetType()?.Name ?? "null");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SliceInline failed for inline type {InlineType}", inline?.GetType()?.Name ?? "null");
            throw;
        }
    }

    private static TSpan? SliceSpan<TSpan>(Span source, TSpan destination, int start, int end)
        where TSpan : Span
    {
        Log.Debug("[FlowDocumentSerializer] SliceSpan entry: spanType={SpanType}, start={Start}, end={End}", typeof(TSpan).Name, start, end);
        try
        {
            var offset = 0;
            var slicedCount = 0;
            foreach (var child in source.Inlines)
            {
                var length = GetInlineLogicalLength(child);
                var childStart = offset;
                var childEnd = childStart + length;
                var overlapStart = Math.Max(start, childStart);
                var overlapEnd = Math.Min(end, childEnd);
                if (overlapStart < overlapEnd)
                {
                    var sliced = SliceInline(child, overlapStart - childStart, overlapEnd - childStart);
                    if (sliced != null)
                    {
                        destination.Inlines.Add(sliced);
                        slicedCount++;
                    }
                }

                offset = childEnd;
            }

            var result = destination.Inlines.Count == 0 ? null : destination;
            Log.Debug("[FlowDocumentSerializer] SliceSpan exit: {SlicedCount} inlines sliced, resultInlinesCount={ResultInlinesCount}", slicedCount, destination.Inlines.Count);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FlowDocumentSerializer] SliceSpan failed for span type {SpanType}", typeof(TSpan).Name);
            throw;
        }
    }

    private static int GetParagraphLogicalLength(Paragraph paragraph)
    {
        var length = 0;
        foreach (var inline in paragraph.Inlines)
        {
            length += GetInlineLogicalLength(inline);
        }

        return length;
    }

    private static int GetInlineLogicalLength(Inline inline)
    {
        switch (inline)
        {
            case Run run:
                return run.Text.Length;
            case LineBreak:
                return 1;
            case InlineUIContainer:
                return 1;
            case Span span:
                return span.Inlines.Sum(GetInlineLogicalLength);
            default:
                return 0;
        }
    }

    private static FlowDocument CreateDefaultFlowDocument()
    {
        Log.Debug("[FlowDocumentSerializer] CreateDefaultFlowDocument entry");
        var document = new FlowDocument();
        EnsureDocumentHasParagraph(document);
        Log.Information("[FlowDocumentSerializer] CreateDefaultFlowDocument exit: created default document with {BlockCount} blocks", document.Blocks.Count);
        return document;
    }

    private static void EnsureDocumentHasParagraph(FlowDocument document)
    {
        Log.Debug("[FlowDocumentSerializer] EnsureDocumentHasParagraph entry: documentBlocks={DocumentBlocksCount}", document?.Blocks?.Count ?? -1);
        if (document.Blocks.Count > 0)
        {
            Log.Debug("[FlowDocumentSerializer] EnsureDocumentHasParagraph: document already has blocks, skipping");
            return;
        }

        var paragraph = new Paragraph();
        paragraph.Inlines.Add(new Run(string.Empty));
        document.Blocks.Add(paragraph);
        Log.Information("[FlowDocumentSerializer] EnsureDocumentHasParagraph: added empty paragraph to empty document");
    }

    private static string SerializeColor(Color color)
    {
        return $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";
    }

    private static bool TryParseColor(string? value, out Color color)
    {
        Log.Debug("[FlowDocumentSerializer] TryParseColor entry: value={Value}", value ?? "null");
        color = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            Log.Debug("[FlowDocumentSerializer] TryParseColor: value is null or whitespace, returning false");
            return false;
        }

        var trimmed = value.Trim();
        if (trimmed.StartsWith('#'))
        {
            trimmed = trimmed[1..];
            Log.Debug("[FlowDocumentSerializer] TryParseColor: trimmed leading '#', now={Trimmed}", trimmed);
        }

        if (trimmed.Length == 6 &&
            byte.TryParse(trimmed[..2], System.Globalization.NumberStyles.HexNumber, null, out var r6) &&
            byte.TryParse(trimmed.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out var g6) &&
            byte.TryParse(trimmed.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out var b6))
        {
            color = new Color(r6, g6, b6, (byte)255);
            Log.Debug("[FlowDocumentSerializer] TryParseColor: parsed 6-char hex as R={R}, G={G}, B={B}", r6, g6, b6);
            return true;
        }

        if (trimmed.Length == 8 &&
            byte.TryParse(trimmed[..2], System.Globalization.NumberStyles.HexNumber, null, out var a8) &&
            byte.TryParse(trimmed.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out var r8) &&
            byte.TryParse(trimmed.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out var g8) &&
            byte.TryParse(trimmed.Substring(6, 2), System.Globalization.NumberStyles.HexNumber, null, out var b8))
        {
            color = new Color(r8, g8, b8, a8);
            Log.Debug("[FlowDocumentSerializer] TryParseColor: parsed 8-char hex as A={A}, R={R}, G={G}, B={B}", a8, r8, g8, b8);
            return true;
        }

        Log.Debug("[FlowDocumentSerializer] TryParseColor: failed to parse, returning false");
        return false;
    }
}
