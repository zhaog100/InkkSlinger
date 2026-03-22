using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static Binding ParseBindingMarkup(string rawMarkup, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] ParseBindingMarkup entry: rawMarkup={RawMarkup}, resourceScope={ResourceScope}", rawMarkup, resourceScope?.GetType().Name ?? (object)null);

        if (!TryParseMarkupExtensionExpression(rawMarkup, out var expression) ||
            !string.Equals(expression.Name, "Binding", StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning("[XamlLoader] ParseBindingMarkup throwing: Binding markup '{RawMarkup}' is invalid", rawMarkup);
            throw CreateXamlException($"Binding markup '{rawMarkup}' is invalid.");
        }

        var result = ParseBinding(expression.Body, typeof(object), resourceScope);
        Log.Debug("[XamlLoader] ParseBindingMarkup exit: returning Binding");
        return result;
    }


    private static Type ResolveStyleTargetType(string targetTypeText)
    {
        Log.Debug("[XamlLoader] ResolveStyleTargetType entry: targetTypeText={TargetTypeText}", targetTypeText);

        if (TryResolveXType(targetTypeText, out var xType))
        {
            Log.Debug("[XamlLoader] ResolveStyleTargetType exit: resolved via TryResolveXType, type={TypeName}", xType.Name);
            return xType;
        }

        var trimmed = targetTypeText.Trim();
        Log.Debug("[XamlLoader] ResolveStyleTargetType: TryResolveXType failed, trimmed={Trimmed}", trimmed);

        var result = ResolveElementType(trimmed);
        Log.Debug("[XamlLoader] ResolveStyleTargetType exit: resolved via ResolveElementType, type={TypeName}", result.Name);
        return result;
    }


    private static string GetRequiredAttributeValue(XElement element, string attributeName)
    {
        Log.Debug("[XamlLoader] GetRequiredAttributeValue entry: element={ElementName}, attributeName={AttributeName}", element.Name.LocalName, attributeName);

        var value = GetOptionalAttributeValue(element, attributeName);
        Log.Debug("[XamlLoader] GetRequiredAttributeValue: GetOptionalAttributeValue returned: {Value}", value ?? (object)"null");

        if (string.IsNullOrWhiteSpace(value))
        {
            Log.Warning("[XamlLoader] GetRequiredAttributeValue throwing: Element '{ElementName}' requires attribute '{AttributeName}'", element.Name.LocalName, attributeName);
            throw CreateXamlException(
                $"Element '{element.Name.LocalName}' requires attribute '{attributeName}'.",
                element);
        }

        Log.Debug("[XamlLoader] GetRequiredAttributeValue exit: returning value");
        return value;
    }


    private static string? GetOptionalAttributeValue(XElement element, string attributeName)
    {
        Log.Debug("[XamlLoader] GetOptionalAttributeValue entry: element={ElementName}, attributeName={AttributeName}", element.Name.LocalName, attributeName);

        foreach (var attribute in element.Attributes())
        {
            Log.Debug("[XamlLoader] GetOptionalAttributeValue: inspecting attribute={AttributeName}, namespace={Namespace}", attribute.Name.LocalName, attribute.Name.NamespaceName);

            if (attribute.IsNamespaceDeclaration || !string.IsNullOrEmpty(attribute.Name.NamespaceName))
            {
                Log.Debug("[XamlLoader] GetOptionalAttributeValue: skipping namespace declaration or namespaced attribute");
                continue;
            }

            if (string.Equals(attribute.Name.LocalName, attributeName, StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] GetOptionalAttributeValue exit: found match, returning value={Value}", attribute.Value);
                return attribute.Value;
            }
        }

        Log.Debug("[XamlLoader] GetOptionalAttributeValue exit: no match found, returning null");
        return null;
    }


    private static Binding ParseBinding(string bindingBody, Type targetPropertyType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] ParseBinding entry: bindingBody={BindingBody}, targetPropertyType={TargetPropertyType}, resourceScope={ResourceScope}", bindingBody, targetPropertyType.Name, resourceScope?.GetType().Name ?? (object)null);

        var binding = new Binding();
        var hasSourceSelector = false;
        var hasElementNameSelector = false;
        var hasRelativeSourceSelector = false;

        Log.Debug("[XamlLoader] ParseBinding: initialized binding, hasSourceSelector={HasSourceSelector}, hasElementNameSelector={HasElementNameSelector}, hasRelativeSourceSelector={HasRelativeSourceSelector}", hasSourceSelector, hasElementNameSelector, hasRelativeSourceSelector);

        if (string.IsNullOrWhiteSpace(bindingBody))
        {
            Log.Debug("[XamlLoader] ParseBinding exit: early return due to empty bindingBody, returning empty Binding");
            return binding;
        }

        var segments = SplitBindingSegments(bindingBody);
        Log.Debug("[XamlLoader] ParseBinding: split into {Count} segments", segments.Count);

        var index = 0;
        if (segments.Count > 0 && !segments[0].Contains('=', StringComparison.Ordinal))
        {
            binding.Path = segments[0];
            index = 1;
            Log.Debug("[XamlLoader] ParseBinding: first segment is path (no '='), binding.Path={Path}, index={Index}", binding.Path, index);
        }

        for (var i = index; i < segments.Count; i++)
        {
            var segment = segments[i];
            var equalsIndex = segment.IndexOf('=');
            Log.Debug("[XamlLoader] ParseBinding loop: i={I}, segment={Segment}, equalsIndex={EqualsIndex}", i, segment, equalsIndex);

            if (equalsIndex <= 0 || equalsIndex == segment.Length - 1)
            {
                Log.Warning("[XamlLoader] ParseBinding throwing: Binding segment '{Segment}' is invalid", segment);
                throw CreateXamlException($"Binding segment '{segment}' is invalid.");
            }

            var key = segment[..equalsIndex].Trim();
            var rawValue = segment[(equalsIndex + 1)..].Trim();
            Log.Debug("[XamlLoader] ParseBinding: parsed key={Key}, rawValue={RawValue}", key, rawValue);

            if (string.Equals(key, nameof(Binding.Source), StringComparison.OrdinalIgnoreCase))
            {
                hasSourceSelector = true;
                Log.Debug("[XamlLoader] ParseBinding: hasSourceSelector set to true");
            }
            else if (string.Equals(key, nameof(Binding.ElementName), StringComparison.OrdinalIgnoreCase))
            {
                hasElementNameSelector = true;
                Log.Debug("[XamlLoader] ParseBinding: hasElementNameSelector set to true");
            }
            else if (string.Equals(key, "RelativeSource", StringComparison.OrdinalIgnoreCase))
            {
                hasRelativeSourceSelector = true;
                Log.Debug("[XamlLoader] ParseBinding: hasRelativeSourceSelector set to true");
            }

            if (TryApplyBindingOption(binding, key, rawValue, targetPropertyType, resourceScope))
            {
                Log.Debug("[XamlLoader] ParseBinding: TryApplyBindingOption returned true for key={Key}", key);
                continue;
            }

            Log.Warning("[XamlLoader] ParseBinding throwing: Binding key '{Key}' is not supported", key);
            throw CreateXamlException($"Binding key '{key}' is not supported.");
        }

        Log.Debug("[XamlLoader] ParseBinding: calling ValidateBindingSourceSelectorConflict, hasSourceSelector={HasSourceSelector}, hasElementNameSelector={HasElementNameSelector}, hasRelativeSourceSelector={HasRelativeSourceSelector}", hasSourceSelector, hasElementNameSelector, hasRelativeSourceSelector);

        ValidateBindingSourceSelectorConflict(
            binding,
            sourceSelectorSpecified: hasSourceSelector,
            elementNameSelectorSpecified: hasElementNameSelector,
            relativeSourceSelectorSpecified: hasRelativeSourceSelector);

        Log.Debug("[XamlLoader] ParseBinding exit: returning parsed Binding");
        return binding;
    }


    private static bool TryApplyBindingOption(
        Binding binding,
        string key,
        string rawValue,
        Type targetPropertyType,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyBindingOption entry: key={Key}, rawValue={RawValue}, targetPropertyType={TargetPropertyType}", key, rawValue, targetPropertyType.Name);

        if (string.Equals(key, nameof(Binding.Path), StringComparison.OrdinalIgnoreCase))
        {
            binding.Path = rawValue;
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied Path={Path}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, nameof(Binding.Mode), StringComparison.OrdinalIgnoreCase))
        {
            binding.Mode = ParseEnumValue<BindingMode>(rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied Mode={Mode}, returning true", binding.Mode);
            return true;
        }

        if (string.Equals(key, nameof(Binding.UpdateSourceTrigger), StringComparison.OrdinalIgnoreCase))
        {
            binding.UpdateSourceTrigger = ParseEnumValue<UpdateSourceTrigger>(rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied UpdateSourceTrigger={UpdateSourceTrigger}, returning true", binding.UpdateSourceTrigger);
            return true;
        }

        if (string.Equals(key, nameof(Binding.FallbackValue), StringComparison.OrdinalIgnoreCase))
        {
            binding.FallbackValue = targetPropertyType == typeof(object)
                ? ParseLooseValue(rawValue)
                : ConvertValue(rawValue, targetPropertyType);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied FallbackValue, targetPropertyType={TargetPropertyType}, returning true", targetPropertyType.Name);
            return true;
        }

        if (string.Equals(key, nameof(Binding.TargetNullValue), StringComparison.OrdinalIgnoreCase))
        {
            binding.TargetNullValue = targetPropertyType == typeof(object)
                ? ParseLooseValue(rawValue)
                : ConvertValue(rawValue, targetPropertyType);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied TargetNullValue, targetPropertyType={TargetPropertyType}, returning true", targetPropertyType.Name);
            return true;
        }

        if (string.Equals(key, nameof(Binding.Source), StringComparison.OrdinalIgnoreCase))
        {
            binding.Source = ResolveBindingSourceValue(rawValue, resourceScope);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied Source, returning true");
            return true;
        }

        if (string.Equals(key, nameof(Binding.ElementName), StringComparison.OrdinalIgnoreCase))
        {
            binding.ElementName = rawValue;
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied ElementName={ElementName}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, "RelativeSource", StringComparison.OrdinalIgnoreCase))
        {
            ApplyRelativeSource(binding, rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied RelativeSource, returning true");
            return true;
        }

        if (string.Equals(key, nameof(Binding.Converter), StringComparison.OrdinalIgnoreCase))
        {
            binding.Converter = ResolveBindingResource<IValueConverter>(rawValue, resourceScope, nameof(Binding.Converter));
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied Converter, returning true");
            return true;
        }

        if (string.Equals(key, nameof(Binding.ConverterParameter), StringComparison.OrdinalIgnoreCase))
        {
            binding.ConverterParameter = ResolveBindingSourceValue(rawValue, resourceScope);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied ConverterParameter, returning true");
            return true;
        }

        if (string.Equals(key, nameof(Binding.ConverterCulture), StringComparison.OrdinalIgnoreCase))
        {
            binding.ConverterCulture = CultureInfo.GetCultureInfo(rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied ConverterCulture={Culture}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, nameof(Binding.ValidatesOnDataErrors), StringComparison.OrdinalIgnoreCase))
        {
            binding.ValidatesOnDataErrors = bool.Parse(rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied ValidatesOnDataErrors={Value}, returning true", binding.ValidatesOnDataErrors);
            return true;
        }

        if (string.Equals(key, nameof(Binding.ValidatesOnNotifyDataErrors), StringComparison.OrdinalIgnoreCase))
        {
            binding.ValidatesOnNotifyDataErrors = bool.Parse(rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied ValidatesOnNotifyDataErrors={Value}, returning true", binding.ValidatesOnNotifyDataErrors);
            return true;
        }

        if (string.Equals(key, nameof(Binding.ValidatesOnExceptions), StringComparison.OrdinalIgnoreCase))
        {
            binding.ValidatesOnExceptions = bool.Parse(rawValue);
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied ValidatesOnExceptions={Value}, returning true", binding.ValidatesOnExceptions);
            return true;
        }

        if (string.Equals(key, nameof(Binding.BindingGroupName), StringComparison.OrdinalIgnoreCase))
        {
            binding.BindingGroupName = rawValue;
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied BindingGroupName={BindingGroupName}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, nameof(Binding.UpdateSourceExceptionFilter), StringComparison.OrdinalIgnoreCase))
        {
            binding.UpdateSourceExceptionFilter = ResolveBindingResource<UpdateSourceExceptionFilterCallback>(
                rawValue,
                resourceScope,
                nameof(Binding.UpdateSourceExceptionFilter));
            Log.Debug("[XamlLoader] TryApplyBindingOption: Applied UpdateSourceExceptionFilter, returning true");
            return true;
        }

        Log.Debug("[XamlLoader] TryApplyBindingOption exit: key '{Key}' not matched, returning false", key);
        return false;
    }


    private static bool TryApplyMultiBindingOption(
        MultiBinding multiBinding,
        string key,
        string rawValue,
        Type targetPropertyType,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyMultiBindingOption entry: key={Key}, rawValue={RawValue}, targetPropertyType={TargetPropertyType}", key, rawValue, targetPropertyType.Name);

        if (string.Equals(key, nameof(MultiBinding.Mode), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.Mode = ParseEnumValue<BindingMode>(rawValue);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied Mode={Mode}, returning true", multiBinding.Mode);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.UpdateSourceTrigger), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.UpdateSourceTrigger = ParseEnumValue<UpdateSourceTrigger>(rawValue);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied UpdateSourceTrigger={UpdateSourceTrigger}, returning true", multiBinding.UpdateSourceTrigger);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.FallbackValue), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.FallbackValue = targetPropertyType == typeof(object)
                ? ParseLooseValue(rawValue)
                : ConvertValue(rawValue, targetPropertyType);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied FallbackValue, returning true");
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.TargetNullValue), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.TargetNullValue = targetPropertyType == typeof(object)
                ? ParseLooseValue(rawValue)
                : ConvertValue(rawValue, targetPropertyType);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied TargetNullValue, returning true");
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.Converter), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.Converter = ResolveBindingResource<IMultiValueConverter>(rawValue, resourceScope, nameof(MultiBinding.Converter));
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied Converter, returning true");
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.ConverterParameter), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.ConverterParameter = ResolveBindingSourceValue(rawValue, resourceScope);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied ConverterParameter, returning true");
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.ConverterCulture), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.ConverterCulture = CultureInfo.GetCultureInfo(rawValue);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied ConverterCulture={Culture}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.ValidatesOnDataErrors), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.ValidatesOnDataErrors = bool.Parse(rawValue);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied ValidatesOnDataErrors={Value}, returning true", multiBinding.ValidatesOnDataErrors);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.ValidatesOnNotifyDataErrors), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.ValidatesOnNotifyDataErrors = bool.Parse(rawValue);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied ValidatesOnNotifyDataErrors={Value}, returning true", multiBinding.ValidatesOnNotifyDataErrors);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.ValidatesOnExceptions), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.ValidatesOnExceptions = bool.Parse(rawValue);
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied ValidatesOnExceptions={Value}, returning true", multiBinding.ValidatesOnExceptions);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.BindingGroupName), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.BindingGroupName = rawValue;
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied BindingGroupName={BindingGroupName}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, nameof(MultiBinding.UpdateSourceExceptionFilter), StringComparison.OrdinalIgnoreCase))
        {
            multiBinding.UpdateSourceExceptionFilter = ResolveBindingResource<UpdateSourceExceptionFilterCallback>(
                rawValue,
                resourceScope,
                nameof(MultiBinding.UpdateSourceExceptionFilter));
            Log.Debug("[XamlLoader] TryApplyMultiBindingOption: Applied UpdateSourceExceptionFilter, returning true");
            return true;
        }

        Log.Debug("[XamlLoader] TryApplyMultiBindingOption exit: key '{Key}' not matched, returning false", key);
        return false;
    }


    private static bool TryApplyPriorityBindingOption(
        PriorityBinding priorityBinding,
        string key,
        string rawValue,
        Type targetPropertyType,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyPriorityBindingOption entry: key={Key}, rawValue={RawValue}, targetPropertyType={TargetPropertyType}", key, rawValue, targetPropertyType.Name);

        if (string.Equals(key, nameof(PriorityBinding.Mode), StringComparison.OrdinalIgnoreCase))
        {
            priorityBinding.Mode = ParseEnumValue<BindingMode>(rawValue);
            Log.Debug("[XamlLoader] TryApplyPriorityBindingOption: Applied Mode={Mode}, returning true", priorityBinding.Mode);
            return true;
        }

        if (string.Equals(key, nameof(PriorityBinding.UpdateSourceTrigger), StringComparison.OrdinalIgnoreCase))
        {
            priorityBinding.UpdateSourceTrigger = ParseEnumValue<UpdateSourceTrigger>(rawValue);
            Log.Debug("[XamlLoader] TryApplyPriorityBindingOption: Applied UpdateSourceTrigger={UpdateSourceTrigger}, returning true", priorityBinding.UpdateSourceTrigger);
            return true;
        }

        if (string.Equals(key, nameof(PriorityBinding.FallbackValue), StringComparison.OrdinalIgnoreCase))
        {
            priorityBinding.FallbackValue = targetPropertyType == typeof(object)
                ? ParseLooseValue(rawValue)
                : ConvertValue(rawValue, targetPropertyType);
            Log.Debug("[XamlLoader] TryApplyPriorityBindingOption: Applied FallbackValue, returning true");
            return true;
        }

        if (string.Equals(key, nameof(PriorityBinding.TargetNullValue), StringComparison.OrdinalIgnoreCase))
        {
            priorityBinding.TargetNullValue = targetPropertyType == typeof(object)
                ? ParseLooseValue(rawValue)
                : ConvertValue(rawValue, targetPropertyType);
            Log.Debug("[XamlLoader] TryApplyPriorityBindingOption: Applied TargetNullValue, returning true");
            return true;
        }

        if (string.Equals(key, nameof(PriorityBinding.BindingGroupName), StringComparison.OrdinalIgnoreCase))
        {
            priorityBinding.BindingGroupName = rawValue;
            Log.Debug("[XamlLoader] TryApplyPriorityBindingOption: Applied BindingGroupName={BindingGroupName}, returning true", rawValue);
            return true;
        }

        if (string.Equals(key, nameof(PriorityBinding.UpdateSourceExceptionFilter), StringComparison.OrdinalIgnoreCase))
        {
            priorityBinding.UpdateSourceExceptionFilter = ResolveBindingResource<UpdateSourceExceptionFilterCallback>(
                rawValue,
                resourceScope,
                nameof(PriorityBinding.UpdateSourceExceptionFilter));
            Log.Debug("[XamlLoader] TryApplyPriorityBindingOption: Applied UpdateSourceExceptionFilter, returning true");
            return true;
        }

        Log.Debug("[XamlLoader] TryApplyPriorityBindingOption exit: key '{Key}' not matched, returning false", key);
        return false;
    }


    private static List<string> SplitBindingSegments(string bindingBody)
    {
        Log.Debug("[XamlLoader] SplitBindingSegments entry: bindingBody={BindingBody}", bindingBody);

        var result = SplitTopLevelSegments(bindingBody);
        Log.Debug("[XamlLoader] SplitBindingSegments exit: returning {Count} segments", result.Count);
        return result;
    }


    private static void ApplyRelativeSource(Binding binding, string rawValue)
    {
        Log.Debug("[XamlLoader] ApplyRelativeSource entry: rawValue={RawValue}", rawValue);

        ResetBindingRelativeSource(binding);
        var trimmed = rawValue.Trim();
        Log.Debug("[XamlLoader] ApplyRelativeSource: trimmed={Trimmed}", trimmed);

        var segments = new List<string>();
        if (!trimmed.StartsWith("{", StringComparison.Ordinal))
        {
            segments = SplitBindingSegments(trimmed);
            Log.Debug("[XamlLoader] ApplyRelativeSource: not markup extension syntax, split into {Count} segments", segments.Count);
        }
        else
        {
            Log.Debug("[XamlLoader] ApplyRelativeSource: appears to be markup extension syntax");

            if (!TryParseMarkupExtensionExpression(trimmed, out var expression) ||
                !string.Equals(expression.Name, "RelativeSource", StringComparison.OrdinalIgnoreCase))
            {
                Log.Warning("[XamlLoader] ApplyRelativeSource throwing: RelativeSource expression '{RawValue}' is invalid", rawValue);
                throw CreateXamlException($"RelativeSource expression '{rawValue}' is invalid.");
            }

            Log.Debug("[XamlLoader] ApplyRelativeSource: parsed markup extension, expression.Name={Name}, body={Body}", expression.Name, expression.Body);

            if (string.IsNullOrWhiteSpace(expression.Body))
            {
                Log.Warning("[XamlLoader] ApplyRelativeSource throwing: RelativeSource requires a mode");
                throw CreateXamlException("RelativeSource requires a mode.");
            }

            segments = expression.Segments;
            Log.Debug("[XamlLoader] ApplyRelativeSource: extracted {Count} segments from expression", segments.Count);
        }

        ApplyRelativeSourceSegments(binding, segments);
        Log.Debug("[XamlLoader] ApplyRelativeSource exit");
    }


    private static void ApplyRelativeSourceSegments(Binding binding, List<string> segments)
    {
        Log.Debug("[XamlLoader] ApplyRelativeSourceSegments entry: segments.Count={Count}", segments.Count);

        if (segments.Count == 0)
        {
            Log.Warning("[XamlLoader] ApplyRelativeSourceSegments throwing: RelativeSource requires a mode");
            throw CreateXamlException("RelativeSource requires a mode.");
        }

        var hasMode = false;
        var hasAncestorType = false;
        var hasAncestorLevel = false;

        Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: starting segment processing");

        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            var equalsIndex = segment.IndexOf('=');
            Log.Debug("[XamlLoader] ApplyRelativeSourceSegments loop: i={I}, segment={Segment}, equalsIndex={EqualsIndex}", i, segment, equalsIndex);

            if (equalsIndex < 0)
            {
                if (i > 0)
                {
                    Log.Warning("[XamlLoader] ApplyRelativeSourceSegments throwing: RelativeSource requires the positional mode segment to appear first");
                    throw CreateXamlException("RelativeSource requires the positional mode segment to appear first.");
                }

                if (hasMode)
                {
                    Log.Warning("[XamlLoader] ApplyRelativeSourceSegments throwing: RelativeSource segment '{Segment}' is invalid", segment);
                    throw CreateXamlException($"RelativeSource segment '{segment}' is invalid.");
                }

                binding.RelativeSourceMode = ParseRelativeSourceMode(segment);
                hasMode = true;
                Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: parsed positional mode={Mode}, hasMode=true", binding.RelativeSourceMode);
                continue;
            }

            if (equalsIndex == 0 || equalsIndex == segment.Length - 1)
            {
                Log.Warning("[XamlLoader] ApplyRelativeSourceSegments throwing: RelativeSource segment '{Segment}' is invalid", segment);
                throw CreateXamlException($"RelativeSource segment '{segment}' is invalid.");
            }

            var key = segment[..equalsIndex].Trim();
            var value = segment[(equalsIndex + 1)..].Trim();
            Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: parsed key={Key}, value={Value}", key, value);

            if (string.Equals(key, "Mode", StringComparison.OrdinalIgnoreCase))
            {
                binding.RelativeSourceMode = ParseRelativeSourceMode(value);
                hasMode = true;
                Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: parsed Mode={Mode}, hasMode=true", binding.RelativeSourceMode);
                continue;
            }

            if (string.Equals(key, "AncestorType", StringComparison.OrdinalIgnoreCase))
            {
                binding.RelativeSourceAncestorType = ResolveTypeReference(value);
                hasAncestorType = true;
                Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: resolved AncestorType={TypeName}, hasAncestorType=true", binding.RelativeSourceAncestorType?.Name ?? "null");
                continue;
            }

            if (string.Equals(key, "AncestorLevel", StringComparison.OrdinalIgnoreCase))
            {
                binding.RelativeSourceAncestorLevel = int.Parse(value, CultureInfo.InvariantCulture);
                hasAncestorLevel = true;
                Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: parsed AncestorLevel={Level}, hasAncestorLevel=true", binding.RelativeSourceAncestorLevel);
                continue;
            }

            Log.Warning("[XamlLoader] ApplyRelativeSourceSegments throwing: RelativeSource key '{Key}' is not supported", key);
            throw CreateXamlException($"RelativeSource key '{key}' is not supported.");
        }

        Log.Debug("[XamlLoader] ApplyRelativeSourceSegments: calling ValidateRelativeSourceConfiguration, hasMode={HasMode}, hasAncestorType={HasAncestorType}, hasAncestorLevel={HasAncestorLevel}", hasMode, hasAncestorType, hasAncestorLevel);

        ValidateRelativeSourceConfiguration(binding, hasMode, hasAncestorType, hasAncestorLevel);
        Log.Debug("[XamlLoader] ApplyRelativeSourceSegments exit");
    }


    private static void ApplyBindingRelativeSourcePropertyElement(Binding binding, XElement propertyElement)
    {
        Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement entry: propertyElement={ElementName}", propertyElement.Name.LocalName);

        var relativeSourceElement = GetSingleChildElementOrThrow(
            propertyElement,
            "Binding.RelativeSource must contain exactly one RelativeSource element.",
            propertyElement);
        Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: got single child RelativeSource element");

        if (!string.Equals(relativeSourceElement.Name.LocalName, "RelativeSource", StringComparison.Ordinal))
        {
            Log.Warning("[XamlLoader] ApplyBindingRelativeSourcePropertyElement throwing: Binding.RelativeSource must contain exactly one RelativeSource element");
            throw CreateXamlException(
                "Binding.RelativeSource must contain exactly one RelativeSource element.",
                propertyElement);
        }

        ResetBindingRelativeSource(binding);
        var hasMode = false;
        var hasAncestorType = false;
        var hasAncestorLevel = false;

        Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: processing attributes");

        foreach (var attribute in relativeSourceElement.Attributes())
        {
            Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: inspecting attribute={AttributeName}, namespace={Namespace}", attribute.Name.LocalName, attribute.Name.NamespaceName);

            if (attribute.IsNamespaceDeclaration || !string.IsNullOrEmpty(attribute.Name.NamespaceName))
            {
                Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: skipping namespace declaration or namespaced attribute");
                continue;
            }

            var key = attribute.Name.LocalName;
            var value = attribute.Value;
            Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: parsed key={Key}, value={Value}", key, value);

            if (string.Equals(key, "Mode", StringComparison.OrdinalIgnoreCase))
            {
                binding.RelativeSourceMode = ParseRelativeSourceMode(value);
                hasMode = true;
                Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: parsed Mode={Mode}, hasMode=true", binding.RelativeSourceMode);
                continue;
            }

            if (string.Equals(key, "AncestorType", StringComparison.OrdinalIgnoreCase))
            {
                binding.RelativeSourceAncestorType = ResolveTypeReference(value);
                hasAncestorType = true;
                Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: resolved AncestorType={TypeName}, hasAncestorType=true", binding.RelativeSourceAncestorType?.Name ?? "null");
                continue;
            }

            if (string.Equals(key, "AncestorLevel", StringComparison.OrdinalIgnoreCase))
            {
                binding.RelativeSourceAncestorLevel = int.Parse(value, CultureInfo.InvariantCulture);
                hasAncestorLevel = true;
                Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: parsed AncestorLevel={Level}, hasAncestorLevel=true", binding.RelativeSourceAncestorLevel);
                continue;
            }

            Log.Warning("[XamlLoader] ApplyBindingRelativeSourcePropertyElement throwing: RelativeSource attribute '{Key}' is not supported", key);
            throw CreateXamlException($"RelativeSource attribute '{key}' is not supported.", attribute);
        }

        Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement: calling ValidateRelativeSourceConfiguration, hasMode={HasMode}, hasAncestorType={HasAncestorType}, hasAncestorLevel={HasAncestorLevel}", hasMode, hasAncestorType, hasAncestorLevel);

        ValidateRelativeSourceConfiguration(binding, hasMode, hasAncestorType, hasAncestorLevel, relativeSourceElement);
        Log.Debug("[XamlLoader] ApplyBindingRelativeSourcePropertyElement exit");
    }


    private static void ValidateRelativeSourceConfiguration(
        Binding binding,
        bool hasMode,
        bool hasAncestorType,
        bool hasAncestorLevel,
        XObject? location = null)
    {
        Log.Debug("[XamlLoader] ValidateRelativeSourceConfiguration entry: hasMode={HasMode}, hasAncestorType={HasAncestorType}, hasAncestorLevel={HasAncestorLevel}, RelativeSourceMode={Mode}, RelativeSourceAncestorLevel={AncestorLevel}", hasMode, hasAncestorType, hasAncestorLevel, binding.RelativeSourceMode, binding.RelativeSourceAncestorLevel);

        if (!hasMode)
        {
            Log.Warning("[XamlLoader] ValidateRelativeSourceConfiguration throwing: RelativeSource requires a mode");
            throw CreateXamlException("RelativeSource requires a mode.", location);
        }

        if (binding.RelativeSourceMode == RelativeSourceMode.FindAncestor && !hasAncestorType)
        {
            Log.Warning("[XamlLoader] ValidateRelativeSourceConfiguration throwing: RelativeSource FindAncestor mode requires AncestorType");
            throw CreateXamlException("RelativeSource FindAncestor mode requires AncestorType.", location);
        }

        if (binding.RelativeSourceMode != RelativeSourceMode.FindAncestor && (hasAncestorType || hasAncestorLevel))
        {
            Log.Warning("[XamlLoader] ValidateRelativeSourceConfiguration throwing: RelativeSource AncestorType and AncestorLevel are only valid when Mode=FindAncestor");
            throw CreateXamlException(
                "RelativeSource AncestorType and AncestorLevel are only valid when Mode=FindAncestor.",
                location);
        }

        if (hasAncestorLevel && binding.RelativeSourceAncestorLevel < 1)
        {
            Log.Warning("[XamlLoader] ValidateRelativeSourceConfiguration throwing: RelativeSource AncestorLevel must be greater than or equal to 1");
            throw CreateXamlException("RelativeSource AncestorLevel must be greater than or equal to 1.", location);
        }

        Log.Debug("[XamlLoader] ValidateRelativeSourceConfiguration exit: validation passed");
    }


    private static void ResetBindingRelativeSource(Binding binding)
    {
        Log.Debug("[XamlLoader] ResetBindingRelativeSource entry");

        binding.RelativeSourceMode = RelativeSourceMode.None;
        binding.RelativeSourceAncestorType = null;
        binding.RelativeSourceAncestorLevel = 1;

        Log.Debug("[XamlLoader] ResetBindingRelativeSource exit: Mode={Mode}, AncestorType={AncestorType}, AncestorLevel={AncestorLevel}",
            binding.RelativeSourceMode, binding.RelativeSourceAncestorType?.Name ?? "null", binding.RelativeSourceAncestorLevel);
    }


    private static void ValidateBindingSourceSelectorConflict(
        Binding binding,
        XObject? location = null,
        bool? sourceSelectorSpecified = null,
        bool? elementNameSelectorSpecified = null,
        bool? relativeSourceSelectorSpecified = null)
    {
        Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict entry: sourceSelectorSpecified={SourceSelectorSpecified}, elementNameSelectorSpecified={ElementNameSelectorSpecified}, relativeSourceSelectorSpecified={RelativeSourceSelectorSpecified}",
            sourceSelectorSpecified, elementNameSelectorSpecified, relativeSourceSelectorSpecified);

        var selectedSources = 0;
        var hasSourceSelector = sourceSelectorSpecified ?? binding.Source != null;
        Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: hasSourceSelector={HasSourceSelector}", hasSourceSelector);

        if (hasSourceSelector)
        {
            selectedSources++;
            Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: incremented selectedSources to {SelectedSources}", selectedSources);
        }

        var hasElementNameSelector = elementNameSelectorSpecified ?? !string.IsNullOrWhiteSpace(binding.ElementName);
        Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: hasElementNameSelector={HasElementNameSelector}", hasElementNameSelector);

        if (hasElementNameSelector)
        {
            selectedSources++;
            Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: incremented selectedSources to {SelectedSources}", selectedSources);
        }

        var hasRelativeSourceSelector = relativeSourceSelectorSpecified ?? binding.RelativeSourceMode != RelativeSourceMode.None;
        Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: hasRelativeSourceSelector={HasRelativeSourceSelector}", hasRelativeSourceSelector);

        if (hasRelativeSourceSelector)
        {
            selectedSources++;
            Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: incremented selectedSources to {SelectedSources}", selectedSources);
        }

        Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict: selectedSources={SelectedSources}", selectedSources);

        if (selectedSources > 1)
        {
            Log.Warning("[XamlLoader] ValidateBindingSourceSelectorConflict throwing: Binding source selectors Source, ElementName, and RelativeSource are mutually exclusive");
            throw CreateXamlException(
                "Binding source selectors Source, ElementName, and RelativeSource are mutually exclusive.",
                location);
        }

        Log.Debug("[XamlLoader] ValidateBindingSourceSelectorConflict exit: validation passed");
    }


    private static RelativeSourceMode ParseRelativeSourceMode(string rawValue)
    {
        Log.Debug("[XamlLoader] ParseRelativeSourceMode entry: rawValue={RawValue}", rawValue);

        var result = ParseEnumValue<RelativeSourceMode>(rawValue);
        Log.Debug("[XamlLoader] ParseRelativeSourceMode exit: returning {Result}", result);
        return result;
    }


    private static T ResolveBindingResource<T>(string rawValue, FrameworkElement? resourceScope, string optionName)
        where T : class
    {
        Log.Debug("[XamlLoader] ResolveBindingResource entry: rawValue={RawValue}, optionName={OptionName}", rawValue, optionName);

        object resolved;
        if (TryParseStaticResourceKey(rawValue, out var staticResourceKey))
        {
            Log.Debug("[XamlLoader] ResolveBindingResource: TryParseStaticResourceKey succeeded, staticResourceKey={StaticResourceKey}", staticResourceKey);
            resolved = ResolveStaticResourceValue(staticResourceKey, resourceScope);
            Log.Debug("[XamlLoader] ResolveBindingResource: resolved via ResolveStaticResourceValue");
        }
        else if (TryResolveXStatic(rawValue, out var xStaticResolved))
        {
            Log.Debug("[XamlLoader] ResolveBindingResource: TryResolveXStatic succeeded");
            resolved = xStaticResolved;
        }
        else if (TryResolveXReference(rawValue, resourceScope, out var xReferenceValue))
        {
            Log.Debug("[XamlLoader] ResolveBindingResource: TryResolveXReference succeeded, xReferenceValue={XReferenceValueType}", xReferenceValue?.GetType().Name ?? "null");

            if (xReferenceValue is DeferredXReference)
            {
                Log.Warning("[XamlLoader] ResolveBindingResource throwing: {OptionName} does not support unresolved forward x:Reference values", optionName);
                throw CreateXamlException(
                    $"{optionName} does not support unresolved forward x:Reference values.");
            }

            resolved = xReferenceValue;
        }
        else
        {
            Log.Debug("[XamlLoader] ResolveBindingResource: no special resolution succeeded, checking markup extension syntax");

            if (IsMarkupExtensionSyntax(rawValue))
            {
                Log.Warning("[XamlLoader] ResolveBindingResource throwing unsupported markup extension for option '{OptionName}'", optionName);
                ThrowUnsupportedMarkupExtension(rawValue, $"binding option '{optionName}'");
            }

            resolved = ResolveStaticResourceValue(rawValue.Trim(), resourceScope);
            Log.Debug("[XamlLoader] ResolveBindingResource: resolved via ResolveStaticResourceValue with trimmed value");
        }

        Log.Debug("[XamlLoader] ResolveBindingResource: resolved type is {ResolvedType}", resolved.GetType().Name);

        if (resolved is T typed)
        {
            Log.Debug("[XamlLoader] ResolveBindingResource exit: type check passed, returning typed result");
            return typed;
        }

        Log.Warning("[XamlLoader] ResolveBindingResource throwing: {OptionName} requires a resource assignable to '{TypeName}', but resolved '{ResolvedTypeName}'",
            optionName, typeof(T).Name, resolved.GetType().Name);
        throw CreateXamlException(
            $"{optionName} requires a resource assignable to '{typeof(T).Name}', but resolved '{resolved.GetType().Name}'.");
    }


    private static DependencyProperty? ResolveDependencyProperty(Type targetType, string propertyName)
    {
        Log.Debug("[XamlLoader] ResolveDependencyProperty entry: targetType={TargetType}, propertyName={PropertyName}", targetType.Name, propertyName);

        var result = XamlTypeResolver.ResolveDependencyProperty(targetType, propertyName);
        Log.Debug("[XamlLoader] ResolveDependencyProperty exit: returning {Result}", result != null ? $"DependencyProperty({result.Name})" : "null");
        return result;
    }


}
