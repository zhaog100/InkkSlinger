using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static FrameworkElement? CurrentLoadRootScope
    {
        get => XamlLoadSession.Current.LoadRootScope;
        set
        {
            Log.Debug("[XamlLoader] CurrentLoadRootScope changing from {OldValue} to {NewValue}",
                CurrentLoadRootScope, value);
            XamlLoadSession.Current.LoadRootScope = value;
        }
    }

    private static Stack<FrameworkElement>? CurrentConstructionScopes
    {
        get => XamlLoadSession.Current.ConstructionScopes;
        set
        {
            Log.Debug("[XamlLoader] CurrentConstructionScopes changing from {OldCount} items to {NewCount} items",
                CurrentConstructionScopes?.Count ?? 0, value?.Count ?? 0);
            XamlLoadSession.Current.ConstructionScopes = value;
        }
    }

    private static FrameworkElement? CurrentConstructionRootScope
    {
        get => XamlLoadSession.Current.ConstructionRootScope;
        set
        {
            Log.Debug("[XamlLoader] CurrentConstructionRootScope changing from {OldValue} to {NewValue}",
                CurrentConstructionRootScope, value);
            XamlLoadSession.Current.ConstructionRootScope = value;
        }
    }

    private static Stack<string>? CurrentXamlBaseDirectories
    {
        get => XamlLoadSession.Current.XamlBaseDirectories;
        set
        {
            Log.Debug("[XamlLoader] CurrentXamlBaseDirectories changing from {OldCount} items to {NewCount} items",
                CurrentXamlBaseDirectories?.Count ?? 0, value?.Count ?? 0);
            XamlLoadSession.Current.XamlBaseDirectories = value;
        }
    }

    private static Stack<string>? CurrentResourceDictionarySourcePaths
    {
        get => XamlLoadSession.Current.ResourceDictionarySourcePaths;
        set
        {
            Log.Debug("[XamlLoader] CurrentResourceDictionarySourcePaths changing from {OldCount} items to {NewCount} items",
                CurrentResourceDictionarySourcePaths?.Count ?? 0, value?.Count ?? 0);
            XamlLoadSession.Current.ResourceDictionarySourcePaths = value;
        }
    }

    private static Stack<XamlResourceBuildContext>? CurrentResourceBuildContexts
    {
        get => XamlLoadSession.Current.ResourceBuildContexts;
        set
        {
            Log.Debug("[XamlLoader] CurrentResourceBuildContexts changing from {OldCount} items to {NewCount} items",
                CurrentResourceBuildContexts?.Count ?? 0, value?.Count ?? 0);
            XamlLoadSession.Current.ResourceBuildContexts = value;
        }
    }

    private static Stack<Action<XamlDiagnostic>>? CurrentDiagnosticSinks
    {
        get => XamlLoadSession.Current.DiagnosticSinks;
        set
        {
            Log.Debug("[XamlLoader] CurrentDiagnosticSinks changing from {OldCount} items to {NewCount} items",
                CurrentDiagnosticSinks?.Count ?? 0, value?.Count ?? 0);
            XamlLoadSession.Current.DiagnosticSinks = value;
        }
    }

    private static Stack<List<Action>>? CurrentDeferredFinalizeActions
    {
        get => XamlLoadSession.Current.DeferredFinalizeActions;
        set
        {
            Log.Debug("[XamlLoader] CurrentDeferredFinalizeActions changing from {OldCount} items to {NewCount} items",
                CurrentDeferredFinalizeActions?.Count ?? 0, value?.Count ?? 0);
            XamlLoadSession.Current.DeferredFinalizeActions = value;
        }
    }

    private static T RunWithinIsolatedTemplateInstantiationScope<T>(Func<T> factory)
    {
        Log.Debug("[XamlLoader] RunWithinIsolatedTemplateInstantiationScope entered for type T={TypeName}", typeof(T).FullName);

        var previousLoadRootScope = CurrentLoadRootScope;
        var previousConstructionScopes = CurrentConstructionScopes;
        var previousConstructionRootScope = CurrentConstructionRootScope;

        Log.Debug("[XamlLoader] Saved previous scope state: LoadRootScope={LoadRootScope}, ConstructionScopes={ConstructionScopesCount}, ConstructionRootScope={ConstructionRootScope}",
            previousLoadRootScope,
            previousConstructionScopes?.Count ?? 0,
            previousConstructionRootScope);

        CurrentLoadRootScope = null;
        CurrentConstructionScopes = null;
        CurrentConstructionRootScope = null;

        Log.Debug("[XamlLoader] Scopes cleared for isolated template instantiation");

        try
        {
            Log.Debug("[XamlLoader] Executing factory within isolated scope");
            var result = factory();
            Log.Information("[XamlLoader] Factory executed successfully, result type={ResultType}", typeof(T).FullName);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[XamlLoader] Factory threw exception during isolated template instantiation");
            throw;
        }
        finally
        {
            Log.Debug("[XamlLoader] Restoring previous scope state: LoadRootScope={LoadRootScope}, ConstructionScopes={ConstructionScopesCount}, ConstructionRootScope={ConstructionRootScope}",
                previousLoadRootScope,
                previousConstructionScopes?.Count ?? 0,
                previousConstructionRootScope);

            CurrentLoadRootScope = previousLoadRootScope;
            CurrentConstructionScopes = previousConstructionScopes;
            CurrentConstructionRootScope = previousConstructionRootScope;

            Log.Debug("[XamlLoader] RunWithinIsolatedTemplateInstantiationScope exiting");
        }
    }
}