using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static bool TryApplyRichTextPropertyElement(
        object target,
        string propertyName,
        string propertyElementName,
        XElement propertyElement,
        object? codeBehind,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement entry: target={TargetType}, propertyName={PropertyName}, propertyElementName={PropertyElementName}",
            target.GetType().Name, propertyName, propertyElementName);

        if (target is FlowDocument flowDocument &&
            string.Equals(propertyName, nameof(FlowDocument.Blocks), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is FlowDocument, applying Blocks collection property element");
            ApplyTypedCollectionPropertyElement<Block>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => flowDocument.Blocks.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for FlowDocument/Blocks");
            return true;
        }

        if (target is Section section &&
            string.Equals(propertyName, nameof(Section.Blocks), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is Section, applying Blocks collection property element");
            ApplyTypedCollectionPropertyElement<Block>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => section.Blocks.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for Section/Blocks");
            return true;
        }

        if (target is Paragraph paragraph &&
            string.Equals(propertyName, nameof(Paragraph.Inlines), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is Paragraph, applying Inlines collection property element");
            ApplyTypedCollectionPropertyElement<Inline>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => paragraph.Inlines.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for Paragraph/Inlines");
            return true;
        }

        if (target is Span span &&
            string.Equals(propertyName, nameof(Span.Inlines), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is Span, applying Inlines collection property element");
            ApplyTypedCollectionPropertyElement<Inline>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => span.Inlines.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for Span/Inlines");
            return true;
        }

        if (target is InkkSlinger.List list &&
            string.Equals(propertyName, nameof(InkkSlinger.List.Items), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is List, applying Items collection property element");
            ApplyTypedCollectionPropertyElement<ListItem>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => list.Items.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for List/Items");
            return true;
        }

        if (target is ListItem listItem &&
            string.Equals(propertyName, nameof(ListItem.Blocks), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is ListItem, applying Blocks collection property element");
            ApplyTypedCollectionPropertyElement<Block>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => listItem.Blocks.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for ListItem/Blocks");
            return true;
        }

        if (target is Table table &&
            string.Equals(propertyName, nameof(Table.RowGroups), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is Table, applying RowGroups collection property element");
            ApplyTypedCollectionPropertyElement<TableRowGroup>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => table.RowGroups.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for Table/RowGroups");
            return true;
        }

        if (target is TableRowGroup rowGroup &&
            string.Equals(propertyName, nameof(TableRowGroup.Rows), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is TableRowGroup, applying Rows collection property element");
            ApplyTypedCollectionPropertyElement<TableRow>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => rowGroup.Rows.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for TableRowGroup/Rows");
            return true;
        }

        if (target is TableRow row &&
            string.Equals(propertyName, nameof(TableRow.Cells), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is TableRow, applying Cells collection property element");
            ApplyTypedCollectionPropertyElement<TableCell>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => row.Cells.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for TableRow/Cells");
            return true;
        }

        if (target is TableCell cell &&
            string.Equals(propertyName, nameof(TableCell.Blocks), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is TableCell, applying Blocks collection property element");
            ApplyTypedCollectionPropertyElement<Block>(
                propertyElementName,
                propertyElement,
                codeBehind,
                resourceScope,
                item => cell.Blocks.Add(item));
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for TableCell/Blocks");
            return true;
        }

        if (target is RichTextBox richTextBox &&
            string.Equals(propertyName, nameof(RichTextBox.Document), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] Target is RichTextBox, applying Document property element");
            var contentElement = GetSingleChildElementOrThrow(
                propertyElement,
                $"Property element '{propertyElementName}' must contain exactly one child element.",
                propertyElement);
            Log.Debug("[XamlLoader] Document property element has single child: {ChildElementName}", contentElement.Name.LocalName);

            var built = BuildObject(contentElement, codeBehind, target as FrameworkElement ?? resourceScope);
            Log.Debug("[XamlLoader] BuildObject returned: {BuiltType}", built?.GetType().Name ?? "null");

            if (built is not FlowDocument document)
            {
                Log.Warning("[XamlLoader] Built object is not FlowDocument, throwing exception. BuiltType={BuiltType}", built?.GetType().Name ?? "null");
                throw CreateXamlException(
                    $"Element '{contentElement.Name.LocalName}' is not valid inside property element '{propertyElementName}'. Expected '{nameof(FlowDocument)}'.",
                    contentElement);
            }

            richTextBox.Document = document;
            Log.Information("[XamlLoader] RichTextBox.Document assigned successfully");
            Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning true for RichTextBox/Document");
            return true;
        }

        Log.Debug("[XamlLoader] TryApplyRichTextPropertyElement exit: returning false (no matching property)");
        return false;
    }


    private static void ApplyTypedCollectionPropertyElement<TExpected>(
        string propertyElementName,
        XElement propertyElement,
        object? codeBehind,
        FrameworkElement? resourceScope,
        Action<TExpected> addItem)
        where TExpected : class
    {
        Log.Debug("[XamlLoader] ApplyTypedCollectionPropertyElement<{TExpected}> entry: propertyElementName={PropertyElementName}, itemCount={ItemCount}",
            typeof(TExpected).Name, propertyElementName, propertyElement.Elements().Count());

        var itemScope = resourceScope;
        var processedCount = 0;
        foreach (var itemElement in propertyElement.Elements())
        {
            Log.Debug("[XamlLoader] Processing element {Index}: {ElementName}", processedCount, itemElement.Name.LocalName);
            var item = BuildObject(itemElement, codeBehind, itemScope);
            Log.Debug("[XamlLoader] BuildObject returned: {ItemType}", item?.GetType().Name ?? "null");

            if (item is not TExpected typed)
            {
                Log.Warning("[XamlLoader] Item type mismatch. Expected={ExpectedType}, Actual={ActualType}",
                    typeof(TExpected).Name, item?.GetType().Name ?? "null");
                throw CreateXamlException(
                    $"Element '{itemElement.Name.LocalName}' is not valid inside property element '{propertyElementName}'. Expected '{typeof(TExpected).Name}'.",
                    itemElement);
            }

            Log.Debug("[XamlLoader] Adding item {ProcessedCount} to collection", processedCount);
            addItem(typed);
            processedCount++;
        }

        Log.Information("[XamlLoader] ApplyTypedCollectionPropertyElement<{TExpected}> completed: processed {Count} items",
            typeof(TExpected).Name, processedCount);
    }


    private static void ValidateStrictRichTextAttributes(object target, XElement element)
    {
        Log.Debug("[XamlLoader] ValidateStrictRichTextAttributes entry: target={TargetType}", target.GetType().Name);

        if (target is LineBreak)
        {
            Log.Debug("[XamlLoader] Target is LineBreak, validating attributes");
            foreach (var attribute in element.Attributes())
            {
                if (attribute.IsNamespaceDeclaration)
                {
                    Log.Debug("[XamlLoader] Skipping namespace declaration attribute: {AttrName}", attribute.Name.LocalName);
                    continue;
                }

                var isSupportedMetadata =
                    attribute.Name.NamespaceName == XamlNamespace.NamespaceName &&
                    (string.Equals(attribute.Name.LocalName, "Name", StringComparison.Ordinal) ||
                     string.Equals(attribute.Name.LocalName, "Key", StringComparison.Ordinal));

                Log.Debug("[XamlLoader] Attribute {AttrName}: isSupportedMetadata={IsSupported}", attribute.Name.LocalName, isSupportedMetadata);

                if (!isSupportedMetadata)
                {
                    Log.Warning("[XamlLoader] Unsupported attribute on LineBreak: {AttrName}", attribute.Name.LocalName);
                    throw CreateXamlException(
                        $"Attribute '{attribute.Name.LocalName}' is not supported on '{nameof(LineBreak)}'. Only x:Name/x:Key metadata attributes are allowed.",
                        attribute);
                }
            }
        }

        if (target is Hyperlink hyperlink &&
            element.Attribute(nameof(Hyperlink.NavigateUri)) is XAttribute navigateUriAttribute)
        {
            Log.Debug("[XamlLoader] Target is Hyperlink, validating NavigateUri attribute");
            var rawValue = navigateUriAttribute.Value;
            Log.Debug("[XamlLoader] NavigateUri raw value: {RawValue}", rawValue);

            if (string.IsNullOrWhiteSpace(rawValue))
            {
                Log.Warning("[XamlLoader] NavigateUri is null or whitespace");
                throw CreateXamlException(
                    $"Attribute '{nameof(Hyperlink.NavigateUri)}' on '{nameof(Hyperlink)}' must be a non-empty URI string.",
                    navigateUriAttribute);
            }

            if (!Uri.TryCreate(rawValue.Trim(), UriKind.RelativeOrAbsolute, out _))
            {
                Log.Warning("[XamlLoader] NavigateUri is not a valid URI: {RawValue}", rawValue);
                throw CreateXamlException(
                    $"Attribute '{nameof(Hyperlink.NavigateUri)}' on '{nameof(Hyperlink)}' is not a valid URI.",
                    navigateUriAttribute);
            }

            hyperlink.NavigateUri = rawValue.Trim();
            Log.Debug("[XamlLoader] Hyperlink.NavigateUri set successfully");
        }

        if (target is TableCell)
        {
            Log.Debug("[XamlLoader] Target is TableCell, validating RowSpan and ColumnSpan attributes");
            ValidatePositiveIntegerAttribute(element, nameof(TableCell.RowSpan));
            ValidatePositiveIntegerAttribute(element, nameof(TableCell.ColumnSpan));
        }

        Log.Debug("[XamlLoader] ValidateStrictRichTextAttributes exit");
    }


    private static void ValidatePositiveIntegerAttribute(XElement element, string attributeName)
    {
        Log.Debug("[XamlLoader] ValidatePositiveIntegerAttribute entry: element={ElementName}, attributeName={AttributeName}",
            element.Name.LocalName, attributeName);

        var attribute = element.Attribute(attributeName);
        if (attribute == null)
        {
            Log.Debug("[XamlLoader] Attribute {AttributeName} not found on {ElementName}, skipping validation", attributeName, element.Name.LocalName);
            return;
        }

        Log.Debug("[XamlLoader] Attribute {AttributeName} value: {Value}", attributeName, attribute.Value);

        if (!int.TryParse(attribute.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
        {
            Log.Warning("[XamlLoader] Attribute {AttributeName} value '{Value}' is not a positive integer. Parsed={Parsed}", attributeName, attribute.Value, parsed);
            throw CreateXamlException(
                $"Attribute '{attributeName}' on '{element.Name.LocalName}' must be an integer greater than zero.",
                attribute);
        }

        Log.Debug("[XamlLoader] ValidatePositiveIntegerAttribute exit: {AttributeName}={Parsed} is valid", attributeName, parsed);
    }


    private static bool TryApplyRichTextObjectChildren(object target, XElement element, object? codeBehind, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyRichTextObjectChildren entry: target={TargetType}", target.GetType().Name);

        if (target is not FlowDocument &&
            target is not Section &&
            target is not Paragraph &&
            target is not Span &&
            target is not InkkSlinger.List &&
            target is not ListItem &&
            target is not Table &&
            target is not TableRowGroup &&
            target is not TableRow &&
            target is not TableCell &&
            target is not Run &&
            target is not LineBreak)
        {
            Log.Debug("[XamlLoader] Target type {TargetType} is not a valid RichText container, returning false", target.GetType().Name);
            return false;
        }

        Log.Debug("[XamlLoader] Target is valid RichText container, processing {ChildCount} child elements", element.Elements().Count());

        var childIndex = 0;
        foreach (var child in element.Elements())
        {
            Log.Debug("[XamlLoader] Processing child {ChildIndex}: {ChildName}", childIndex, child.Name.LocalName);

            if (TryApplyPropertyElement(target, child, codeBehind, resourceScope))
            {
                Log.Debug("[XamlLoader] Child {ChildIndex} applied as property element, continuing", childIndex);
                continue;
            }

            if (target is FlowDocument flowDocument)
            {
                Log.Debug("[XamlLoader] Target is FlowDocument, adding child as Block");
                var built = BuildRichTextDirectChild<Block>(target, child, codeBehind, resourceScope);
                flowDocument.Blocks.Add(built);
                Log.Debug("[XamlLoader] Added Block to FlowDocument.Blocks");
                childIndex++;
                continue;
            }

            if (target is Section section)
            {
                Log.Debug("[XamlLoader] Target is Section, adding child as Block");
                var built = BuildRichTextDirectChild<Block>(target, child, codeBehind, resourceScope);
                section.Blocks.Add(built);
                Log.Debug("[XamlLoader] Added Block to Section.Blocks");
                childIndex++;
                continue;
            }

            if (target is Paragraph paragraph)
            {
                Log.Debug("[XamlLoader] Target is Paragraph, adding child as Inline");
                var built = BuildRichTextDirectChild<Inline>(target, child, codeBehind, resourceScope);
                paragraph.Inlines.Add(built);
                Log.Debug("[XamlLoader] Added Inline to Paragraph.Inlines");
                childIndex++;
                continue;
            }

            if (target is Span span)
            {
                Log.Debug("[XamlLoader] Target is Span, adding child as Inline");
                var built = BuildRichTextDirectChild<Inline>(target, child, codeBehind, resourceScope);
                span.Inlines.Add(built);
                Log.Debug("[XamlLoader] Added Inline to Span.Inlines");
                childIndex++;
                continue;
            }

            if (target is InkkSlinger.List list)
            {
                Log.Debug("[XamlLoader] Target is List, adding child as ListItem");
                var built = BuildRichTextDirectChild<ListItem>(target, child, codeBehind, resourceScope);
                list.Items.Add(built);
                Log.Debug("[XamlLoader] Added ListItem to List.Items");
                childIndex++;
                continue;
            }

            if (target is ListItem listItem)
            {
                Log.Debug("[XamlLoader] Target is ListItem, adding child as Block");
                var built = BuildRichTextDirectChild<Block>(target, child, codeBehind, resourceScope);
                listItem.Blocks.Add(built);
                Log.Debug("[XamlLoader] Added Block to ListItem.Blocks");
                childIndex++;
                continue;
            }

            if (target is Table table)
            {
                Log.Debug("[XamlLoader] Target is Table, adding child as TableRowGroup");
                var built = BuildRichTextDirectChild<TableRowGroup>(target, child, codeBehind, resourceScope);
                table.RowGroups.Add(built);
                Log.Debug("[XamlLoader] Added TableRowGroup to Table.RowGroups");
                childIndex++;
                continue;
            }

            if (target is TableRowGroup rowGroup)
            {
                Log.Debug("[XamlLoader] Target is TableRowGroup, adding child as TableRow");
                var built = BuildRichTextDirectChild<TableRow>(target, child, codeBehind, resourceScope);
                rowGroup.Rows.Add(built);
                Log.Debug("[XamlLoader] Added TableRow to TableRowGroup.Rows");
                childIndex++;
                continue;
            }

            if (target is TableRow row)
            {
                Log.Debug("[XamlLoader] Target is TableRow, adding child as TableCell");
                var built = BuildRichTextDirectChild<TableCell>(target, child, codeBehind, resourceScope);
                row.Cells.Add(built);
                Log.Debug("[XamlLoader] Added TableCell to TableRow.Cells");
                childIndex++;
                continue;
            }

            if (target is TableCell cell)
            {
                Log.Debug("[XamlLoader] Target is TableCell, adding child as Block");
                var built = BuildRichTextDirectChild<Block>(target, child, codeBehind, resourceScope);
                cell.Blocks.Add(built);
                Log.Debug("[XamlLoader] Added Block to TableCell.Blocks");
                childIndex++;
                continue;
            }

            if (target is Run)
            {
                Log.Warning("[XamlLoader] Run element cannot contain child elements, throwing exception");
                throw CreateXamlException($"Element '{nameof(Run)}' cannot contain child elements.", child);
            }

            if (target is LineBreak)
            {
                Log.Warning("[XamlLoader] LineBreak element cannot contain child elements, throwing exception");
                throw CreateXamlException($"Element '{nameof(LineBreak)}' cannot contain child elements.", child);
            }

            childIndex++;
        }

        Log.Information("[XamlLoader] TryApplyRichTextObjectChildren exit: returning true, processed {ChildCount} children", childIndex);
        return true;
    }


    private static TExpected BuildRichTextDirectChild<TExpected>(
        object parent,
        XElement child,
        object? codeBehind,
        FrameworkElement? resourceScope)
        where TExpected : class
    {
        Log.Debug("[XamlLoader] BuildRichTextDirectChild<{TExpected}> entry: parent={ParentType}, child={ChildName}",
            typeof(TExpected).Name, parent.GetType().Name, child.Name.LocalName);

        var built = BuildObject(child, codeBehind, resourceScope);
        Log.Debug("[XamlLoader] BuildObject returned: {BuiltType}", built?.GetType().Name ?? "null");

        if (built is TExpected typed)
        {
            Log.Debug("[XamlLoader] BuildRichTextDirectChild<{TExpected}> exit: returning typed object", typeof(TExpected).Name);
            return typed;
        }

        Log.Warning("[XamlLoader] BuildRichTextDirectChild type mismatch. Expected={ExpectedType}, Actual={ActualType}",
            typeof(TExpected).Name, built?.GetType().Name ?? "null");
        throw CreateXamlException(
            $"Element '{child.Name.LocalName}' is not valid inside '{parent.GetType().Name}'. Expected '{typeof(TExpected).Name}'.",
            child);
    }


}