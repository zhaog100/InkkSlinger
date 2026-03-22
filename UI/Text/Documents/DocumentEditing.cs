using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public interface IDocumentUndoUnit
{
    void Undo();

    void Redo();
}

public enum GroupingPolicy
{
    TypingBurst,
    DeletionBurst,
    FormatBurst,
    StructuralAtomic
}

public readonly record struct DocumentEditContext(
    int CaretBefore,
    int CaretAfter,
    int SelectionStartBefore,
    int SelectionLengthBefore,
    int SelectionStartAfter,
    int SelectionLengthAfter,
    string CommandType);

public sealed class DocumentUndoManager
{
    private static readonly TimeSpan TypingCoalesceWindow = TimeSpan.FromMilliseconds(400);
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentUndoManager>();
    private readonly Stack<IDocumentUndoUnit> _undo = [];
    private readonly Stack<IDocumentUndoUnit> _redo = [];
    private bool _isUndoEnabled = true;
    private int _undoLimit = -1;

    public bool IsUndoEnabled
    {
        get => _isUndoEnabled;
        set
        {
            if (_isUndoEnabled == value)
            {
                Log.Debug("[DocumentUndoManager] IsUndoEnabled unchanged, value={Value}", value);
                return;
            }

            _isUndoEnabled = value;
            Log.Information("[DocumentUndoManager] IsUndoEnabled changed to {IsUndoEnabled}", value);
            if (!value)
            {
                Log.Debug("[DocumentUndoManager] IsUndoEnabled=false, clearing undo and redo stacks");
                _undo.Clear();
                _redo.Clear();
            }
        }
    }

    public int UndoLimit
    {
        get => _undoLimit;
        set
        {
            if (value < -1)
            {
                Log.Warning("[DocumentUndoManager] UndoLimit rejected, value={Value} is less than -1", value);
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            if (_undoLimit == value)
            {
                Log.Debug("[DocumentUndoManager] UndoLimit unchanged, value={Value}", value);
                return;
            }

            _undoLimit = value;
            Log.Information("[DocumentUndoManager] UndoLimit changed to {UndoLimit}", value);
            TrimUndoStackToLimit();
            if (_undoLimit == 0)
            {
                Log.Debug("[DocumentUndoManager] UndoLimit=0, clearing redo stack");
                _redo.Clear();
            }
        }
    }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public int UndoDepth => _undo.Count;

    public int RedoDepth => _redo.Count;

    public int UndoOperationCount => CountOperations(_undo);

    public int RedoOperationCount => CountOperations(_redo);

    public void Push(IDocumentUndoUnit unit)
    {
        Log.Debug("[DocumentUndoManager] Push called with unit={UnitType}", unit?.GetType().Name ?? "null");
        ArgumentNullException.ThrowIfNull(unit);
        if (!_isUndoEnabled || _undoLimit == 0)
        {
            Log.Debug("[DocumentUndoManager] Push skipped, IsUndoEnabled={IsUndoEnabled}, UndoLimit={UndoLimit}", _isUndoEnabled, _undoLimit);
            _redo.Clear();
            return;
        }

        if (unit is DocumentOperationUndoUnit incoming &&
            _undo.TryPeek(out var top) &&
            top is DocumentOperationUndoUnit previous &&
            previous.TryCoalesceWith(incoming, TypingCoalesceWindow))
        {
            Log.Debug("[DocumentUndoManager] Push coalesced with previous operation");
            _redo.Clear();
            TrimUndoStackToLimit();
            return;
        }

        _undo.Push(unit);
        _redo.Clear();
        Log.Information("[DocumentUndoManager] Push added unit, undoStackDepth={UndoDepth}", _undo.Count);
        TrimUndoStackToLimit();
    }

    public bool Undo()
    {
        Log.Debug("[DocumentUndoManager] Undo called, IsUndoEnabled={IsUndoEnabled}, UndoDepth={UndoDepth}", _isUndoEnabled, _undo.Count);
        if (!_isUndoEnabled || _undo.Count == 0)
        {
            Log.Warning("[DocumentUndoManager] Undo cannot proceed, IsUndoEnabled={IsUndoEnabled}, UndoDepth={UndoDepth}", _isUndoEnabled, _undo.Count);
            return false;
        }

        var unit = _undo.Pop();
        Log.Information("[DocumentUndoManager] Undo popping unit {UnitType}, remainingUndoDepth={UndoDepth}", unit.GetType().Name, _undo.Count);
        unit.Undo();
        _redo.Push(unit);
        Log.Debug("[DocumentUndoManager] Undo completed, RedoDepth={RedoDepth}", _redo.Count);
        return true;
    }

    public bool Redo()
    {
        Log.Debug("[DocumentUndoManager] Redo called, IsUndoEnabled={IsUndoEnabled}, RedoDepth={RedoDepth}", _isUndoEnabled, _redo.Count);
        if (!_isUndoEnabled || _redo.Count == 0)
        {
            Log.Warning("[DocumentUndoManager] Redo cannot proceed, IsUndoEnabled={IsUndoEnabled}, RedoDepth={RedoDepth}", _isUndoEnabled, _redo.Count);
            return false;
        }

        var unit = _redo.Pop();
        Log.Information("[DocumentUndoManager] Redo popping unit {UnitType}, remainingRedoDepth={RedoDepth}", unit.GetType().Name, _redo.Count);
        unit.Redo();
        _undo.Push(unit);
        Log.Debug("[DocumentUndoManager] Redo completed, UndoDepth={UndoDepth}", _undo.Count);
        return true;
    }

    private static int CountOperations(IEnumerable<IDocumentUndoUnit> units)
    {
        Log.Debug("[DocumentUndoManager] CountOperations enumerating units");
        var total = 0;
        foreach (var unit in units)
        {
            if (unit is DocumentOperationUndoUnit operationUnit)
            {
                total += operationUnit.OperationCount;
                Log.Debug("[DocumentUndoManager] CountOperations found DocumentOperationUndoUnit with {OperationCount} operations", operationUnit.OperationCount);
            }
            else
            {
                total++;
                Log.Debug("[DocumentUndoManager] CountOperations found simple undo unit, total={Total}", total);
            }
        }

        Log.Debug("[DocumentUndoManager] CountOperations completed, total={Total}", total);
        return total;
    }

    private void TrimUndoStackToLimit()
    {
        Log.Debug("[DocumentUndoManager] TrimUndoStackToLimit called, UndoLimit={UndoLimit}, UndoCount={UndoCount}", _undoLimit, _undo.Count);
        if (_undoLimit < 0 || _undo.Count <= _undoLimit)
        {
            Log.Debug("[DocumentUndoManager] TrimUndoStackToLimit early exit, UndoLimit={UndoLimit}, UndoCount={UndoCount}", _undoLimit, _undo.Count);
            return;
        }

        var newestFirst = _undo.ToArray();
        var keepCount = Math.Max(0, _undoLimit);
        Log.Debug("[DocumentUndoManager] TrimUndoStackToLimit trimming from {Count} to {KeepCount}", _undo.Count, keepCount);
        _undo.Clear();
        for (var i = keepCount - 1; i >= 0; i--)
        {
            _undo.Push(newestFirst[i]);
        }
        Log.Information("[DocumentUndoManager] TrimUndoStackToLimit completed, newUndoCount={UndoCount}", _undo.Count);
    }
}

public sealed class DocumentEditSession
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentEditSession>();
    private readonly FlowDocument _document;
    private readonly DocumentUndoManager _undoManager;
    private readonly List<IDocumentOperation> _operations = [];
    private string? _fallbackBeforeXml;
    private bool _fallbackRequested;
    private bool _isTransactionOpen;
    private string _reason = string.Empty;
    private GroupingPolicy _policy = GroupingPolicy.StructuralAtomic;
    private DocumentEditContext _context;

    public DocumentEditSession(FlowDocument document, DocumentUndoManager undoManager)
    {
        Log.Debug("[DocumentEditSession] Constructor called with document={HasDocument}, undoManager={HasUndoManager}",
            document != null, undoManager != null);
        _document = document ?? throw new ArgumentNullException(nameof(document));
        _undoManager = undoManager ?? throw new ArgumentNullException(nameof(undoManager));
        Log.Information("[DocumentEditSession] DocumentEditSession created");
    }

    public bool IsTransactionOpen => _isTransactionOpen;

    public void BeginTransaction(string reason, GroupingPolicy policy, DocumentEditContext context)
    {
        Log.Debug("[DocumentEditSession] BeginTransaction called with reason={Reason}, policy={Policy}, context={Context}", reason, policy, context);
        if (_isTransactionOpen)
        {
            Log.Error("[DocumentEditSession] BeginTransaction failed, transaction already open");
            throw new InvalidOperationException("A transaction is already open.");
        }

        _operations.Clear();
        _fallbackBeforeXml = null;
        _fallbackRequested = false;
        _reason = reason ?? string.Empty;
        _policy = policy;
        _context = context;
        _isTransactionOpen = true;
        Log.Information("[DocumentEditSession] Transaction begun, reason={Reason}, policy={Policy}", _reason, _policy);
    }

    public void ApplyOperation(IDocumentOperation operation)
    {
        Log.Debug("[DocumentEditSession] ApplyOperation called with operation={OperationType}", operation?.GetType().Name ?? "null");
        EnsureTransactionOpen();
        ArgumentNullException.ThrowIfNull(operation);
        EnsureFallbackCaptureIfNeeded(operation);
        operation.Apply(_document);
        _operations.Add(operation);
        Log.Debug("[DocumentEditSession] ApplyOperation added, operationCount={OperationCount}", _operations.Count);
    }

    public void AddOperation(IDocumentOperation operation)
    {
        Log.Debug("[DocumentEditSession] AddOperation called with operation={OperationType}", operation?.GetType().Name ?? "null");
        EnsureTransactionOpen();
        ArgumentNullException.ThrowIfNull(operation);
        EnsureFallbackCaptureIfNeeded(operation);
        _operations.Add(operation);
        Log.Debug("[DocumentEditSession] AddOperation added, operationCount={OperationCount}", _operations.Count);
    }

    public void CommitTransaction()
    {
        Log.Debug("[DocumentEditSession] CommitTransaction called, operationCount={OperationCount}", _operations.Count);
        EnsureTransactionOpen();
        if (_operations.Count == 0)
        {
            Log.Warning("[DocumentEditSession] CommitTransaction with no operations, rolling back");
            Reset();
            return;
        }

        var fallbackAfter = _fallbackRequested ? FlowDocumentSerializer.Serialize(_document) : null;
        Log.Debug("[DocumentEditSession] CommitTransaction creating undo unit, fallbackRequested={FallbackRequested}", _fallbackRequested);
        _undoManager.Push(
            new DocumentOperationUndoUnit(
                _document,
                _operations.ToArray(),
                _reason,
                _policy,
                _context,
                DateTime.UtcNow,
                _fallbackBeforeXml,
                fallbackAfter));
        Log.Information("[DocumentEditSession] CommitTransaction completed, reason={Reason}, operationCount={OperationCount}", _reason, _operations.Count);
        Reset();
    }

    public void RollbackTransaction()
    {
        Log.Debug("[DocumentEditSession] RollbackTransaction called, operationCount={OperationCount}", _operations.Count);
        EnsureTransactionOpen();
        for (var index = _operations.Count - 1; index >= 0; index--)
        {
            Log.Debug("[DocumentEditSession] RollbackTransaction reverting operation {Index} of {Total}", index + 1, _operations.Count);
            _operations[index].Revert(_document);
        }

        Log.Information("[DocumentEditSession] RollbackTransaction completed");
        Reset();
    }

    private void EnsureFallbackCaptureIfNeeded(IDocumentOperation operation)
    {
        Log.Debug("[DocumentEditSession] EnsureFallbackCaptureIfNeeded called with operation={OperationType}", operation?.GetType().Name ?? "null");
        if (operation is IDeterministicDocumentOperation)
        {
            Log.Debug("[DocumentEditSession] EnsureFallbackCaptureIfNeeded skipping, operation is deterministic");
            return;
        }

        if (!_fallbackRequested)
        {
            Log.Information("[DocumentEditSession] EnsureFallbackCaptureIfNeeded capturing fallback snapshot");
            _fallbackBeforeXml = FlowDocumentSerializer.Serialize(_document);
            _fallbackRequested = true;
        }
    }

    private void EnsureTransactionOpen()
    {
        if (!_isTransactionOpen)
        {
            Log.Error("[DocumentEditSession] EnsureTransactionOpen failed, no active transaction");
            throw new InvalidOperationException("No active document transaction.");
        }
    }

    private void Reset()
    {
        Log.Debug("[DocumentEditSession] Reset called");
        _operations.Clear();
        _fallbackBeforeXml = null;
        _fallbackRequested = false;
        _isTransactionOpen = false;
        _reason = string.Empty;
        _policy = GroupingPolicy.StructuralAtomic;
        _context = default;
        Log.Debug("[DocumentEditSession] Reset completed, IsTransactionOpen={IsTransactionOpen}", _isTransactionOpen);
    }
}

internal sealed class DocumentOperationUndoUnit : IDocumentUndoUnit
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentOperationUndoUnit>();
    private readonly FlowDocument _target;
    private readonly IDocumentOperation[] _operations;
    private readonly string? _fallbackBeforeXml;
    private readonly string? _fallbackAfterXml;

    public DocumentOperationUndoUnit(
        FlowDocument target,
        IDocumentOperation[] operations,
        string reason,
        GroupingPolicy policy,
        DocumentEditContext context,
        DateTime timestampUtc,
        string? fallbackBeforeXml,
        string? fallbackAfterXml)
    {
        Log.Debug("[DocumentOperationUndoUnit] Constructor called with target={HasTarget}, operationCount={OperationCount}, reason={Reason}",
            target != null, operations?.Length ?? 0, reason);
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _operations = operations ?? throw new ArgumentNullException(nameof(operations));
        Reason = reason ?? string.Empty;
        Policy = policy;
        Context = context;
        TimestampUtc = timestampUtc;
        _fallbackBeforeXml = fallbackBeforeXml;
        _fallbackAfterXml = fallbackAfterXml;
        Log.Information("[DocumentOperationUndoUnit] DocumentOperationUndoUnit created, reason={Reason}, policy={Policy}, operationCount={OperationCount}",
            Reason, Policy, _operations.Length);
    }

    public string Reason { get; private set; }

    public GroupingPolicy Policy { get; private set; }

    public DocumentEditContext Context { get; private set; }

    public DateTime TimestampUtc { get; private set; }

    public int OperationCount => _operations.Length;

    public bool TryCoalesceWith(DocumentOperationUndoUnit incoming, TimeSpan window)
    {
        Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith called with incoming={IncomingReason}, window={Window}", incoming?.Reason, window);
        ArgumentNullException.ThrowIfNull(incoming);
        if (Policy != incoming.Policy || Policy == GroupingPolicy.StructuralAtomic)
        {
            Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith early exit, Policy={Policy} mismatch or StructuralAtomic", Policy);
            return false;
        }

        if (!string.Equals(Context.CommandType, incoming.Context.CommandType, StringComparison.Ordinal))
        {
            Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith early exit, CommandType mismatch");
            return false;
        }

        if (incoming.TimestampUtc - TimestampUtc > window)
        {
            Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith early exit, timestamp gap {Gap} exceeds window {Window}", incoming.TimestampUtc - TimestampUtc, window);
            return false;
        }

        if (Context.SelectionLengthAfter != incoming.Context.SelectionLengthBefore ||
            Context.SelectionStartAfter != incoming.Context.SelectionStartBefore ||
            Context.CaretAfter != incoming.Context.CaretBefore)
        {
            Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith early exit, selection/caret mismatch");
            return false;
        }

        if (_operations.Length != 1 || incoming._operations.Length != 1 ||
            _operations[0] is not ReplaceTextOperation first ||
            incoming._operations[0] is not ReplaceTextOperation second)
        {
            Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith early exit, not single ReplaceTextOperation");
            return false;
        }

        if (!first.TryCoalesce(second, Policy, out var merged))
        {
            Log.Debug("[DocumentOperationUndoUnit] TryCoalesceWith early exit, TryCoalesce returned false");
            return false;
        }

        _operations[0] = merged;
        Context = incoming.Context;
        TimestampUtc = incoming.TimestampUtc;
        Reason = incoming.Reason;
        Log.Information("[DocumentOperationUndoUnit] TryCoalesceWith succeeded, merged operation");
        return true;
    }

    public void Undo()
    {
        Log.Debug("[DocumentOperationUndoUnit] Undo called, operationCount={OperationCount}, hasFallback={HasFallback}", _operations.Length, _fallbackBeforeXml != null);
        try
        {
            for (var index = _operations.Length - 1; index >= 0; index--)
            {
                Log.Debug("[DocumentOperationUndoUnit] Undo reverting operation {Index} of {Total}", index + 1, _operations.Length);
                _operations[index].Revert(_target);
            }
            Log.Information("[DocumentOperationUndoUnit] Undo completed successfully");
        }
        catch when (_fallbackBeforeXml != null)
        {
            Log.Warning("[DocumentOperationUndoUnit] Undo failed, reverting to fallback snapshot");
            DocumentEditing.RehydrateFromSerializedSnapshot(_target, _fallbackBeforeXml);
        }
    }

    public void Redo()
    {
        Log.Debug("[DocumentOperationUndoUnit] Redo called, operationCount={OperationCount}, hasFallback={HasFallback}", _operations.Length, _fallbackAfterXml != null);
        try
        {
            for (var index = 0; index < _operations.Length; index++)
            {
                Log.Debug("[DocumentOperationUndoUnit] Redo applying operation {Index} of {Total}", index + 1, _operations.Length);
                _operations[index].Apply(_target);
            }
            Log.Information("[DocumentOperationUndoUnit] Redo completed successfully");
        }
        catch when (_fallbackAfterXml != null)
        {
            Log.Warning("[DocumentOperationUndoUnit] Redo failed, reverting to fallback snapshot");
            DocumentEditing.RehydrateFromSerializedSnapshot(_target, _fallbackAfterXml);
        }
    }
}

public static class DocumentEditing
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DocumentEditing));
    public static string GetText(FlowDocument document)
    {
        Log.Debug("[DocumentEditing] GetText called");
        var result = GetLogicalText(document);
        Log.Debug("[DocumentEditing] GetText returning text of length {Length}", result.Length);
        return result;
    }

    public static void ReplaceAllText(FlowDocument document, string? text, DocumentUndoManager? undoManager = null)
    {
        Log.Debug("[DocumentEditing] ReplaceAllText called with text length={TextLength}, hasUndoManager={HasUndoManager}",
            text?.Length ?? 0, undoManager != null);
        ArgumentNullException.ThrowIfNull(document);
        var replacement = NormalizeLogicalNewlines(text);
        if (undoManager == null)
        {
            Log.Information("[DocumentEditing] ReplaceAllText without undo manager, setting text directly");
            FlowDocumentPlainText.SetText(document, replacement);
            return;
        }

        var beforeDocument = CloneDocument(document);
        var beforePayload = GetText(document);
        FlowDocumentPlainText.SetText(document, replacement);
        var afterDocument = CloneDocument(document);
        var session = new DocumentEditSession(document, undoManager);
        session.BeginTransaction(
            "ReplaceAllText",
            GroupingPolicy.StructuralAtomic,
            new DocumentEditContext(0, replacement.Length, 0, beforePayload.Length, 0, 0, "ReplaceAllText"));
        session.AddOperation(new ReplaceDocumentOperation("Document", beforePayload, replacement, beforeDocument, afterDocument));
        session.CommitTransaction();
        Log.Information("[DocumentEditing] ReplaceAllText completed with undo support");
    }

    public static void ReplaceTextRange(
        FlowDocument document,
        int start,
        int length,
        string? replacement,
        DocumentEditSession? session = null)
    {
        Log.Debug("[DocumentEditing] ReplaceTextRange called with start={Start}, length={Length}, replacement length={ReplacementLength}, hasSession={HasSession}",
            start, length, replacement?.Length ?? 0, session != null);
        ArgumentNullException.ThrowIfNull(document);
        var content = GetText(document);
        var clampedStart = Math.Clamp(start, 0, content.Length);
        var clampedLength = Math.Clamp(length, 0, content.Length - clampedStart);
        if (clampedStart != start || clampedLength != length)
        {
            Log.Warning("[DocumentEditing] ReplaceTextRange clamped start={OriginalStart}->{ClampedStart}, length={OriginalLength}->{ClampedLength}",
                start, clampedStart, length, clampedLength);
        }
        var removedText = content.Substring(clampedStart, clampedLength);
        var insertText = NormalizeLogicalNewlines(replacement);

        if (removedText.Length == 0 && insertText.Length == 0)
        {
            Log.Debug("[DocumentEditing] ReplaceTextRange early exit, no changes");
            return;
        }

        var operation = new ReplaceTextOperation(clampedStart, removedText, insertText);
        if (session == null)
        {
            Log.Debug("[DocumentEditing] ReplaceTextRange applying directly");
            operation.Apply(document);
            return;
        }

        session.ApplyOperation(operation);
        Log.Debug("[DocumentEditing] ReplaceTextRange added to session");
    }

    public static void InsertTextAt(FlowDocument document, int offset, string? text, DocumentUndoManager? undoManager = null)
    {
        Log.Debug("[DocumentEditing] InsertTextAt called with offset={Offset}, text length={TextLength}, hasUndoManager={HasUndoManager}",
            offset, text?.Length ?? 0, undoManager != null);
        ArgumentNullException.ThrowIfNull(document);
        var insert = text ?? string.Empty;
        if (insert.Length == 0)
        {
            Log.Debug("[DocumentEditing] InsertTextAt early exit, empty text");
            return;
        }

        if (undoManager == null)
        {
            Log.Debug("[DocumentEditing] InsertTextAt without undo manager");
            ReplaceTextRange(document, offset, 0, insert);
            return;
        }

        var session = new DocumentEditSession(document, undoManager);
        var clamped = Math.Clamp(offset, 0, GetText(document).Length);
        if (clamped != offset)
        {
            Log.Warning("[DocumentEditing] InsertTextAt clamped offset={OriginalOffset}->{ClampedOffset}", offset, clamped);
        }
        session.BeginTransaction(
            "InsertText",
            GroupingPolicy.TypingBurst,
            new DocumentEditContext(clamped, clamped + insert.Length, clamped, 0, clamped + insert.Length, 0, "InsertText"));
        ReplaceTextRange(document, clamped, 0, insert, session);
        session.CommitTransaction();
        Log.Information("[DocumentEditing] InsertTextAt completed at offset={Clamped}", clamped);
    }

    public static void DeleteRange(FlowDocument document, int start, int length, DocumentUndoManager? undoManager = null)
    {
        Log.Debug("[DocumentEditing] DeleteRange called with start={Start}, length={Length}, hasUndoManager={HasUndoManager}",
            start, length, undoManager != null);
        ArgumentNullException.ThrowIfNull(document);
        if (length <= 0)
        {
            Log.Debug("[DocumentEditing] DeleteRange early exit, length={Length} <= 0", length);
            return;
        }

        if (undoManager == null)
        {
            Log.Debug("[DocumentEditing] DeleteRange without undo manager");
            ReplaceTextRange(document, start, length, string.Empty);
            return;
        }

        var current = GetText(document);
        var clampedStart = Math.Clamp(start, 0, current.Length);
        var clampedLength = Math.Clamp(length, 0, current.Length - clampedStart);
        if (clampedStart != start || clampedLength != length)
        {
            Log.Warning("[DocumentEditing] DeleteRange clamped start={OriginalStart}->{ClampedStart}, length={OriginalLength}->{ClampedLength}",
                start, clampedStart, length, clampedLength);
        }
        if (clampedLength == 0)
        {
            Log.Debug("[DocumentEditing] DeleteRange early exit after clamping, clampedLength=0");
            return;
        }

        var session = new DocumentEditSession(document, undoManager);
        session.BeginTransaction(
            "DeleteRange",
            GroupingPolicy.StructuralAtomic,
            new DocumentEditContext(clampedStart + clampedLength, clampedStart, clampedStart, clampedLength, clampedStart, 0, "DeleteRange"));
        ReplaceTextRange(document, clampedStart, clampedLength, string.Empty, session);
        session.CommitTransaction();
        Log.Information("[DocumentEditing] DeleteRange completed, deleted {Length} characters at {Start}", clampedLength, clampedStart);
    }

    internal static string ReadTextRange(FlowDocument document, int start, int length)
    {
        Log.Debug("[DocumentEditing] ReadTextRange called with start={Start}, length={Length}", start, length);
        ArgumentNullException.ThrowIfNull(document);
        var content = GetText(document);
        var clampedStart = Math.Clamp(start, 0, content.Length);
        var clampedLength = Math.Clamp(length, 0, content.Length - clampedStart);
        if (clampedStart != start || clampedLength != length)
        {
            Log.Warning("[DocumentEditing] ReadTextRange clamped start={OriginalStart}->{ClampedStart}, length={OriginalLength}->{ClampedLength}",
                start, clampedStart, length, clampedLength);
        }
        var result = content.Substring(clampedStart, clampedLength);
        Log.Debug("[DocumentEditing] ReadTextRange returning text of length {Length}", result.Length);
        return result;
    }

    internal static void ApplyTextReplacement(FlowDocument document, int start, int length, string? replacement)
    {
        Log.Debug("[DocumentEditing] ApplyTextReplacement called with start={Start}, length={Length}, replacement length={ReplacementLength}",
            start, length, replacement?.Length ?? 0);
        ArgumentNullException.ThrowIfNull(document);
        var content = GetText(document);
        var clampedStart = Math.Clamp(start, 0, content.Length);
        var clampedLength = Math.Clamp(length, 0, content.Length - clampedStart);
        if (clampedStart != start || clampedLength != length)
        {
            Log.Warning("[DocumentEditing] ApplyTextReplacement clamped start={OriginalStart}->{ClampedStart}, length={OriginalLength}->{ClampedLength}",
                start, clampedStart, length, clampedLength);
        }
        var next = content.Remove(clampedStart, clampedLength).Insert(clampedStart, NormalizeLogicalNewlines(replacement));
        FlowDocumentPlainText.SetText(document, next);
        Log.Debug("[DocumentEditing] ApplyTextReplacement completed");
    }

    internal static void RehydrateFromSerializedSnapshot(FlowDocument target, string xml)
    {
        Log.Debug("[DocumentEditing] RehydrateFromSerializedSnapshot called with xml length={XmlLength}", xml?.Length ?? 0);
        var snapshot = FlowDocumentSerializer.Deserialize(xml);
        ReplaceDocumentContent(target, snapshot);
        Log.Information("[DocumentEditing] RehydrateFromSerializedSnapshot completed");
    }

    internal static void ReplaceDocumentContent(FlowDocument target, FlowDocument source)
    {
        Log.Debug("[DocumentEditing] ReplaceDocumentContent called, source block count={BlockCount}", source.Blocks.Count);
        target.Blocks.Clear();
        foreach (var block in source.Blocks)
        {
            Log.Debug("[DocumentEditing] ReplaceDocumentContent cloning block {BlockType}", block.GetType().Name);
            target.Blocks.Add(CloneBlock(block));
        }

        if (target.Blocks.Count == 0)
        {
            Log.Debug("[DocumentEditing] ReplaceDocumentContent adding empty paragraph");
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(new Run(string.Empty));
            target.Blocks.Add(paragraph);
        }
        Log.Information("[DocumentEditing] ReplaceDocumentContent completed with {BlockCount} blocks", target.Blocks.Count);
    }

    internal static FlowDocument CloneDocument(FlowDocument source)
    {
        Log.Debug("[DocumentEditing] CloneDocument called, source block count={BlockCount}", source.Blocks.Count);
        ArgumentNullException.ThrowIfNull(source);
        var clone = new FlowDocument();
        foreach (var block in source.Blocks)
        {
            Log.Debug("[DocumentEditing] CloneDocument cloning block {BlockType}", block.GetType().Name);
            clone.Blocks.Add(CloneBlock(block));
        }

        if (clone.Blocks.Count == 0)
        {
            Log.Debug("[DocumentEditing] CloneDocument adding empty paragraph");
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(new Run(string.Empty));
            clone.Blocks.Add(paragraph);
        }

        Log.Debug("[DocumentEditing] CloneDocument completed with {BlockCount} blocks", clone.Blocks.Count);
        return clone;
    }

    private static Block CloneBlock(Block block)
    {
        Log.Debug("[DocumentEditing] CloneBlock called for {BlockType}", block.GetType().Name);
        switch (block)
        {
            case Paragraph paragraph:
                var clonedParagraph = new Paragraph();
                foreach (var inline in paragraph.Inlines)
                {
                    clonedParagraph.Inlines.Add(CloneInline(inline));
                }

                if (clonedParagraph.Inlines.Count == 0)
                {
                    clonedParagraph.Inlines.Add(new Run(string.Empty));
                }

                return clonedParagraph;
            case Section section:
                var clonedSection = new Section();
                foreach (var nested in section.Blocks)
                {
                    clonedSection.Blocks.Add(CloneBlock(nested));
                }

                return clonedSection;
            case BlockUIContainer blockUiContainer:
                return new BlockUIContainer
                {
                    Child = blockUiContainer.Child
                };
            case List list:
                var clonedList = new List
                {
                    IsOrdered = list.IsOrdered
                };
                foreach (var item in list.Items)
                {
                    var clonedItem = new ListItem();
                    foreach (var nested in item.Blocks)
                    {
                        clonedItem.Blocks.Add(CloneBlock(nested));
                    }

                    clonedList.Items.Add(clonedItem);
                }

                return clonedList;
            case Table table:
                var clonedTable = new Table();
                foreach (var rowGroup in table.RowGroups)
                {
                    var clonedRowGroup = new TableRowGroup();
                    foreach (var row in rowGroup.Rows)
                    {
                        var clonedRow = new TableRow();
                        foreach (var cell in row.Cells)
                        {
                            var clonedCell = new TableCell
                            {
                                RowSpan = cell.RowSpan,
                                ColumnSpan = cell.ColumnSpan
                            };
                            foreach (var nested in cell.Blocks)
                            {
                                clonedCell.Blocks.Add(CloneBlock(nested));
                            }

                            clonedRow.Cells.Add(clonedCell);
                        }

                        clonedRowGroup.Rows.Add(clonedRow);
                    }

                    clonedTable.RowGroups.Add(clonedRowGroup);
                }

                return clonedTable;
            default:
                Log.Error("[DocumentEditing] CloneBlock unsupported block type {BlockType}", block.GetType().Name);
                throw new InvalidOperationException($"Unsupported block type '{block.GetType().Name}'.");
        }
    }

    private static Inline CloneInline(Inline inline)
    {
        Log.Debug("[DocumentEditing] CloneInline called for {InlineType}", inline.GetType().Name);
        switch (inline)
        {
            case Run run:
                return new Run(run.Text)
                {
                    Foreground = run.Foreground
                };
            case LineBreak:
                return new LineBreak();
            case Bold bold:
                return CloneSpan(bold, new Bold());
            case Italic italic:
                return CloneSpan(italic, new Italic());
            case Underline underline:
                return CloneSpan(underline, new Underline());
            case Hyperlink hyperlink:
                return CloneSpan(
                    hyperlink,
                    new Hyperlink
                    {
                        NavigateUri = hyperlink.NavigateUri
                    });
            case Span span:
                return CloneSpan(span, new Span());
            case InlineUIContainer inlineUiContainer:
                return new InlineUIContainer
                {
                    Child = inlineUiContainer.Child
                };
            default:
                Log.Error("[DocumentEditing] CloneInline unsupported inline type {InlineType}", inline.GetType().Name);
                throw new InvalidOperationException($"Unsupported inline type '{inline.GetType().Name}'.");
        }
    }

    private static TSpan CloneSpan<TSpan>(Span source, TSpan destination)
        where TSpan : Span
    {
        Log.Debug("[DocumentEditing] CloneSpan called for {SpanType}, inline count={InlineCount}", source.GetType().Name, source.Inlines.Count);
        foreach (var nested in source.Inlines)
        {
            destination.Inlines.Add(CloneInline(nested));
        }

        return destination;
    }

    private static string GetLogicalText(FlowDocument document)
    {
        Log.Debug("[DocumentEditing] GetLogicalText called");
        var result = NormalizeLogicalNewlines(FlowDocumentPlainText.GetText(document));
        Log.Debug("[DocumentEditing] GetLogicalText returning text of length {Length}", result.Length);
        return result;
    }

    private static string NormalizeLogicalNewlines(string? text)
    {
        Log.Debug("[DocumentEditing] NormalizeLogicalNewlines called with text length={Length}", text?.Length ?? 0);
        var result = (text ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        Log.Debug("[DocumentEditing] NormalizeLogicalNewlines returning text of length {Length}", result.Length);
        return result;
    }
}
