using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    public static UIElement LoadFromFile(string path, object? codeBehind = null)
    {
        Log.Debug("[XamlLoader] LoadFromFile entry: path={Path}, codeBehind={HasCodeBehind}", path, codeBehind != null);

        var fullPath = Path.GetFullPath(path);
        Log.Debug("[XamlLoader] LoadFromFile resolved fullPath={FullPath}", fullPath);

        var document = ParseDocumentFile(fullPath, "Failed to parse XAML document.");
        Log.Debug("[XamlLoader] LoadFromFile parsed document, Root={RootName}", document.Root?.Name.LocalName);

        var baseDirectory = Path.GetDirectoryName(fullPath);
        Log.Debug("[XamlLoader] LoadFromFile baseDirectory={BaseDirectory}", baseDirectory);

        UIElement root = null!;
        RunWithinXamlBaseDirectory(baseDirectory, () =>
        {
            Log.Debug("[XamlLoader] LoadFromFile executing LoadFromDocument");
            root = LoadFromDocument(document, codeBehind);
        });

        Log.Information("[XamlLoader] LoadFromFile completed: rootType={RootType}", root?.GetType().Name);
        return root;
    }

    public static UIElement LoadFromString(string xaml, object? codeBehind = null)
    {
        Log.Debug("[XamlLoader] LoadFromString entry: xaml length={XamlLength}, codeBehind={HasCodeBehind}", xaml?.Length ?? 0, codeBehind != null);

        var document = ParseDocument(xaml, "Failed to parse XAML document.");
        Log.Debug("[XamlLoader] LoadFromString parsed document, Root={RootName}", document.Root?.Name.LocalName);

        var result = LoadFromDocument(document, codeBehind);

        Log.Information("[XamlLoader] LoadFromString completed: resultType={ResultType}", result.GetType().Name);
        return result;
    }

    public static void LoadInto(UserControl target, string path, object? codeBehind = null)
    {
        Log.Debug("[XamlLoader] LoadInto entry: target={TargetType}, path={Path}, codeBehind={HasCodeBehind}", target?.GetType().Name, path, codeBehind != null);

        EnsureDefaultApplicationResourcesInScope(target);
        Log.Debug("[XamlLoader] LoadInto ensured default application resources");

        var fullPath = Path.GetFullPath(path);
        Log.Debug("[XamlLoader] LoadInto resolved fullPath={FullPath}", fullPath);

        var document = ParseDocumentFile(fullPath, "Failed to parse XAML document.");
        Log.Debug("[XamlLoader] LoadInto parsed document, Root={RootName}", document.Root?.Name.LocalName);

        var baseDirectory = Path.GetDirectoryName(fullPath);
        Log.Debug("[XamlLoader] LoadInto baseDirectory={BaseDirectory}", baseDirectory);

        RunWithinXamlBaseDirectory(baseDirectory, () =>
        {
            Log.Debug("[XamlLoader] LoadInto executing LoadIntoFromDocument");
            LoadIntoFromDocument(target, document, codeBehind);
        });

        Log.Information("[XamlLoader] LoadInto completed: target={TargetType}", target.GetType().Name);
    }

    public static void LoadIntoCompiled(UserControl target, string path, object? codeBehind = null, string? ownerTypeName = null)
    {
        Log.Debug("[XamlLoader] LoadIntoCompiled entry: target={TargetType}, path={Path}, ownerTypeName={OwnerTypeName}", target?.GetType().Name, path, ownerTypeName);

        try
        {
            LoadInto(target, path, codeBehind);
            Log.Debug("[XamlLoader] LoadIntoCompiled delegated to LoadInto successfully");
        }
        catch (InvalidOperationException ex) when (!string.IsNullOrWhiteSpace(ownerTypeName))
        {
            Log.Warning("[XamlLoader] LoadIntoCompiled caught InvalidOperationException, wrapping with owner context: ownerTypeName={OwnerTypeName}, ex message={ExMessage}", ownerTypeName, ex.Message);
            throw new InvalidOperationException(
                $"Failed to initialize compiled view '{ownerTypeName}' from '{path}'. {ex.Message}",
                ex);
        }
    }

    public static void LoadApplicationResourcesFromFile(string path, bool clearExisting = false)
    {
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromFile entry: path={Path}, clearExisting={ClearExisting}", path, clearExisting);

        var fullPath = Path.GetFullPath(path);
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromFile resolved fullPath={FullPath}", fullPath);

        var document = ParseDocumentFile(fullPath, "Failed to parse application XML document.");
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromFile parsed document, Root={RootName}", document.Root?.Name.LocalName);

        var baseDirectory = Path.GetDirectoryName(fullPath);
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromFile baseDirectory={BaseDirectory}", baseDirectory);

        RunWithinXamlBaseDirectory(baseDirectory, () =>
        {
            Log.Debug("[XamlLoader] LoadApplicationResourcesFromFile executing LoadApplicationResourcesFromDocument");
            LoadApplicationResourcesFromDocument(document, clearExisting);
        });

        Log.Information("[XamlLoader] LoadApplicationResourcesFromFile completed: path={Path}, clearExisting={ClearExisting}", path, clearExisting);
    }

    public static void LoadApplicationResourcesFromString(string xaml, bool clearExisting = false)
    {
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromString entry: xaml length={XamlLength}, clearExisting={ClearExisting}", xaml?.Length ?? 0, clearExisting);

        var document = ParseDocument(xaml, "Failed to parse application XML document.");
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromString parsed document, Root={RootName}", document.Root?.Name.LocalName);

        LoadApplicationResourcesFromDocument(document, clearExisting);

        Log.Information("[XamlLoader] LoadApplicationResourcesFromString completed: clearExisting={ClearExisting}", clearExisting);
    }

    public static void LoadIntoFromString(UserControl target, string xaml, object? codeBehind = null)
    {
        Log.Debug("[XamlLoader] LoadIntoFromString entry: target={TargetType}, xaml length={XamlLength}, codeBehind={HasCodeBehind}", target?.GetType().Name, xaml?.Length ?? 0, codeBehind != null);

        var document = ParseDocument(xaml, "Failed to parse XAML document.");
        Log.Debug("[XamlLoader] LoadIntoFromString parsed document, Root={RootName}", document.Root?.Name.LocalName);

        LoadIntoFromDocument(target, document, codeBehind);

        Log.Information("[XamlLoader] LoadIntoFromString completed: target={TargetType}", target.GetType().Name);
    }

    private static UIElement LoadFromDocument(XDocument document, object? codeBehind)
    {
        Log.Debug("[XamlLoader] LoadFromDocument entry: document.Root={RootName}, codeBehind={HasCodeBehind}", document.Root?.Name.LocalName, codeBehind != null);

        if (document.Root == null)
        {
            Log.Warning("[XamlLoader] LoadFromDocument early exit: document.Root is null");
            throw CreateXamlException("XAML document has no root element.", document);
        }

        var rootElement = document.Root;
        Log.Debug("[XamlLoader] LoadFromDocument rootElement={RootElementName}", rootElement.Name.LocalName);

        var rootType = ResolveElementType(rootElement.Name.LocalName);
        Log.Debug("[XamlLoader] LoadFromDocument resolved rootType={RootTypeName}", rootType.Name);

        if (XamlObjectFactory.CreateInstance(rootType) is not UIElement uiRoot)
        {
            Log.Error("[XamlLoader] LoadFromDocument failed: type '{RootTypeName}' is not a UIElement", rootType.Name);
            throw CreateXamlException($"Type '{rootType.Name}' is not a UIElement.", rootElement);
        }

        Log.Debug("[XamlLoader] LoadFromDocument created uiRoot instance: {UiRootType}", uiRoot.GetType().Name);

        var previousRootScope = CurrentLoadRootScope;
        Log.Debug("[XamlLoader] LoadFromDocument saved previousRootScope={PreviousRootScopeType}", previousRootScope?.GetType().Name ?? "null");

        try
        {
            var rootScope = uiRoot as FrameworkElement;
            CurrentLoadRootScope = rootScope;
            Log.Debug("[XamlLoader] LoadFromDocument set CurrentLoadRootScope={RootScopeType}", rootScope?.GetType().Name ?? "null");

            RunWithinDeferredFinalizeActions(() =>
            {
                Log.Debug("[XamlLoader] LoadFromDocument executing deferred finalize actions");

                RunWithinConstructionScope(rootScope, () =>
                {
                    Log.Debug("[XamlLoader] LoadFromDocument executing construction scope");

                    ApplyAttributes(uiRoot, rootElement, codeBehind, rootScope);
                    Log.Debug("[XamlLoader] LoadFromDocument applied attributes");

                    ApplyChildren(uiRoot, rootElement, codeBehind, rootScope);
                    Log.Debug("[XamlLoader] LoadFromDocument applied children");
                });
            });

            Log.Information("[XamlLoader] LoadFromDocument completed successfully: uiRoot={UiRootType}", uiRoot.GetType().Name);
            return uiRoot;
        }
        finally
        {
            Log.Debug("[XamlLoader] LoadFromDocument finally block: restoring CurrentLoadRootScope to previousRootScope");
            CurrentLoadRootScope = previousRootScope;
        }
    }

    private static void LoadApplicationResourcesFromDocument(XDocument document, bool clearExisting)
    {
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromDocument entry: document.Root={RootName}, clearExisting={ClearExisting}", document.Root?.Name.LocalName, clearExisting);

        if (document.Root == null)
        {
            Log.Warning("[XamlLoader] LoadApplicationResourcesFromDocument early exit: document.Root is null");
            throw CreateXamlException("Application XML document has no root element.", document);
        }

        Log.Debug("[XamlLoader] LoadApplicationResourcesFromDocument parsing application resources");

        var loadedResources = ParseApplicationResourcesDocument(document.Root);
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromDocument parsed loadedResources, dictionaries count={Count}", loadedResources.MergedDictionaries.Count);

        var appResources = UiApplication.Current.Resources;
        Log.Debug("[XamlLoader] LoadApplicationResourcesFromDocument obtained appResources, current dictionaries count={Count}", appResources.MergedDictionaries.Count);

        if (clearExisting)
        {
            Log.Information("[XamlLoader] LoadApplicationResourcesFromDocument clearing existing resources");
            appResources.ReplaceContents(loadedResources, loadedResources.MergedDictionaries);
            Log.Debug("[XamlLoader] LoadApplicationResourcesFromDocument replaced contents");
            return;
        }

        Log.Information("[XamlLoader] LoadApplicationResourcesFromDocument merging resources");
        MergeResourceDictionaryContents(appResources, loadedResources);
        Log.Information("[XamlLoader] LoadApplicationResourcesFromDocument completed: clearExisting={ClearExisting}", clearExisting);
    }

    private static void LoadIntoFromDocument(UserControl target, XDocument document, object? codeBehind)
    {
        Log.Debug("[XamlLoader] LoadIntoFromDocument entry: target={TargetType}, document.Root={RootName}, codeBehind={HasCodeBehind}", target?.GetType().Name, document.Root?.Name.LocalName, codeBehind != null);

        if (document.Root == null)
        {
            Log.Warning("[XamlLoader] LoadIntoFromDocument early exit: document.Root is null");
            throw CreateXamlException("XAML document has no root element.", document);
        }

        var root = document.Root;
        Log.Debug("[XamlLoader] LoadIntoFromDocument root={RootName}", root.Name.LocalName);

        var rootType = ResolveElementType(root.Name.LocalName);
        Log.Debug("[XamlLoader] LoadIntoFromDocument resolved rootType={RootTypeName}", rootType.Name);

        if (!typeof(UserControl).IsAssignableFrom(rootType))
        {
            Log.Error("[XamlLoader] LoadIntoFromDocument failed: rootType '{RootTypeName}' is not assignable from UserControl", rootType.Name);
            throw CreateXamlException("LoadInto expects a UserControl root element.", root);
        }

        Log.Debug("[XamlLoader] LoadIntoFromDocument validated rootType is UserControl");

        var previousRootScope = CurrentLoadRootScope;
        Log.Debug("[XamlLoader] LoadIntoFromDocument saved previousRootScope={PreviousRootScopeType}", previousRootScope?.GetType().Name ?? "null");

        CurrentLoadRootScope = target;
        Log.Debug("[XamlLoader] LoadIntoFromDocument set CurrentLoadRootScope to target");

        try
        {
            RunWithinDeferredFinalizeActions(() =>
            {
                Log.Debug("[XamlLoader] LoadIntoFromDocument executing deferred finalize actions");

                RunWithinConstructionScope(target, () =>
                {
                    Log.Debug("[XamlLoader] LoadIntoFromDocument executing construction scope");

                    ApplyAttributes(target, root, codeBehind, target);
                    Log.Debug("[XamlLoader] LoadIntoFromDocument applied attributes to target");

                    target.Content = null;
                    Log.Debug("[XamlLoader] LoadIntoFromDocument set target.Content = null");

                    ApplyChildren(target, root, codeBehind, target);
                    Log.Debug("[XamlLoader] LoadIntoFromDocument applied children to target");
                });
            });

            Log.Information("[XamlLoader] LoadIntoFromDocument completed: target={TargetType}", target.GetType().Name);
        }
        finally
        {
            Log.Debug("[XamlLoader] LoadIntoFromDocument finally block: restoring CurrentLoadRootScope");
            CurrentLoadRootScope = previousRootScope;
        }
    }

    private static XDocument ParseDocumentFile(string path, string failureMessage)
    {
        Log.Debug("[XamlLoader] ParseDocumentFile entry: path={Path}, failureMessage={FailureMessage}", path, failureMessage);

        var fullPath = Path.GetFullPath(path);
        Log.Debug("[XamlLoader] ParseDocumentFile resolved fullPath={FullPath}", fullPath);

        var fileInfo = new FileInfo(fullPath);
        Log.Debug("[XamlLoader] ParseDocumentFile fileInfo.Exists={Exists}, LastWriteTimeUtc={LastWriteTimeUtc}, Length={Length}",
            fileInfo.Exists, fileInfo.Exists ? fileInfo.LastWriteTimeUtc.ToString("o") : "N/A", fileInfo.Exists ? fileInfo.Length : 0);

        if (fileInfo.Exists &&
            FileDocumentCache.TryGetValue(fullPath, out var cachedDocument) &&
            cachedDocument.Matches(fileInfo))
        {
            Log.Debug("[XamlLoader] ParseDocumentFile cache hit: returning cached document for path={Path}", fullPath);
            return cachedDocument.Document;
        }

        Log.Debug("[XamlLoader] ParseDocumentFile cache miss: parsing file, fileInfo.Exists={Exists}", fileInfo.Exists);

        try
        {
            using var stream = File.OpenRead(fullPath);
            Log.Debug("[XamlLoader] ParseDocumentFile opened file stream");

            using var reader = XmlReader.Create(
                stream,
                new XmlReaderSettings
                {
                    IgnoreWhitespace = false
                });
            Log.Debug("[XamlLoader] ParseDocumentFile created XmlReader");

            var document = XDocument.Load(reader, LoadOptions.SetLineInfo);
            Log.Debug("[XamlLoader] ParseDocumentFile loaded XDocument, Root={RootName}", document.Root?.Name.LocalName);

            if (fileInfo.Exists)
            {
                Log.Debug("[XamlLoader] ParseDocumentFile caching parsed document: fullPath={FullPath}, LastWriteTimeUtc={LastWriteTimeUtc}, Length={Length}",
                    fullPath, fileInfo.LastWriteTimeUtc.ToString("o"), fileInfo.Length);

                FileDocumentCache[fullPath] = new CachedFileDocument(
                    fullPath,
                    fileInfo.LastWriteTimeUtc,
                    fileInfo.Length,
                    document);

                Interlocked.Increment(ref FileDocumentCacheMissCount);
                Log.Debug("[XamlLoader] ParseDocumentFile incremented FileDocumentCacheMissCount to {Count}", FileDocumentCacheMissCount);
            }

            Log.Information("[XamlLoader] ParseDocumentFile completed: path={Path}, cached={Cached}", path, fileInfo.Exists);
            return document;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[XamlLoader] ParseDocumentFile failed: path={Path}, failureMessage={FailureMessage}", path, failureMessage);
            throw CreateXamlException(failureMessage, null, ex);
        }
    }

    private static XDocument ParseDocument(string xaml, string failureMessage)
    {
        Log.Debug("[XamlLoader] ParseDocument entry: xaml length={XamlLength}, failureMessage={FailureMessage}", xaml?.Length ?? 0, failureMessage);

        if (StringDocumentCache.TryGetValue(xaml, out var cachedDocument))
        {
            Log.Debug("[XamlLoader] ParseDocument cache hit: returning cached document");
            return cachedDocument.Document;
        }

        Log.Debug("[XamlLoader] ParseDocument cache miss: parsing xaml string");

        try
        {
            var document = XDocument.Parse(xaml, LoadOptions.SetLineInfo);
            Log.Debug("[XamlLoader] ParseDocument parsed XDocument, Root={RootName}", document.Root?.Name.LocalName);

            StringDocumentCache[xaml] = new CachedStringDocument(document);
            Log.Debug("[XamlLoader] ParseDocument cached parsed document");

            Interlocked.Increment(ref StringDocumentCacheMissCount);
            Log.Debug("[XamlLoader] ParseDocument incremented StringDocumentCacheMissCount to {Count}", StringDocumentCacheMissCount);

            Log.Information("[XamlLoader] ParseDocument completed: xaml length={XamlLength}", xaml?.Length ?? 0);
            return document;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[XamlLoader] ParseDocument failed: failureMessage={FailureMessage}", failureMessage);
            throw CreateXamlException(failureMessage, null, ex);
        }
    }

    internal static (int StringMisses, int FileMisses) GetDocumentCacheMissCounts()
    {
        var stringMisses = Volatile.Read(ref StringDocumentCacheMissCount);
        var fileMisses = Volatile.Read(ref FileDocumentCacheMissCount);
        Log.Debug("[XamlLoader] GetDocumentCacheMissCounts: StringMisses={StringMisses}, FileMisses={FileMisses}", stringMisses, fileMisses);
        return (stringMisses, fileMisses);
    }
}