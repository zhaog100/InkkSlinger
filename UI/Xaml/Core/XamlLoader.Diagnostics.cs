using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    public static IDisposable PushDiagnosticSink(Action<XamlDiagnostic> sink)
    {
        Log.Debug("[XamlLoader] PushDiagnosticSink called with sink={HasSink}", sink != null);
        ArgumentNullException.ThrowIfNull(sink);
        CurrentDiagnosticSinks ??= new Stack<Action<XamlDiagnostic>>();
        CurrentDiagnosticSinks.Push(sink);
        Log.Information("[XamlLoader] Diagnostic sink pushed, stack depth={Depth}", CurrentDiagnosticSinks.Count);
        return new DiagnosticSinkScope(sink);
    }

    private sealed class DiagnosticSinkScope : IDisposable
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<DiagnosticSinkScope>();
        private readonly Action<XamlDiagnostic> _sink;
        private bool _disposed;

        public DiagnosticSinkScope(Action<XamlDiagnostic> sink)
        {
            Log.Debug("[XamlLoader] DiagnosticSinkScope constructed with sink={HasSink}", sink != null);
            _sink = sink;
        }

        public void Dispose()
        {
            Log.Debug("[XamlLoader] DiagnosticSinkScope.Dispose entered, disposed={WasDisposed}", _disposed);
            if (_disposed)
            {
                Log.Debug("[XamlLoader] DiagnosticSinkScope.Dispose early exit - already disposed");
                return;
            }

            _disposed = true;
            if (CurrentDiagnosticSinks == null || CurrentDiagnosticSinks.Count == 0)
            {
                Log.Debug("[XamlLoader] DiagnosticSinkScope.Dispose - no sinks to pop");
                return;
            }

            if (ReferenceEquals(CurrentDiagnosticSinks.Peek(), _sink))
            {
                CurrentDiagnosticSinks.Pop();
                Log.Information("[XamlLoader] DiagnosticSinkScope.Dispose - popped matching sink, remaining depth={Depth}", CurrentDiagnosticSinks.Count);
            }
            else
            {
                Log.Debug("[XamlLoader] DiagnosticSinkScope.Dispose - sink not at top, searching stack");
                var preserved = new Stack<Action<XamlDiagnostic>>();
                var removed = false;
                while (CurrentDiagnosticSinks.Count > 0)
                {
                    var current = CurrentDiagnosticSinks.Pop();
                    if (!removed && ReferenceEquals(current, _sink))
                    {
                        removed = true;
                        Log.Debug("[XamlLoader] DiagnosticSinkScope.Dispose - found sink at depth, removing");
                        continue;
                    }

                    preserved.Push(current);
                }

                while (preserved.Count > 0)
                {
                    CurrentDiagnosticSinks.Push(preserved.Pop());
                }

                Log.Information("[XamlLoader] DiagnosticSinkScope.Dispose - removed non-top sink, restored stack, depth={Depth}", CurrentDiagnosticSinks.Count);
            }

            if (CurrentDiagnosticSinks.Count == 0)
            {
                CurrentDiagnosticSinks = null;
                Log.Information("[XamlLoader] DiagnosticSinkScope.Dispose - stack now empty, nulled");
            }
        }
    }

    private static InvalidOperationException CreateXamlException(
        string message,
        XObject? location = null,
        Exception? inner = null,
        XamlDiagnosticCode code = XamlDiagnosticCode.GeneralFailure,
        string? propertyName = null,
        string? hint = null,
        string? elementName = null)
    {
        Log.Debug("[XamlLoader] CreateXamlException called: message={Message}, code={Code}, elementName={ElementName}, propertyName={PropertyName}, hasInner={HasInner}",
            message, code, elementName, propertyName, inner != null);
        var diagnostic = BuildDiagnostic(message, location, code, propertyName, hint, elementName);
        EmitDiagnostic(diagnostic);

        var fullMessage = message + FormatLineInfo(location) + FormatDiagnosticContext(diagnostic);
        Log.Debug("[XamlLoader] CreateXamlException returning exception with fullMessage length={Length}", fullMessage.Length);
        return inner == null
            ? new InvalidOperationException(fullMessage)
            : new InvalidOperationException(fullMessage, inner);
    }

    private static XamlDiagnostic BuildDiagnostic(
        string message,
        XObject? location,
        XamlDiagnosticCode code,
        string? propertyName,
        string? hint,
        string? elementName)
    {
        Log.Debug("[XamlLoader] BuildDiagnostic called: code={Code}, elementName={ElementName}, propertyName={PropertyName}",
            code, elementName, propertyName);
        var resolvedElementName = elementName;
        var resolvedPropertyName = propertyName;
        if (location is XAttribute attribute)
        {
            resolvedElementName ??= attribute.Parent?.Name.LocalName;
            resolvedPropertyName ??= attribute.Name.LocalName;
            Log.Debug("[XamlLoader] BuildDiagnostic resolved from XAttribute: element={Element}, property={Property}",
                resolvedElementName, resolvedPropertyName);
        }
        else if (location is XElement element)
        {
            resolvedElementName ??= element.Name.LocalName;
            Log.Debug("[XamlLoader] BuildDiagnostic resolved from XElement: element={Element}", resolvedElementName);
        }
        else if (location is XNode node)
        {
            resolvedElementName ??= node.Parent?.Name.LocalName;
            Log.Debug("[XamlLoader] BuildDiagnostic resolved from XNode: element={Element}", resolvedElementName);
        }
        else
        {
            Log.Debug("[XamlLoader] BuildDiagnostic - location is not XAttribute/XElement/XNode");
        }

        int? line = null;
        int? position = null;
        if (location is IXmlLineInfo lineInfo && lineInfo.HasLineInfo())
        {
            line = lineInfo.LineNumber;
            position = lineInfo.LinePosition;
            Log.Debug("[XamlLoader] BuildDiagnostic resolved line info: line={Line}, position={Position}", line, position);
        }

        var diagnostic = new XamlDiagnostic(
            code,
            message,
            resolvedElementName,
            resolvedPropertyName,
            line,
            position,
            hint);
        Log.Information("[XamlLoader] BuildDiagnostic created diagnostic: code={Code}, element={Element}, property={Property}, line={Line}, position={Position}",
            diagnostic.Code, diagnostic.ElementName, diagnostic.PropertyName, diagnostic.Line, diagnostic.Position);
        return diagnostic;
    }

    private static void EmitDiagnostic(XamlDiagnostic diagnostic)
    {
        Log.Debug("[XamlLoader] EmitDiagnostic called: code={Code}, element={Element}",
            diagnostic.Code, diagnostic.ElementName);
        if (CurrentDiagnosticSinks == null || CurrentDiagnosticSinks.Count == 0)
        {
            Log.Debug("[XamlLoader] EmitDiagnostic early exit - no sinks registered");
            return;
        }

        if (CurrentDiagnosticSinks.Count == 1)
        {
            Log.Debug("[XamlLoader] EmitDiagnostic - single sink, direct emit");
            CurrentDiagnosticSinks.Peek()(diagnostic);
            return;
        }

        Log.Debug("[XamlLoader] EmitDiagnostic - multi-sink emit to {Count} sinks", CurrentDiagnosticSinks.Count);
        var sinks = CurrentDiagnosticSinks.ToArray();
        foreach (var sink in sinks)
        {
            sink(diagnostic);
        }
    }

    private static string FormatLineInfo(XObject? location)
    {
        Log.Debug("[XamlLoader] FormatLineInfo called with location={HasLocation}", location != null);
        if (location is not IXmlLineInfo lineInfo || !lineInfo.HasLineInfo())
        {
            Log.Debug("[XamlLoader] FormatLineInfo returning empty - no line info");
            return string.Empty;
        }

        var result = $" (Line {lineInfo.LineNumber}, Position {lineInfo.LinePosition})";
        Log.Debug("[XamlLoader] FormatLineInfo returning: {Result}", result);
        return result;
    }

    private static string FormatDiagnosticContext(XamlDiagnostic diagnostic)
    {
        Log.Debug("[XamlLoader] FormatDiagnosticContext called: code={Code}, element={Element}, property={Property}",
            diagnostic.Code, diagnostic.ElementName, diagnostic.PropertyName);
        var parts = new List<string> { $"Code={diagnostic.Code}" };
        if (!string.IsNullOrWhiteSpace(diagnostic.ElementName))
        {
            parts.Add($"Element={diagnostic.ElementName}");
        }

        if (!string.IsNullOrWhiteSpace(diagnostic.PropertyName))
        {
            parts.Add($"Property={diagnostic.PropertyName}");
        }

        if (diagnostic.Line.HasValue)
        {
            parts.Add($"Line={diagnostic.Line.Value}");
        }

        if (diagnostic.Position.HasValue)
        {
            parts.Add($"Position={diagnostic.Position.Value}");
        }

        if (!string.IsNullOrWhiteSpace(diagnostic.Hint))
        {
            parts.Add($"Hint={diagnostic.Hint}");
        }

        var result = $" [Diagnostic: {string.Join(", ", parts)}]";
        Log.Debug("[XamlLoader] FormatDiagnosticContext returning: {Result}", result);
        return result;
    }
}
