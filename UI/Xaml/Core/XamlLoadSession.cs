using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class XamlLoadSession
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<XamlLoadSession>();

    [ThreadStatic]
    private static XamlLoadSession? _current;

    public XamlLoadSession()
    {
        Log.Debug("[XamlLoadSession] XamlLoadSession instance created");
    }

    public static XamlLoadSession Current
    {
        get
        {
            if (_current == null)
            {
                Log.Information("[XamlLoadSession] No current session found, creating new XamlLoadSession");
                _current = new XamlLoadSession();
                Log.Debug("[XamlLoadSession] New XamlLoadSession assigned to _current");
            }
            else
            {
                Log.Debug("[XamlLoadSession] Returning existing thread-local XamlLoadSession");
            }
            return _current;
        }
    }

    public FrameworkElement? LoadRootScope
    {
        get => _loadRootScope;
        set
        {
            if (_loadRootScope != value)
            {
                Log.Debug("[XamlLoadSession] LoadRootScope changing from {OldValue} to {NewValue}",
                    _loadRootScope, value);
                _loadRootScope = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] LoadRootScope set to same value {Value}, skipping", value);
            }
        }
    }

    public Stack<FrameworkElement>? ConstructionScopes
    {
        get => _constructionScopes;
        set
        {
            if (_constructionScopes != value)
            {
                Log.Debug("[XamlLoadSession] ConstructionScopes changing from {OldValue} to {NewValue}",
                    _constructionScopes != null, value != null);
                _constructionScopes = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] ConstructionScopes set to same value, skipping");
            }
        }
    }

    public FrameworkElement? ConstructionRootScope
    {
        get => _constructionRootScope;
        set
        {
            if (_constructionRootScope != value)
            {
                Log.Debug("[XamlLoadSession] ConstructionRootScope changing from {OldValue} to {NewValue}",
                    _constructionRootScope, value);
                _constructionRootScope = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] ConstructionRootScope set to same value {Value}, skipping", value);
            }
        }
    }

    public Stack<string>? XamlBaseDirectories
    {
        get => _xamlBaseDirectories;
        set
        {
            if (_xamlBaseDirectories != value)
            {
                Log.Debug("[XamlLoadSession] XamlBaseDirectories changing from {OldValue} to {NewValue}",
                    _xamlBaseDirectories != null, value != null);
                _xamlBaseDirectories = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] XamlBaseDirectories set to same value, skipping");
            }
        }
    }

    public Stack<string>? ResourceDictionarySourcePaths
    {
        get => _resourceDictionarySourcePaths;
        set
        {
            if (_resourceDictionarySourcePaths != value)
            {
                Log.Debug("[XamlLoadSession] ResourceDictionarySourcePaths changing from {OldValue} to {NewValue}",
                    _resourceDictionarySourcePaths != null, value != null);
                _resourceDictionarySourcePaths = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] ResourceDictionarySourcePaths set to same value, skipping");
            }
        }
    }

    public Stack<XamlResourceBuildContext>? ResourceBuildContexts
    {
        get => _resourceBuildContexts;
        set
        {
            if (_resourceBuildContexts != value)
            {
                Log.Debug("[XamlLoadSession] ResourceBuildContexts changing from {OldValue} to {NewValue}",
                    _resourceBuildContexts != null, value != null);
                _resourceBuildContexts = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] ResourceBuildContexts set to same value, skipping");
            }
        }
    }

    public Stack<Action<XamlDiagnostic>>? DiagnosticSinks
    {
        get => _diagnosticSinks;
        set
        {
            if (_diagnosticSinks != value)
            {
                Log.Debug("[XamlLoadSession] DiagnosticSinks changing from {OldValue} to {NewValue}",
                    _diagnosticSinks != null, value != null);
                _diagnosticSinks = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] DiagnosticSinks set to same value, skipping");
            }
        }
    }

    public Stack<List<Action>>? DeferredFinalizeActions
    {
        get => _deferredFinalizeActions;
        set
        {
            if (_deferredFinalizeActions != value)
            {
                Log.Debug("[XamlLoadSession] DeferredFinalizeActions changing from {OldValue} to {NewValue}",
                    _deferredFinalizeActions != null, value != null);
                _deferredFinalizeActions = value;
            }
            else
            {
                Log.Debug("[XamlLoadSession] DeferredFinalizeActions set to same value, skipping");
            }
        }
    }

    private FrameworkElement? _loadRootScope;
    private Stack<FrameworkElement>? _constructionScopes;
    private FrameworkElement? _constructionRootScope;
    private Stack<string>? _xamlBaseDirectories;
    private Stack<string>? _resourceDictionarySourcePaths;
    private Stack<XamlResourceBuildContext>? _resourceBuildContexts;
    private Stack<Action<XamlDiagnostic>>? _diagnosticSinks;
    private Stack<List<Action>>? _deferredFinalizeActions;
}
