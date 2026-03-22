using System;
using System.Collections.Generic;
using System.Xml.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static Type ResolveTypeReference(string rawValue)
    {
        Log.Debug("[XamlLoader] ResolveTypeReference entered with rawValue={RawValue}", rawValue);

        var trimmed = rawValue.Trim();
        Log.Debug("[XamlLoader] ResolveTypeReference trimmed={Trimmed}", trimmed);

        if (trimmed.StartsWith("{", StringComparison.Ordinal) &&
            trimmed.EndsWith("}", StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] ResolveTypeReference detected curly brace syntax wrapper");
            var body = trimmed[1..^1].Trim();
            if (body.StartsWith("x:Type", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ResolveTypeReference detected x:Type markup extension");
                trimmed = body["x:Type".Length..].Trim();
                Log.Debug("[XamlLoader] ResolveTypeReference after x:Type removal trimmed={Trimmed}", trimmed);
            }
        }

        if (trimmed.StartsWith("x:", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] ResolveTypeReference stripping x: prefix");
            trimmed = trimmed[2..];
            Log.Debug("[XamlLoader] ResolveTypeReference after x: strip trimmed={Trimmed}", trimmed);
        }

        if (string.Equals(trimmed, "String", StringComparison.OrdinalIgnoreCase))
        {
            Log.Information("[XamlLoader] ResolveTypeReference resolved to String");
            return typeof(string);
        }

        if (string.Equals(trimmed, "Int32", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Int", StringComparison.OrdinalIgnoreCase))
        {
            Log.Information("[XamlLoader] ResolveTypeReference resolved to Int32 for value={Trimmed}", trimmed);
            return typeof(int);
        }

        if (string.Equals(trimmed, "Single", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Float", StringComparison.OrdinalIgnoreCase))
        {
            Log.Information("[XamlLoader] ResolveTypeReference resolved to Single for value={Trimmed}", trimmed);
            return typeof(float);
        }

        if (string.Equals(trimmed, "Boolean", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Bool", StringComparison.OrdinalIgnoreCase))
        {
            Log.Information("[XamlLoader] ResolveTypeReference resolved to Boolean for value={Trimmed}", trimmed);
            return typeof(bool);
        }

        if (string.Equals(trimmed, "Object", StringComparison.OrdinalIgnoreCase))
        {
            Log.Information("[XamlLoader] ResolveTypeReference resolved to Object");
            return typeof(object);
        }

        Log.Debug("[XamlLoader] ResolveTypeReference falling through to ResolveElementType for elementName={Trimmed}", trimmed);
        var result = ResolveElementType(trimmed);
        Log.Debug("[XamlLoader] ResolveTypeReference exiting with type={TypeName}", result.Name);
        return result;
    }

    private static object? ResolveBindingSourceValue(string rawValue, FrameworkElement? resourceScope, XObject? location = null)
    {
        Log.Debug("[XamlLoader] ResolveBindingSourceValue entered with rawValue={RawValue}, resourceScope={HasResourceScope}, location={HasLocation}",
            rawValue, resourceScope != null, location != null);

        if (TryParseStaticResourceKey(rawValue, out var staticResourceKey))
        {
            Log.Debug("[XamlLoader] ResolveBindingSourceValue parsed static resource key={StaticResourceKey}", staticResourceKey);
            var result = ResolveStaticResourceValue(staticResourceKey, resourceScope);
            Log.Debug("[XamlLoader] ResolveBindingSourceValue exiting with static resource result={ResultType}", result?.GetType().Name ?? "null");
            return result;
        }

        if (TryResolveXStatic(rawValue, out var xStaticResolved))
        {
            Log.Debug("[XamlLoader] ResolveBindingSourceValue resolved x:Static result={ResultType}", xStaticResolved?.GetType().Name ?? "null");
            return xStaticResolved;
        }

        if (TryResolveXType(rawValue, out var xType))
        {
            Log.Debug("[XamlLoader] ResolveBindingSourceValue resolved x:Type result={TypeName}", xType?.Name ?? "null");
            return xType;
        }

        if (TryResolveXNull(rawValue, out var isXNull) && isXNull)
        {
            Log.Debug("[XamlLoader] ResolveBindingSourceValue resolved x:Null");
            return null;
        }

        if (TryResolveXReference(rawValue, resourceScope, out var xReferenceValue, location))
        {
            Log.Debug("[XamlLoader] ResolveBindingSourceValue resolved x:Reference result={ResultType}", xReferenceValue?.GetType().Name ?? "null");
            return xReferenceValue;
        }

        if (IsMarkupExtensionSyntax(rawValue))
        {
            Log.Warning("[XamlLoader] ResolveBindingSourceValue detected unsupported markup extension in rawValue={RawValue}", rawValue);
            ThrowUnsupportedMarkupExtension(rawValue, $"binding option '{nameof(Binding.Source)}' or '{nameof(Binding.ConverterParameter)}'");
        }

        Log.Debug("[XamlLoader] ResolveBindingSourceValue falling through to ParseLooseValue");
        var looseResult = ParseLooseValue(rawValue);
        Log.Debug("[XamlLoader] ResolveBindingSourceValue exiting with loose result={ResultType}", looseResult?.GetType().Name ?? "null");
        return looseResult;
    }


    private static object CreateObjectInstance(Type type, XObject? location)
    {
        Log.Debug("[XamlLoader] CreateObjectInstance entered with type={TypeName}, location={HasLocation}", type.Name, location != null);

        var instance = XamlObjectFactory.CreateInstance(type);
        Log.Debug("[XamlLoader] CreateObjectInstance factory returned instance={InstanceType}", instance?.GetType().Name ?? "null");

        if (instance != null)
        {
            Log.Information("[XamlLoader] CreateObjectInstance successfully created instance of type={TypeName}", type.Name);
            return instance;
        }

        Log.Error("[XamlLoader] CreateObjectInstance failed to create instance of type={TypeName}", type.Name);
        throw CreateXamlException($"Could not create instance of '{type.Name}'.", location);
    }


    private static Type ResolveElementType(string elementName)
    {
        Log.Debug("[XamlLoader] ResolveElementType entered with elementName={ElementName}", elementName);

        if (TypeByName.TryGetValue(elementName, out var type))
        {
            Log.Information("[XamlLoader] ResolveElementType resolved element={ElementName} to type={TypeName}", elementName, type.Name);
            return type;
        }

        Log.Warning("[XamlLoader] ResolveElementType failed to resolve element={ElementName}", elementName);
        throw CreateXamlException(
            $"XAML element '{elementName}' could not be resolved.",
            code: XamlDiagnosticCode.UnknownElement,
            elementName: elementName,
            hint: "Ensure the element type is public and mapped in the XAML type map.");
    }


    private static Dictionary<string, Type> BuildTypeMap()
    {
        Log.Information("[XamlLoader] BuildTypeMap started");

        var map = new Dictionary<string, Type>(StringComparer.Ordinal);
        Log.Debug("[XamlLoader] BuildTypeMap initialized empty dictionary");

        var types = UiAssembly.GetTypes();
        Log.Debug("[XamlLoader] BuildTypeMap retrieved {TypeCount} types from assembly", types.Length);

        var publicTypeCount = 0;
        var mappedTypeCount = 0;
        foreach (var type in types)
        {
            if (!type.IsPublic)
            {
                Log.Debug("[XamlLoader] BuildTypeMap skipping non-public type={TypeName}", type.Name);
                continue;
            }

            publicTypeCount++;
            map[type.Name] = type;
            mappedTypeCount++;
            Log.Debug("[XamlLoader] BuildTypeMap added public type name={TypeName} -> {MappedTypeName}", type.Name, type.FullName);
        }

        Log.Debug("[XamlLoader] BuildTypeMap added {PublicTypeCount} public types to map", publicTypeCount);

        map["Rectangle"] = typeof(RectangleShape);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Rectangle -> RectangleShape");
        map["Ellipse"] = typeof(EllipseShape);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Ellipse -> EllipseShape");
        map["Line"] = typeof(LineShape);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Line -> LineShape");
        map["Polygon"] = typeof(PolygonShape);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Polygon -> PolygonShape");
        map["Polyline"] = typeof(PolylineShape);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Polyline -> PolylineShape");
        map["Path"] = typeof(PathShape);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Path -> PathShape");
        map["Geometry"] = typeof(Geometry);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Geometry -> Geometry");
        map["Color"] = typeof(Color);
        Log.Debug("[XamlLoader] BuildTypeMap mapped Color -> Color");
        map[nameof(SolidColorBrush)] = typeof(SolidColorBrush);
        Log.Debug("[XamlLoader] BuildTypeMap mapped SolidColorBrush -> SolidColorBrush");
        map[nameof(GridViewRowPresenter)] = typeof(GridViewRowPresenter);
        Log.Debug("[XamlLoader] BuildTypeMap mapped GridViewRowPresenter -> GridViewRowPresenter");

        Log.Information("[XamlLoader] BuildTypeMap completed with {TotalMappedCount} types (including {AliasCount} aliased)", mappedTypeCount + 10, 10);
        return map;
    }


}