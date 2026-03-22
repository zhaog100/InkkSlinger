using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(XamlLoader));
    private static readonly XNamespace XamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly Assembly UiAssembly = typeof(UIElement).Assembly;
    internal static readonly IReadOnlyDictionary<string, Type> TypeByName = BuildTypeMap();
    private static readonly object DefaultApplicationResourceCacheLock = new();
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, object>> EnumValueCache = new();
    private static readonly ConcurrentDictionary<string, CachedStringDocument> StringDocumentCache = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, CachedFileDocument> FileDocumentCache = new(StringComparer.OrdinalIgnoreCase);
    private static int StringDocumentCacheMissCount;
    private static int FileDocumentCacheMissCount;
    private static ResourceDictionary? DefaultApplicationResourceCache;
    private static bool HasAttemptedDefaultApplicationResourceLoad;
    private static readonly IReadOnlyDictionary<string, Color> NamedColors = BuildNamedColorMap();

    static XamlLoader()
    {
        Log.Debug("[XamlLoader] XamlLoader static constructor initialized");
    }

    private sealed class CachedStringDocument
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(CachedStringDocument));

        public CachedStringDocument(XDocument document)
        {
            Document = document;
            Log.Debug("[XamlLoader] CachedStringDocument created");
        }

        public XDocument Document { get; }
    }

    private sealed class CachedFileDocument
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(CachedFileDocument));

        public CachedFileDocument(string path, DateTime lastWriteUtc, long length, XDocument document)
        {
            Path = path;
            LastWriteUtc = lastWriteUtc;
            Length = length;
            Document = document;
            Log.Debug("[XamlLoader] CachedFileDocument created with path={Path}, lastWriteUtc={LastWriteUtc}, length={Length}", path, lastWriteUtc, length);
        }

        public string Path { get; }

        public DateTime LastWriteUtc { get; }

        public long Length { get; }

        public XDocument Document { get; }

        public bool Matches(FileInfo fileInfo)
        {
            var pathMatch = string.Equals(Path, fileInfo.FullName, StringComparison.OrdinalIgnoreCase);
            var lastWriteMatch = LastWriteUtc == fileInfo.LastWriteTimeUtc;
            var lengthMatch = Length == fileInfo.Length;
            var result = pathMatch && lastWriteMatch && lengthMatch;
            Log.Debug("[XamlLoader] CachedFileDocument.Matches result={Result} for fileInfo={FileInfoFullName}", result, fileInfo.FullName);
            return result;
        }
    }

}

internal sealed class XamlResourceBuildContext
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<XamlResourceBuildContext>();
    private readonly ResourceDictionary _dictionary;
    private readonly FrameworkElement? _parentScope;

    public XamlResourceBuildContext(ResourceDictionary dictionary, FrameworkElement? parentScope)
    {
        _dictionary = dictionary;
        _parentScope = parentScope;
        Log.Debug("[XamlResourceBuildContext] XamlResourceBuildContext created with dictionary={DictionaryCount}, parentScope={ParentScopeType}",
            dictionary.Count, parentScope?.GetType().Name ?? "null");
    }

    public bool TryResolve(object key, out object? value)
    {
        Log.Debug("[XamlResourceBuildContext] TryResolve called with key={Key}", key);

        if (_dictionary.TryGetValue(key, out value))
        {
            Log.Debug("[XamlResourceBuildContext] TryResolve found key={Key} in dictionary", key);
            return true;
        }

        Log.Debug("[XamlResourceBuildContext] TryResolve key={Key} not in dictionary, checking merged dictionaries count={MergedDictionariesCount}",
            key, _dictionary.MergedDictionaries.Count);

        foreach (var mergedDictionary in _dictionary.MergedDictionaries)
        {
            if (mergedDictionary.TryGetValue(key, out value))
            {
                Log.Debug("[XamlResourceBuildContext] TryResolve found key={Key} in merged dictionary", key);
                return true;
            }
        }

        Log.Debug("[XamlResourceBuildContext] TryResolve key={Key} not in merged dictionaries, checking parentScope={HasParentScope}",
            key, _parentScope != null);

        if (_parentScope != null &&
            ResourceResolver.TryFindResource(_parentScope, key, out value, includeApplicationResources: false))
        {
            Log.Debug("[XamlResourceBuildContext] TryResolve found key={Key} in parent scope", key);
            return true;
        }

        Log.Debug("[XamlResourceBuildContext] TryResolve key={Key} not found, returning null", key);
        value = null;
        return false;
    }
}
