using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static ResourceDictionary ParseApplicationResourcesDocument(XElement rootElement)
    {
        Log.Debug("[XamlLoader] ParseApplicationResourcesDocument called with rootElement.Name={RootElementName}", rootElement.Name.LocalName);

        if (string.Equals(rootElement.Name.LocalName, nameof(ResourceDictionary), StringComparison.Ordinal))
        {
            var result = BuildObject(rootElement, codeBehind: null, resourceScope: null) as ResourceDictionary
                ?? throw CreateXamlException("Failed to parse ResourceDictionary root.", rootElement);
            Log.Debug("[XamlLoader] ParseApplicationResourcesDocument returning ResourceDictionary");
            return result;
        }

        if (!string.Equals(rootElement.Name.LocalName, "Application", StringComparison.Ordinal))
        {
            Log.Warning("[XamlLoader] ParseApplicationResourcesDocument encountered unexpected root element {RootElementName}, throwing", rootElement.Name.LocalName);
            throw CreateXamlException(
                $"Application XML root must be 'Application' or '{nameof(ResourceDictionary)}'.",
                rootElement);
        }

        XElement? resourcesProperty = null;
        foreach (var child in rootElement.Elements())
        {
            Log.Debug("[XamlLoader] ParseApplicationResourcesDocument iterating child element {ChildName}", child.Name.LocalName);

            if (!string.Equals(child.Name.LocalName, "Application.Resources", StringComparison.Ordinal))
            {
                Log.Debug("[XamlLoader] ParseApplicationResourcesDocument skipping non-Application.Resources child");
                continue;
            }

            if (resourcesProperty != null)
            {
                Log.Error("[XamlLoader] ParseApplicationResourcesDocument found multiple Application.Resources elements");
                throw CreateXamlException("Application XML can contain only one Application.Resources element.", rootElement);
            }

            resourcesProperty = child;
            Log.Debug("[XamlLoader] ParseApplicationResourcesDocument assigned resourcesProperty");
        }

        if (resourcesProperty == null)
        {
            Log.Information("[XamlLoader] ParseApplicationResourcesDocument returning empty ResourceDictionary (no Application.Resources found)");
            return new ResourceDictionary();
        }

        var resources = new ResourceDictionary();
        var resourceCount = 0;
        foreach (var resourceElement in resourcesProperty.Elements())
        {
            resourceCount++;
            Log.Debug("[XamlLoader] ParseApplicationResourcesDocument processing resource {ResourceCount} with name {ResourceName}", resourceCount, resourceElement.Name.LocalName);

            if (string.Equals(resourceElement.Name.LocalName, nameof(ResourceDictionary), StringComparison.Ordinal) &&
                !HasExplicitXamlKey(resourceElement))
            {
                Log.Debug("[XamlLoader] ParseApplicationResourcesDocument found nested ResourceDictionary without explicit key");

                var nestedDictionary = BuildObject(resourceElement, codeBehind: null, resourceScope: null) as ResourceDictionary;
                if (nestedDictionary == null)
                {
                    Log.Error("[XamlLoader] ParseApplicationResourcesDocument nested dictionary element did not resolve to ResourceDictionary");
                    throw CreateXamlException(
                        "Application.Resources dictionary element must resolve to ResourceDictionary.",
                        resourceElement);
                }

                MergeResourceDictionaryContents(resources, nestedDictionary);
                Log.Debug("[XamlLoader] ParseApplicationResourcesDocument merged nested dictionary contents");
                continue;
            }

            AddResourceEntry(resources, resourceElement, codeBehind: null, resourceScope: null);
        }

        Log.Information("[XamlLoader] ParseApplicationResourcesDocument completed with {ResourceCount} resources", resourceCount);
        return resources;
    }

    private static void ApplyAttributes(object target, XElement element, object? codeBehind, FrameworkElement? resourceScope = null)
    {
        Log.Debug("[XamlLoader] ApplyAttributes called on target type {TargetType}, element {ElementName}", target.GetType().Name, element.Name.LocalName);

        ValidateStrictRichTextAttributes(target, element);

        var attributeCount = 0;
        foreach (var attribute in element.Attributes())
        {
            attributeCount++;

            if (attribute.IsNamespaceDeclaration)
            {
                Log.Debug("[XamlLoader] ApplyAttributes skipping namespace declaration {AttributeName}", attribute.Name);
                continue;
            }

            var namespaceName = attribute.Name.NamespaceName;
            var localName = attribute.Name.LocalName;
            var value = attribute.Value;

            Log.Debug("[XamlLoader] ApplyAttributes processing attribute {AttributeCount} {NamespaceName}:{LocalName}", attributeCount, namespaceName, localName);

            if (namespaceName == XamlNamespace.NamespaceName)
            {
                if (localName == "Name")
                {
                    Log.Debug("[XamlLoader] ApplyAttributes assigning name with value {Value}", value);
                    AssignName(target, value, codeBehind);
                    continue;
                }

                if (localName == "Key")
                {
                    Log.Debug("[XamlLoader] ApplyAttributes skipping Key attribute");
                    continue;
                }

                if (localName == "Class" ||
                    localName == "ClassModifier" ||
                    localName == "FieldModifier" ||
                    localName == "Subclass")
                {
                    Log.Debug("[XamlLoader] ApplyAttributes skipping metadata attribute {LocalName}", localName);
                    continue;
                }

                Log.Warning("[XamlLoader] ApplyAttributes encountered unsupported x: metadata {LocalName}", localName);
                throw CreateXamlException(
                    $"x:{localName} metadata is not supported by this runtime loader.",
                    attribute,
                    code: XamlDiagnosticCode.UnsupportedConstruct);
            }

            // Ignore foreign-namespace metadata attributes like xsi:schemaLocation.
            if (!string.IsNullOrEmpty(namespaceName))
            {
                Log.Debug("[XamlLoader] ApplyAttributes skipping foreign-namespace attribute {NamespaceName}", namespaceName);
                continue;
            }

            try
            {
                if (localName.Contains('.', StringComparison.Ordinal))
                {
                    Log.Debug("[XamlLoader] ApplyAttributes applying attached property {LocalName}", localName);
                    ApplyAttachedProperty(target, localName, value, resourceScope, attribute);
                    continue;
                }

                if (string.Equals(localName, nameof(FrameworkElement.Name), StringComparison.Ordinal) &&
                    target is FrameworkElement)
                {
                    Log.Debug("[XamlLoader] ApplyAttributes assigning FrameworkElement.Name with value {Value}", value);
                    AssignName(target, value, codeBehind);
                    continue;
                }

                if (TryApplyBindingExpression(target, localName, value, resourceScope))
                {
                    Log.Debug("[XamlLoader] ApplyAttributes applied binding expression for {LocalName}", localName);
                    continue;
                }

                if (target is ResourceDictionary dictionary &&
                    string.Equals(localName, "Source", StringComparison.Ordinal))
                {
                    Log.Debug("[XamlLoader] ApplyAttributes loading merged dictionary from source {Value}", value);
                    var loadedDictionary = LoadResourceDictionaryFromSource(value, codeBehind, resourceScope, attribute);
                    dictionary.AddMergedDictionary(loadedDictionary);
                    continue;
                }

                if (TryApplyDynamicResourceExpression(target, localName, value))
                {
                    Log.Debug("[XamlLoader] ApplyAttributes applied dynamic resource expression for {LocalName}", localName);
                    continue;
                }

                if (TryAttachEventHandler(target, localName, value, codeBehind))
                {
                    Log.Debug("[XamlLoader] ApplyAttributes attached event handler for {LocalName}", localName);
                    continue;
                }

                ApplyProperty(target, localName, value, resourceScope, attribute);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
            {
                var diagnosticCode = ex switch
                {
                    FormatException => XamlDiagnosticCode.InvalidValue,
                    ArgumentException => XamlDiagnosticCode.InvalidValue,
                    _ when ex.Message.Contains("not supported", StringComparison.OrdinalIgnoreCase) =>
                        XamlDiagnosticCode.UnsupportedConstruct,
                    _ when ex.Message.Contains("was not found on type", StringComparison.OrdinalIgnoreCase) =>
                        XamlDiagnosticCode.UnknownProperty,
                    _ => XamlDiagnosticCode.GeneralFailure
                };

                var hint = diagnosticCode switch
                {
                    XamlDiagnosticCode.UnknownProperty =>
                        $"Verify that '{attribute.Name.LocalName}' is a valid property on '{element.Name.LocalName}'.",
                    XamlDiagnosticCode.InvalidValue =>
                        $"Check the value assigned to '{attribute.Name.LocalName}' and ensure it can be converted.",
                    XamlDiagnosticCode.UnsupportedConstruct =>
                        $"'{attribute.Name.LocalName}' uses a construct that is not supported by this loader.",
                    _ => null
                };

                Log.Error(ex, "[XamlLoader] ApplyAttributes failed for attribute {AttributeName} on {ElementName}", attribute.Name.LocalName, element.Name.LocalName);
                throw CreateXamlException(
                    $"Failed to apply attribute '{attribute.Name.LocalName}' on '{element.Name.LocalName}': {ex.Message}",
                    attribute,
                    ex,
                    diagnosticCode,
                    propertyName: attribute.Name.LocalName,
                    hint: hint,
                    elementName: element.Name.LocalName);
            }
        }

        Log.Debug("[XamlLoader] ApplyAttributes completed with {AttributeCount} attributes processed", attributeCount);
    }


    private static void AddResourceEntry(
        ResourceDictionary dictionary,
        XElement resourceElement,
        object? codeBehind,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] AddResourceEntry called for resource element {ElementName}", resourceElement.Name.LocalName);

        object resourceValue = null!;
        RunWithinResourceBuildContext(dictionary, resourceScope, () =>
        {
            resourceValue = BuildObject(resourceElement, codeBehind, resourceScope);
        });
        var resourceKey = GetResourceKey(resourceElement, resourceValue);
        Log.Debug("[XamlLoader] AddResourceEntry adding resource with key {ResourceKey}", resourceKey);
        dictionary[resourceKey] = resourceValue;
    }

    private static bool HasExplicitXamlKey(XElement element)
    {
        var result = element.Attributes().Any(attribute =>
            !attribute.IsNamespaceDeclaration &&
            attribute.Name.Namespace == XamlNamespace &&
            string.Equals(attribute.Name.LocalName, "Key", StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(attribute.Value));

        Log.Debug("[XamlLoader] HasExplicitXamlKey returning {Result} for element {ElementName}", result, element.Name.LocalName);
        return result;
    }


    private static void MergeResourceDictionaryContents(ResourceDictionary target, ResourceDictionary source)
    {
        Log.Debug("[XamlLoader] MergeResourceDictionaryContents called");

        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);

        var mergedEntries = new Dictionary<object, object>();
        var targetEntryCount = 0;
        foreach (var pair in target)
        {
            mergedEntries[pair.Key] = pair.Value;
            targetEntryCount++;
        }
        Log.Debug("[XamlLoader] MergeResourceDictionaryContents copied {TargetEntryCount} entries from target", targetEntryCount);

        var sourceEntryCount = 0;
        foreach (var pair in source)
        {
            mergedEntries[pair.Key] = pair.Value;
            sourceEntryCount++;
        }
        Log.Debug("[XamlLoader] MergeResourceDictionaryContents copied {SourceEntryCount} entries from source", sourceEntryCount);

        var mergedDictionaries = new List<ResourceDictionary>(target.MergedDictionaries.Count + source.MergedDictionaries.Count);
        var targetMergedCount = 0;
        foreach (var mergedDictionary in target.MergedDictionaries)
        {
            mergedDictionaries.Add(mergedDictionary);
            targetMergedCount++;
        }
        Log.Debug("[XamlLoader] MergeResourceDictionaryContents added {TargetMergedCount} merged dictionaries from target", targetMergedCount);

        var sourceMergedCount = 0;
        foreach (var mergedDictionary in source.MergedDictionaries)
        {
            mergedDictionaries.Add(mergedDictionary);
            sourceMergedCount++;
        }
        Log.Debug("[XamlLoader] MergeResourceDictionaryContents added {SourceMergedCount} merged dictionaries from source", sourceMergedCount);

        target.ReplaceContents(mergedEntries, mergedDictionaries);
        Log.Information("[XamlLoader] MergeResourceDictionaryContents completed, total entries={TotalEntries}, total mergedDictionaries={TotalMerged}", mergedEntries.Count, mergedDictionaries.Count);
    }


    private static object GetResourceKey(XElement resourceElement, object resourceValue)
    {
        Log.Debug("[XamlLoader] GetResourceKey called for resource element {ElementName}", resourceElement.Name.LocalName);

        var keyAttribute = resourceElement.Attributes()
            .FirstOrDefault(attribute =>
                !attribute.IsNamespaceDeclaration &&
                attribute.Name.Namespace == XamlNamespace &&
                string.Equals(attribute.Name.LocalName, "Key", StringComparison.Ordinal));

        if (keyAttribute != null && !string.IsNullOrWhiteSpace(keyAttribute.Value))
        {
            Log.Debug("[XamlLoader] GetResourceKey returning explicit key attribute value {Key}", keyAttribute.Value);
            return keyAttribute.Value;
        }

        if (resourceValue is Style style)
        {
            Log.Debug("[XamlLoader] GetResourceKey returning Style.TargetType {TargetType}", style.TargetType?.Name);
            return style.TargetType;
        }

        if (resourceValue is DataTemplate dataTemplate && dataTemplate.DataType != null)
        {
            Log.Debug("[XamlLoader] GetResourceKey returning DataTemplate.DataType {DataType}", dataTemplate.DataType);
            return dataTemplate.DataType;
        }

        Log.Error("[XamlLoader] GetResourceKey failed to determine key for resource element {ElementName}", resourceElement.Name.LocalName);
        throw new InvalidOperationException(
            $"Resource element '{resourceElement.Name.LocalName}' requires x:Key.");
    }


    private static bool TryParseStaticResourceKey(string valueText, out string key)
    {
        Log.Debug("[XamlLoader] TryParseStaticResourceKey called with valueText {ValueText}", valueText);

        key = string.Empty;
        if (!TryParseMarkupExtensionExpression(valueText, out var expression) ||
            !string.Equals(expression.Name, "StaticResource", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryParseStaticResourceKey returning false (not a StaticResource expression)");
            return false;
        }

        var keyText = expression.Body;
        Log.Debug("[XamlLoader] TryParseStaticResourceKey expression body: {KeyText}", keyText);

        if (keyText.StartsWith("Key=", StringComparison.OrdinalIgnoreCase))
        {
            keyText = keyText["Key=".Length..];
            Log.Debug("[XamlLoader] TryParseStaticResourceKey extracted key after 'Key=': {KeyText}", keyText);
        }

        keyText = keyText.Trim();
        if (string.IsNullOrWhiteSpace(keyText))
        {
            Log.Warning("[XamlLoader] TryParseStaticResourceKey key text is empty or whitespace");
            throw CreateXamlException("StaticResource markup requires a resource key.");
        }

        key = keyText;
        Log.Debug("[XamlLoader] TryParseStaticResourceKey returning true with key {Key}", key);
        return true;
    }


    private static bool TryParseDynamicResourceKey(string valueText, out string key)
    {
        Log.Debug("[XamlLoader] TryParseDynamicResourceKey called with valueText {ValueText}", valueText);

        key = string.Empty;
        if (!TryParseMarkupExtensionExpression(valueText, out var expression) ||
            !string.Equals(expression.Name, "DynamicResource", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryParseDynamicResourceKey returning false (not a DynamicResource expression)");
            return false;
        }

        var keyText = expression.Body;
        Log.Debug("[XamlLoader] TryParseDynamicResourceKey expression body: {KeyText}", keyText);

        if (keyText.StartsWith("ResourceKey=", StringComparison.OrdinalIgnoreCase))
        {
            keyText = keyText["ResourceKey=".Length..];
            Log.Debug("[XamlLoader] TryParseDynamicResourceKey extracted key after 'ResourceKey=': {KeyText}", keyText);
        }

        keyText = keyText.Trim();
        if (string.IsNullOrWhiteSpace(keyText))
        {
            Log.Warning("[XamlLoader] TryParseDynamicResourceKey key text is empty or whitespace");
            throw CreateXamlException("DynamicResource markup requires a resource key.");
        }

        key = keyText;
        Log.Debug("[XamlLoader] TryParseDynamicResourceKey returning true with key {Key}", key);
        return true;
    }

    private static object ResolveStaticResourceValue(string key, FrameworkElement? primaryScope, FrameworkElement? fallbackScope = null)
    {
        Log.Debug("[XamlLoader] ResolveStaticResourceValue called with key={Key}, primaryScope={HasPrimaryScope}, fallbackScope={HasFallbackScope}",
            key, primaryScope != null, fallbackScope != null);

        if (primaryScope != null &&
            ResourceResolver.TryFindResource(primaryScope, key, out var primaryResource, includeApplicationResources: false))
        {
            Log.Debug("[XamlLoader] ResolveStaticResourceValue found resource in primaryScope");
            return primaryResource!;
        }

        if (fallbackScope != null &&
            !ReferenceEquals(fallbackScope, primaryScope) &&
            ResourceResolver.TryFindResource(fallbackScope, key, out var fallbackResource, includeApplicationResources: false))
        {
            Log.Debug("[XamlLoader] ResolveStaticResourceValue found resource in fallbackScope");
            return fallbackResource!;
        }

        if (TryFindResourceInBuildContexts(key, out var resourceBuildValue))
        {
            Log.Debug("[XamlLoader] ResolveStaticResourceValue found resource in build contexts");
            return resourceBuildValue!;
        }

        if (TryFindResourceInConstructionScopes(key, primaryScope, fallbackScope, out var scopedResource))
        {
            Log.Debug("[XamlLoader] ResolveStaticResourceValue found resource in construction scopes");
            return scopedResource!;
        }

        if (CurrentLoadRootScope != null &&
            !ReferenceEquals(CurrentLoadRootScope, primaryScope) &&
            !ReferenceEquals(CurrentLoadRootScope, fallbackScope) &&
            ResourceResolver.TryFindResource(CurrentLoadRootScope, key, out var rootResource, includeApplicationResources: false))
        {
            Log.Debug("[XamlLoader] ResolveStaticResourceValue found resource in CurrentLoadRootScope");
            return rootResource!;
        }

        if (UiApplication.Current.Resources.TryGetValue(key, out var applicationResource))
        {
            Log.Debug("[XamlLoader] ResolveStaticResourceValue found resource in application resources");
            return applicationResource;
        }

        Log.Error("[XamlLoader] ResolveStaticResourceValue failed to find key {Key}", key);
        throw CreateXamlException($"StaticResource key '{key}' was not found.");
    }


    private static void EnsureDefaultApplicationResourcesInScope(FrameworkElement target)
    {
        Log.Debug("[XamlLoader] EnsureDefaultApplicationResourcesInScope called for target {TargetType}", target.GetType().Name);

        var defaults = GetDefaultApplicationResources();
        if (defaults == null)
        {
            Log.Debug("[XamlLoader] EnsureDefaultApplicationResourcesInScope no defaults available, returning");
            return;
        }

        MergeMissingResourceEntries(target.Resources, defaults);
        Log.Debug("[XamlLoader] EnsureDefaultApplicationResourcesInScope merged missing resources");
    }


    private static ResourceDictionary? GetDefaultApplicationResources()
    {
        Log.Debug("[XamlLoader] GetDefaultApplicationResources called");

        lock (DefaultApplicationResourceCacheLock)
        {
            if (HasAttemptedDefaultApplicationResourceLoad)
            {
                Log.Debug("[XamlLoader] GetDefaultApplicationResources returning cached result (already attempted load)");
                return DefaultApplicationResourceCache;
            }

            HasAttemptedDefaultApplicationResourceLoad = true;
            Log.Debug("[XamlLoader] GetDefaultApplicationResources marking load as attempted");

            var appMarkupPath = Path.Combine(AppContext.BaseDirectory, "App.xml");
            Log.Debug("[XamlLoader] GetDefaultApplicationResources checking for App.xml at {AppMarkupPath}", appMarkupPath);

            if (!File.Exists(appMarkupPath))
            {
                Log.Information("[XamlLoader] GetDefaultApplicationResources App.xml not found at {AppMarkupPath}", appMarkupPath);
                return null;
            }

            var document = ParseDocumentFile(appMarkupPath, "Failed to parse default App.xml document.");
            if (document.Root == null)
            {
                Log.Error("[XamlLoader] GetDefaultApplicationResources App.xml has no root element");
                throw CreateXamlException("Default App.xml document has no root element.", document);
            }

            var baseDirectory = Path.GetDirectoryName(Path.GetFullPath(appMarkupPath));
            Log.Debug("[XamlLoader] GetDefaultApplicationResources base directory: {BaseDirectory}", baseDirectory);

            RunWithinXamlBaseDirectory(baseDirectory, () =>
            {
                DefaultApplicationResourceCache = ParseApplicationResourcesDocument(document.Root);
            });

            Log.Information("[XamlLoader] GetDefaultApplicationResources successfully loaded default resources");
            return DefaultApplicationResourceCache;
        }
    }


    private static void MergeMissingResourceEntries(ResourceDictionary target, ResourceDictionary source)
    {
        Log.Debug("[XamlLoader] MergeMissingResourceEntries called");

        var mergedCount = 0;
        foreach (var pair in source)
        {
            if (!target.ContainsKey(pair.Key))
            {
                target[pair.Key] = pair.Value;
                mergedCount++;
            }
        }
        Log.Debug("[XamlLoader] MergeMissingResourceEntries added {MergedCount} missing entries from source", mergedCount);

        var mergedDictCount = 0;
        foreach (var merged in source.MergedDictionaries)
        {
            if (!ContainsMergedDictionaryReference(target, merged))
            {
                target.AddMergedDictionary(merged);
                mergedDictCount++;
            }
        }
        Log.Debug("[XamlLoader] MergeMissingResourceEntries added {MergedDictCount} missing merged dictionaries", mergedDictCount);
    }


    private static bool ContainsMergedDictionaryReference(ResourceDictionary dictionary, ResourceDictionary target)
    {
        Log.Debug("[XamlLoader] ContainsMergedDictionaryReference called");

        var visited = new HashSet<ResourceDictionary>();
        var result = ContainsMergedDictionaryReferenceCore(dictionary, target, visited);
        Log.Debug("[XamlLoader] ContainsMergedDictionaryReference returning {Result}", result);
        return result;
    }


    private static bool ContainsMergedDictionaryReferenceCore(
        ResourceDictionary dictionary,
        ResourceDictionary target,
        HashSet<ResourceDictionary> visited)
    {
        Log.Debug("[XamlLoader] ContainsMergedDictionaryReferenceCore called");

        if (!visited.Add(dictionary))
        {
            Log.Debug("[XamlLoader] ContainsMergedDictionaryReferenceCore dictionary already visited");
            return false;
        }

        var mergedCount = 0;
        foreach (var merged in dictionary.MergedDictionaries)
        {
            mergedCount++;
            if (ReferenceEquals(merged, target))
            {
                Log.Debug("[XamlLoader] ContainsMergedDictionaryReferenceCore found direct reference");
                return true;
            }

            if (ContainsMergedDictionaryReferenceCore(merged, target, visited))
            {
                Log.Debug("[XamlLoader] ContainsMergedDictionaryReferenceCore found nested reference");
                return true;
            }
        }
        Log.Debug("[XamlLoader] ContainsMergedDictionaryReferenceCore checked {MergedCount} merged dictionaries, no match found", mergedCount);

        return false;
    }


    private static ResourceDictionary LoadResourceDictionaryFromSource(
        string source,
        object? codeBehind,
        FrameworkElement? resourceScope,
        XObject? location)
    {
        Log.Debug("[XamlLoader] LoadResourceDictionaryFromSource called with source={Source}", source);

        var resolvedPath = ResolveXamlSourcePath(source, location);
        Log.Debug("[XamlLoader] LoadResourceDictionaryFromSource resolved path: {ResolvedPath}", resolvedPath);

        if (HasActiveResourceDictionarySourcePath(resolvedPath))
        {
            Log.Error("[XamlLoader] LoadResourceDictionaryFromSource detected cycle for path {ResolvedPath}", resolvedPath);
            throw CreateXamlException(
                $"ResourceDictionary Source cycle detected for '{resolvedPath}'.",
                location);
        }

        if (!File.Exists(resolvedPath))
        {
            Log.Error("[XamlLoader] LoadResourceDictionaryFromSource file not found {ResolvedPath}", resolvedPath);
            throw CreateXamlException($"ResourceDictionary source '{source}' was not found at '{resolvedPath}'.", location);
        }

        var result = RunWithinResourceDictionarySourcePath(resolvedPath, () =>
        {
            var document = ParseDocumentFile(resolvedPath, $"Failed to parse ResourceDictionary source '{resolvedPath}'.");
            var root = document.Root;
            if (root == null ||
                !string.Equals(root.Name.LocalName, nameof(ResourceDictionary), StringComparison.Ordinal))
            {
                Log.Error("[XamlLoader] LoadResourceDictionaryFromSource root element is not ResourceDictionary");
                throw CreateXamlException(
                    $"ResourceDictionary source '{resolvedPath}' must have a ResourceDictionary root element.",
                    location);
            }

            ResourceDictionary dictionary = null!;
            var baseDirectory = Path.GetDirectoryName(resolvedPath);
            RunWithinXamlBaseDirectory(baseDirectory, () =>
            {
                RunWithinResourceBuildContext(new ResourceDictionary(), resourceScope, () =>
                {
                    dictionary = (ResourceDictionary)BuildObject(root, codeBehind, resourceScope);
                });
            });
            return dictionary;
        });

        Log.Information("[XamlLoader] LoadResourceDictionaryFromSource successfully loaded from {Source}", source);
        return result;
    }


    private static string ResolveXamlSourcePath(string source, XObject? location)
    {
        Log.Debug("[XamlLoader] ResolveXamlSourcePath called with source={Source}", source);

        if (string.IsNullOrWhiteSpace(source))
        {
            Log.Warning("[XamlLoader] ResolveXamlSourcePath source is empty or whitespace");
            throw CreateXamlException("ResourceDictionary Source cannot be empty.", location);
        }

        var trimmed = source.Trim();
        Log.Debug("[XamlLoader] ResolveXamlSourcePath trimmed source: {Trimmed}", trimmed);

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var absoluteUri) && absoluteUri.IsFile)
        {
            var fullPath = Path.GetFullPath(absoluteUri.LocalPath);
            Log.Debug("[XamlLoader] ResolveXamlSourcePath returning absolute path: {FullPath}", fullPath);
            return fullPath;
        }

        if (Path.IsPathRooted(trimmed))
        {
            var fullPath = Path.GetFullPath(trimmed);
            Log.Debug("[XamlLoader] ResolveXamlSourcePath returning rooted path: {FullPath}", fullPath);
            return fullPath;
        }

        if (CurrentXamlBaseDirectories == null || CurrentXamlBaseDirectories.Count == 0)
        {
            Log.Error("[XamlLoader] ResolveXamlSourcePath relative path with no XAML base directory context");
            throw CreateXamlException(
                $"Relative ResourceDictionary Source '{trimmed}' requires loading from a file-based XAML context.",
                location);
        }

        var combinedPath = Path.GetFullPath(Path.Combine(CurrentXamlBaseDirectories.Peek(), trimmed));
        Log.Debug("[XamlLoader] ResolveXamlSourcePath returning combined path: {CombinedPath}", combinedPath);
        return combinedPath;
    }


    private static void RunWithinXamlBaseDirectory(string? directory, Action action)
    {
        Log.Debug("[XamlLoader] RunWithinXamlBaseDirectory called with directory={Directory}", directory);

        if (string.IsNullOrWhiteSpace(directory))
        {
            Log.Debug("[XamlLoader] RunWithinXamlBaseDirectory directory is empty, executing action directly");
            action();
            return;
        }

        CurrentXamlBaseDirectories ??= new Stack<string>();
        var normalized = Path.GetFullPath(directory);
        CurrentXamlBaseDirectories.Push(normalized);
        Log.Debug("[XamlLoader] RunWithinXamlBaseDirectory pushed {Normalized}, stack count={Count}", normalized, CurrentXamlBaseDirectories.Count);

        try
        {
            action();
            Log.Debug("[XamlLoader] RunWithinXamlBaseDirectory action completed");
        }
        finally
        {
            _ = CurrentXamlBaseDirectories.Pop();
            Log.Debug("[XamlLoader] RunWithinXamlBaseDirectory popped, stack count={Count}", CurrentXamlBaseDirectories.Count);
        }
    }


    private static void RunWithinConstructionScope(FrameworkElement? scope, Action action)
    {
        Log.Debug("[XamlLoader] RunWithinConstructionScope called with scope={ScopeType}", scope?.GetType().Name ?? "null");

        if (scope == null)
        {
            Log.Debug("[XamlLoader] RunWithinConstructionScope scope is null, executing action directly");
            action();
            return;
        }

        CurrentConstructionScopes ??= new Stack<FrameworkElement>();
        if (CurrentConstructionScopes.Count == 0)
        {
            CurrentConstructionRootScope = scope;
            Log.Debug("[XamlLoader] RunWithinConstructionScope set root scope");
        }

        CurrentConstructionScopes.Push(scope);
        Log.Debug("[XamlLoader] RunWithinConstructionScope pushed, stack count={Count}", CurrentConstructionScopes.Count);

        try
        {
            action();
            Log.Debug("[XamlLoader] RunWithinConstructionScope action completed");
        }
        finally
        {
            CurrentConstructionScopes.Pop();
            Log.Debug("[XamlLoader] RunWithinConstructionScope popped, stack count={Count}", CurrentConstructionScopes.Count);

            if (CurrentConstructionScopes.Count == 0)
            {
                CurrentConstructionRootScope = null;
                Log.Debug("[XamlLoader] RunWithinConstructionScope cleared root scope");
            }
        }
    }


    private static bool TryFindResourceInConstructionScopes(
        object key,
        FrameworkElement? primaryScope,
        FrameworkElement? fallbackScope,
        out object? resource)
    {
        Log.Debug("[XamlLoader] TryFindResourceInConstructionScopes called with key={Key}", key);

        if (CurrentConstructionScopes == null || CurrentConstructionScopes.Count == 0)
        {
            Log.Debug("[XamlLoader] TryFindResourceInConstructionScopes no construction scopes available");
            resource = null;
            return false;
        }

        var scopeCount = 0;
        foreach (var scope in CurrentConstructionScopes)
        {
            scopeCount++;
            if (ReferenceEquals(scope, primaryScope) || ReferenceEquals(scope, fallbackScope))
            {
                Log.Debug("[XamlLoader] TryFindResourceInConstructionScopes skipping scope {ScopeCount} (primary or fallback)", scopeCount);
                continue;
            }

            if (scope.Resources.TryGetValue(key, out var value))
            {
                Log.Debug("[XamlLoader] TryFindResourceInConstructionScopes found resource in scope {ScopeCount}", scopeCount);
                resource = value;
                return true;
            }
        }

        Log.Debug("[XamlLoader] TryFindResourceInConstructionScopes checked {ScopeCount} scopes, resource not found", scopeCount);
        resource = null;
        return false;
    }


    private static bool TryFindResourceInBuildContexts(object key, out object? resource)
    {
        Log.Debug("[XamlLoader] TryFindResourceInBuildContexts called with key={Key}", key);

        if (CurrentResourceBuildContexts == null || CurrentResourceBuildContexts.Count == 0)
        {
            Log.Debug("[XamlLoader] TryFindResourceInBuildContexts no build contexts available");
            resource = null;
            return false;
        }

        var contextCount = 0;
        foreach (var context in CurrentResourceBuildContexts)
        {
            contextCount++;
            if (context.TryResolve(key, out resource))
            {
                Log.Debug("[XamlLoader] TryFindResourceInBuildContexts found resource in context {ContextCount}", contextCount);
                return true;
            }
        }

        Log.Debug("[XamlLoader] TryFindResourceInBuildContexts checked {ContextCount} contexts, resource not found", contextCount);
        resource = null;
        return false;
    }


    private static void RunWithinResourceBuildContext(
        ResourceDictionary dictionary,
        FrameworkElement? parentScope,
        Action action)
    {
        Log.Debug("[XamlLoader] RunWithinResourceBuildContext called");

        CurrentResourceBuildContexts ??= new Stack<XamlResourceBuildContext>();
        CurrentResourceBuildContexts.Push(new XamlResourceBuildContext(dictionary, parentScope));
        Log.Debug("[XamlLoader] RunWithinResourceBuildContext pushed context, stack count={Count}", CurrentResourceBuildContexts.Count);

        try
        {
            action();
            Log.Debug("[XamlLoader] RunWithinResourceBuildContext action completed");
        }
        finally
        {
            CurrentResourceBuildContexts.Pop();
            Log.Debug("[XamlLoader] RunWithinResourceBuildContext popped, stack count={Count}", CurrentResourceBuildContexts.Count);

            if (CurrentResourceBuildContexts.Count == 0)
            {
                CurrentResourceBuildContexts = null;
                Log.Debug("[XamlLoader] RunWithinResourceBuildContext cleared stack");
            }
        }
    }


    private static object CoerceResolvedResourceValue(object resolved, Type targetType, string location)
    {
        Log.Debug("[XamlLoader] CoerceResolvedResourceValue called for location {Location}, targetType={TargetType}", location, targetType.Name);

        if (targetType == typeof(object))
        {
            Log.Debug("[XamlLoader] CoerceResolvedResourceValue target is object, returning resolved directly");
            return resolved;
        }

        if (resolved != null && targetType.IsInstanceOfType(resolved))
        {
            Log.Debug("[XamlLoader] CoerceResolvedResourceValue resolved is already instance of target type");
            return resolved;
        }

        if (resolved is string text)
        {
            Log.Debug("[XamlLoader] CoerceResolvedResourceValue resolved is string, converting to {TargetType}", targetType.Name);
            return ConvertValue(text, targetType);
        }

        if (DependencyValueCoercion.TryCoerce(resolved, targetType, out var coerced))
        {
            Log.Debug("[XamlLoader] CoerceResolvedResourceValue coerced to {TargetType}", targetType.Name);
            return coerced!;
        }

        Log.Error("[XamlLoader] CoerceResolvedResourceValue failed, resolved type={ResolvedType}, target type={TargetType}",
            resolved?.GetType().Name ?? "null", targetType.Name);
        throw new InvalidOperationException(
            $"Resource value for '{location}' is of type '{resolved?.GetType().Name ?? "null"}' and cannot be assigned to '{targetType.Name}'.");
    }


}
