using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static Style BuildStyle(XElement element, FrameworkElement? resourceScope, object? codeBehind)
    {
        Log.Debug("[XamlLoader] BuildStyle entered with targetTypeElement={ElementName}", element.Name.LocalName);

        var targetTypeText = GetRequiredAttributeValue(element, nameof(Style.TargetType));
        var targetType = ResolveStyleTargetType(targetTypeText);
        Log.Debug("[XamlLoader] BuildStyle resolved targetType={TargetType}", targetType.Name);

        var style = new Style(targetType);

        var basedOnText = GetOptionalAttributeValue(element, nameof(Style.BasedOn));
        if (!string.IsNullOrWhiteSpace(basedOnText))
        {
            Log.Debug("[XamlLoader] BuildStyle found BasedOn={BasedOnText}", basedOnText);
            style.BasedOn = ResolveBasedOnStyle(basedOnText, resourceScope, targetType);
        }

        foreach (var child in element.Elements())
        {
            var childName = child.Name.LocalName;
            Log.Debug("[XamlLoader] BuildStyle processing child element={ChildName}", childName);

            if (string.Equals(childName, "Style.Setters", StringComparison.Ordinal))
            {
                Log.Debug("[XamlLoader] BuildStyle processing Style.Setters");
                foreach (var setterElement in child.Elements())
                {
                    if (string.Equals(setterElement.Name.LocalName, nameof(Setter), StringComparison.Ordinal))
                    {
                        style.Setters.Add(BuildSetter(setterElement, targetType, resourceScope));
                        Log.Debug("[XamlLoader] BuildStyle added Setter");
                        continue;
                    }

                    if (string.Equals(setterElement.Name.LocalName, nameof(EventSetter), StringComparison.Ordinal))
                    {
                        style.Setters.Add(BuildEventSetter(setterElement, targetType, codeBehind));
                        Log.Debug("[XamlLoader] BuildStyle added EventSetter");
                        continue;
                    }

                    Log.Error("[XamlLoader] BuildStyle invalid element in Style.Setters element={ElementName}", setterElement.Name.LocalName);
                    throw CreateXamlException("Style.Setters can only contain Setter or EventSetter elements.", setterElement);
                }

                continue;
            }

            if (string.Equals(childName, "Style.Triggers", StringComparison.Ordinal))
            {
                Log.Debug("[XamlLoader] BuildStyle processing Style.Triggers");
                foreach (var triggerElement in child.Elements())
                {
                    style.Triggers.Add(BuildTriggerBase(triggerElement, targetType, resourceScope));
                }

                continue;
            }

            if (string.Equals(childName, nameof(Setter), StringComparison.Ordinal))
            {
                style.Setters.Add(BuildSetter(child, targetType, resourceScope));
                Log.Debug("[XamlLoader] BuildStyle added direct Setter");
                continue;
            }

            if (string.Equals(childName, nameof(EventSetter), StringComparison.Ordinal))
            {
                style.Setters.Add(BuildEventSetter(child, targetType, codeBehind));
                Log.Debug("[XamlLoader] BuildStyle added direct EventSetter");
                continue;
            }

            if (string.Equals(childName, nameof(Trigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(MultiTrigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(DataTrigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(MultiDataTrigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(EventTrigger), StringComparison.Ordinal))
            {
                style.Triggers.Add(BuildTriggerBase(child, targetType, resourceScope));
                Log.Debug("[XamlLoader] BuildStyle added trigger type={TriggerType}", childName);
                continue;
            }

            Log.Error("[XamlLoader] BuildStyle invalid element inside Style element={ElementName}", childName);
            throw CreateXamlException($"Element '{childName}' is not valid inside Style.", child);
        }

        Log.Information("[XamlLoader] BuildStyle completed styleTargetType={TargetType} setterCount={SetterCount} triggerCount={TriggerCount}",
            targetType.Name, style.Setters.Count, style.Triggers.Count);
        return style;
    }


    private static Style ResolveBasedOnStyle(string basedOnText, FrameworkElement? resourceScope, Type styleTargetType)
    {
        Log.Debug("[XamlLoader] ResolveBasedOnStyle entered basedOnText={BasedOnText} styleTargetType={StyleTargetType}",
            basedOnText, styleTargetType.Name);

        if (!TryParseStaticResourceKey(basedOnText, out var staticResourceKey))
        {
            Log.Error("[XamlLoader] ResolveBasedOnStyle failed - not a StaticResource key");
            throw CreateXamlException(
                "Style BasedOn in XAML must use StaticResource markup, e.g. BasedOn=\"{StaticResource BaseStyle}\".");
        }

        var resolved = ResolveStaticResourceValue(staticResourceKey, resourceScope);
        Log.Debug("[XamlLoader] ResolveBasedOnStyle resolved resource key={ResourceKey} resolvedType={ResolvedType}",
            staticResourceKey, resolved?.GetType().Name ?? "null");

        if (resolved is not Style baseStyle)
        {
            Log.Error("[XamlLoader] ResolveBasedOnStyle failed - resolved is not Style resolvedType={ResolvedType}",
                resolved?.GetType().Name ?? "null");
            throw CreateXamlException(
                $"Style BasedOn resource '{staticResourceKey}' must resolve to a Style, but resolved to '{resolved.GetType().Name}'.");
        }

        if (!baseStyle.TargetType.IsAssignableFrom(styleTargetType))
        {
            Log.Error("[XamlLoader] ResolveBasedOnStyle failed - incompatible TargetTypes baseTargetType={BaseTargetType} styleTargetType={StyleTargetType}",
                baseStyle.TargetType.Name, styleTargetType.Name);
            throw CreateXamlException(
                $"Style TargetType '{styleTargetType.Name}' is not compatible with BasedOn TargetType '{baseStyle.TargetType.Name}'.");
        }

        Log.Information("[XamlLoader] ResolveBasedOnStyle completed returning baseStyleTargetType={BaseStyleTargetType}",
            baseStyle.TargetType.Name);
        return baseStyle;
    }


    private static Binding BuildBindingElement(XElement element, Type targetPropertyType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildBindingElement entered targetPropertyType={TargetPropertyType}", targetPropertyType.Name);

        var binding = new Binding();
        var hasSourceSelector = false;
        var hasElementNameSelector = false;
        var hasRelativeSourceAttribute = false;

        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(attribute.Name.NamespaceName))
            {
                continue;
            }

            var localName = attribute.Name.LocalName;
            var rawValue = attribute.Value;

            if (string.Equals(localName, nameof(Binding.Path), StringComparison.OrdinalIgnoreCase))
            {
                binding.Path = rawValue;
                Log.Debug("[XamlLoader] BuildBindingElement set Path={Path}", rawValue);
                continue;
            }

            if (string.Equals(localName, "RelativeSource", StringComparison.OrdinalIgnoreCase))
            {
                hasRelativeSourceAttribute = true;
                Log.Debug("[XamlLoader] BuildBindingElement found RelativeSource attribute");
            }
            else if (string.Equals(localName, nameof(Binding.Source), StringComparison.OrdinalIgnoreCase))
            {
                hasSourceSelector = true;
                Log.Debug("[XamlLoader] BuildBindingElement found Source selector");
            }
            else if (string.Equals(localName, nameof(Binding.ElementName), StringComparison.OrdinalIgnoreCase))
            {
                hasElementNameSelector = true;
                Log.Debug("[XamlLoader] BuildBindingElement found ElementName selector");
            }

            if (TryApplyBindingOption(binding, localName, rawValue, targetPropertyType, resourceScope))
            {
                continue;
            }

            Log.Error("[XamlLoader] BuildBindingElement unsupported binding attribute={AttributeName}", localName);
            throw CreateXamlException($"Binding attribute '{localName}' is not supported.", attribute);
        }

        var hasRelativeSourcePropertyElement = false;
        foreach (var child in element.Elements())
        {
            if (!string.Equals(child.Name.LocalName, "Binding.RelativeSource", StringComparison.Ordinal))
            {
                Log.Error("[XamlLoader] BuildBindingElement invalid child element={ElementName}", child.Name.LocalName);
                throw CreateXamlException("Binding can only contain Binding.RelativeSource child elements.", child);
            }

            if (hasRelativeSourcePropertyElement)
            {
                Log.Warning("[XamlLoader] BuildBindingElement duplicate RelativeSource property element");
                throw CreateXamlException("Binding.RelativeSource can only be specified once.", child);
            }

            if (hasRelativeSourceAttribute)
            {
                Log.Warning("[XamlLoader] BuildBindingElement RelativeSource specified both as attribute and property element");
                throw CreateXamlException(
                    "Binding cannot specify RelativeSource both as an attribute and as a Binding.RelativeSource property element.",
                    child);
            }

            ApplyBindingRelativeSourcePropertyElement(binding, child);
            hasRelativeSourcePropertyElement = true;
        }

        ValidateBindingSourceSelectorConflict(
            binding,
            element,
            hasSourceSelector,
            hasElementNameSelector,
            hasRelativeSourceAttribute || hasRelativeSourcePropertyElement);

        Log.Information("[XamlLoader] BuildBindingElement completed hasSourceSelector={HasSourceSelector} hasElementNameSelector={HasElementNameSelector} hasRelativeSource={HasRelativeSource}",
            hasSourceSelector, hasElementNameSelector, hasRelativeSourceAttribute || hasRelativeSourcePropertyElement);
        return binding;
    }


    private static MultiBinding BuildMultiBindingElement(XElement element, Type targetPropertyType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildMultiBindingElement entered targetPropertyType={TargetPropertyType}", targetPropertyType.Name);

        var multiBinding = new MultiBinding();

        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(attribute.Name.NamespaceName))
            {
                continue;
            }

            var localName = attribute.Name.LocalName;
            var rawValue = attribute.Value;
            if (TryApplyMultiBindingOption(multiBinding, localName, rawValue, targetPropertyType, resourceScope))
            {
                continue;
            }

            Log.Error("[XamlLoader] BuildMultiBindingElement unsupported attribute={AttributeName}", localName);
            throw CreateXamlException($"MultiBinding attribute '{localName}' is not supported.", attribute);
        }

        foreach (var child in element.Elements())
        {
            if (!string.Equals(child.Name.LocalName, nameof(Binding), StringComparison.Ordinal))
            {
                Log.Error("[XamlLoader] BuildMultiBindingElement invalid child element={ElementName}", child.Name.LocalName);
                throw CreateXamlException("MultiBinding can only contain Binding child elements.", child);
            }

            multiBinding.Bindings.Add(BuildBindingElement(child, typeof(object), resourceScope));
        }

        if (multiBinding.Bindings.Count == 0)
        {
            Log.Error("[XamlLoader] BuildMultiBindingElement no child bindings found");
            throw CreateXamlException("MultiBinding requires at least one child Binding.", element);
        }

        Log.Information("[XamlLoader] BuildMultiBindingElement completed bindingCount={BindingCount}", multiBinding.Bindings.Count);
        return multiBinding;
    }


    private static PriorityBinding BuildPriorityBindingElement(XElement element, Type targetPropertyType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildPriorityBindingElement entered targetPropertyType={TargetPropertyType}", targetPropertyType.Name);

        var priorityBinding = new PriorityBinding();

        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration)
            {
                continue;
            }

            if (!string.IsNullOrEmpty(attribute.Name.NamespaceName))
            {
                continue;
            }

            var localName = attribute.Name.LocalName;
            var rawValue = attribute.Value;
            if (TryApplyPriorityBindingOption(priorityBinding, localName, rawValue, targetPropertyType, resourceScope))
            {
                continue;
            }

            Log.Error("[XamlLoader] BuildPriorityBindingElement unsupported attribute={AttributeName}", localName);
            throw CreateXamlException($"PriorityBinding attribute '{localName}' is not supported.", attribute);
        }

        foreach (var child in element.Elements())
        {
            if (!string.Equals(child.Name.LocalName, nameof(Binding), StringComparison.Ordinal))
            {
                Log.Error("[XamlLoader] BuildPriorityBindingElement invalid child element={ElementName}", child.Name.LocalName);
                throw CreateXamlException("PriorityBinding can only contain Binding child elements.", child);
            }

            priorityBinding.Bindings.Add(BuildBindingElement(child, typeof(object), resourceScope));
        }

        if (priorityBinding.Bindings.Count == 0)
        {
            Log.Error("[XamlLoader] BuildPriorityBindingElement no child bindings found");
            throw CreateXamlException("PriorityBinding requires at least one child Binding.", element);
        }

        Log.Information("[XamlLoader] BuildPriorityBindingElement completed bindingCount={BindingCount}", priorityBinding.Bindings.Count);
        return priorityBinding;
    }


    private static BindingGroup BuildBindingGroupElement(XElement element)
    {
        Log.Debug("[XamlLoader] BuildBindingGroupElement entered");

        var bindingGroup = new BindingGroup();
        foreach (var attribute in element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration || !string.IsNullOrEmpty(attribute.Name.NamespaceName))
            {
                continue;
            }

            var localName = attribute.Name.LocalName;
            var rawValue = attribute.Value;
            if (string.Equals(localName, nameof(BindingGroup.Name), StringComparison.OrdinalIgnoreCase))
            {
                bindingGroup.Name = rawValue;
                Log.Debug("[XamlLoader] BuildBindingGroupElement set Name={Name}", rawValue);
                continue;
            }

            if (string.Equals(localName, nameof(BindingGroup.Culture), StringComparison.OrdinalIgnoreCase))
            {
                bindingGroup.Culture = CultureInfo.GetCultureInfo(rawValue);
                Log.Debug("[XamlLoader] BuildBindingGroupElement set Culture={Culture}", rawValue);
                continue;
            }

            Log.Error("[XamlLoader] BuildBindingGroupElement unsupported attribute={AttributeName}", localName);
            throw CreateXamlException($"BindingGroup attribute '{localName}' is not supported.", attribute);
        }

        Log.Information("[XamlLoader] BuildBindingGroupElement completed name={Name}", bindingGroup.Name ?? "null");
        return bindingGroup;
    }


    private static DataTemplate BuildDataTemplate(XElement element, object? codeBehind, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildDataTemplate entered");

        XElement? rootVisual = null;
        foreach (var child in element.Elements())
        {
            if (rootVisual != null)
            {
                Log.Error("[XamlLoader] BuildDataTemplate multiple root visuals found");
                throw CreateXamlException("DataTemplate can only contain a single root visual.", element);
            }

            rootVisual = new XElement(child);
            Log.Debug("[XamlLoader] BuildDataTemplate found root visual element={ElementName}", child.Name.LocalName);
        }

        var template = new DataTemplate((item, scope) =>
        {
            Log.Debug("[XamlLoader] BuildDataTemplate template factory invoked itemType={ItemType}", item?.GetType().Name ?? "null");

            if (rootVisual == null)
            {
                Log.Debug("[XamlLoader] BuildDataTemplate template factory returning null - no rootVisual");
                return null;
            }

            var built = RunWithinIsolatedTemplateInstantiationScope(() =>
                BuildElement(rootVisual, null, scope ?? resourceScope));
            if (built is FrameworkElement elementRoot)
            {
                elementRoot.DataContext = item;
            }

            Log.Debug("[XamlLoader] BuildDataTemplate template factory completed builtType={BuiltType}",
                built?.GetType().Name ?? "null");
            return built;
        });

        var dataTypeText = GetOptionalAttributeValue(element, nameof(DataTemplate.DataType));
        if (!string.IsNullOrWhiteSpace(dataTypeText))
        {
            template.DataType = ResolveTypeReference(dataTypeText);
            Log.Debug("[XamlLoader] BuildDataTemplate set DataType={DataType}", dataTypeText);
        }

        Log.Information("[XamlLoader] BuildDataTemplate completed dataType={DataTypeText}", dataTypeText ?? "null");
        return template;
    }


    private static ItemsPanelTemplate BuildItemsPanelTemplate(XElement element, object? codeBehind, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildItemsPanelTemplate entered");

        XElement? rootPanel = null;
        foreach (var child in element.Elements())
        {
            if (rootPanel != null)
            {
                Log.Error("[XamlLoader] BuildItemsPanelTemplate multiple root panels found");
                throw CreateXamlException("ItemsPanelTemplate can only contain a single root panel.", element);
            }

            var childType = ResolveElementType(child.Name.LocalName);
            if (!typeof(Panel).IsAssignableFrom(childType))
            {
                Log.Error("[XamlLoader] BuildItemsPanelTemplate invalid root panel type={ChildType}", child.Name.LocalName);
                throw CreateXamlException("ItemsPanelTemplate root element must derive from Panel.", child);
            }

            rootPanel = new XElement(child);
            Log.Debug("[XamlLoader] BuildItemsPanelTemplate found root panel element={ElementName}", child.Name.LocalName);
        }

        if (rootPanel == null)
        {
            Log.Error("[XamlLoader] BuildItemsPanelTemplate no root panel found");
            throw CreateXamlException("ItemsPanelTemplate requires a panel root element.", element);
        }

        var templatePanelRoot = rootPanel;
        return new ItemsPanelTemplate(owner =>
        {
            Log.Debug("[XamlLoader] BuildItemsPanelTemplate template factory invoked");

            var built = RunWithinIsolatedTemplateInstantiationScope(() =>
                BuildElement(templatePanelRoot, codeBehind, owner ?? resourceScope));
            if (built is Panel panel)
            {
                Log.Debug("[XamlLoader] BuildItemsPanelTemplate template factory completed successfully");
                return panel;
            }

            Log.Error("[XamlLoader] BuildItemsPanelTemplate template factory failed - not a Panel");
            throw new InvalidOperationException("ItemsPanelTemplate must build a Panel instance.");
        });
    }


    private static ControlTemplate BuildControlTemplate(XElement element, object? codeBehind, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildControlTemplate entered");

        var targetTypeText = GetOptionalAttributeValue(element, nameof(ControlTemplate.TargetType));
        var targetType = string.IsNullOrWhiteSpace(targetTypeText) ? typeof(Control) : ResolveStyleTargetType(targetTypeText);
        Log.Debug("[XamlLoader] BuildControlTemplate targetType={TargetType}", targetType.Name);

        XElement? visualRoot = null;
        var triggerDefinitions = new List<XElement>();
        foreach (var child in element.Elements())
        {
            var childName = child.Name.LocalName;
            if (string.Equals(childName, "ControlTemplate.Triggers", StringComparison.Ordinal))
            {
                Log.Debug("[XamlLoader] BuildControlTemplate found ControlTemplate.Triggers");
                foreach (var triggerElement in child.Elements())
                {
                    triggerDefinitions.Add(new XElement(triggerElement));
                }

                continue;
            }

            if (string.Equals(childName, nameof(Trigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(MultiTrigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(DataTrigger), StringComparison.Ordinal) ||
                string.Equals(childName, nameof(MultiDataTrigger), StringComparison.Ordinal))
            {
                triggerDefinitions.Add(new XElement(child));
                Log.Debug("[XamlLoader] BuildControlTemplate added inline trigger type={TriggerType}", childName);
                continue;
            }

            if (visualRoot != null)
            {
                Log.Error("[XamlLoader] BuildControlTemplate multiple visual roots found");
                throw CreateXamlException("ControlTemplate can only contain one visual root.", child);
            }

            visualRoot = new XElement(child);
        }

        if (visualRoot == null)
        {
            Log.Error("[XamlLoader] BuildControlTemplate no visual root found");
            throw CreateXamlException("ControlTemplate requires a visual root element.", element);
        }

        Log.Debug("[XamlLoader] BuildControlTemplate visualRoot={VisualRootName}", visualRoot.Name.LocalName);

        var templateVisualRoot = new XElement(visualRoot);
        var visualStateGroupElements = ExtractTemplateVisualStateGroupElements(templateVisualRoot);
        Log.Debug("[XamlLoader] BuildControlTemplate extracted visualStateGroupCount={VisualStateGroupCount}", visualStateGroupElements.Count);

        var templateAnalysis = AnalyzeTemplateVisualRoot(templateVisualRoot, targetType, resourceScope);
        var rootElementType = ResolveElementType(templateVisualRoot.Name.LocalName);
        var template = new ControlTemplate(owner =>
        {
            Log.Debug("[XamlLoader] BuildControlTemplate template factory invoked");

            var built = RunWithinIsolatedTemplateInstantiationScope(() =>
                BuildElement(templateVisualRoot, null, owner));
            if (built is FrameworkElement templateRoot && visualStateGroupElements.Count > 0)
            {
                Log.Debug("[XamlLoader] BuildControlTemplate template factory applying visual state groups count={Count}", visualStateGroupElements.Count);
                VisualStateManager.SetVisualStateGroups(
                    templateRoot,
                    BuildVisualStateGroupCollection(
                        visualStateGroupElements,
                        rootElementType,
                        resourceScope,
                        targetName =>
                        {
                            return templateAnalysis.NamedElementTypes.TryGetValue(targetName, out var elementType)
                                ? elementType
                                : null;
                        }));
            }

            Log.Debug("[XamlLoader] BuildControlTemplate template factory completed builtType={BuiltType}",
                built?.GetType().Name ?? "null");
            return built;
        })
        {
            TargetType = targetType
        };

        foreach (var templateBinding in templateAnalysis.Bindings)
        {
            Log.Debug("[XamlLoader] BuildControlTemplate binding template target={TargetName} targetProperty={TargetProperty}",
                templateBinding.TargetName, templateBinding.TargetProperty.Name);
            template.BindTemplate(
                templateBinding.TargetName,
                templateBinding.TargetProperty,
                templateBinding.SourceProperty,
                templateBinding.FallbackValue,
                templateBinding.TargetNullValue);
        }

        foreach (var triggerElement in triggerDefinitions)
        {
            template.Triggers.Add(
                BuildTriggerBase(
                    triggerElement,
                    targetType,
                    resourceScope,
                    targetName =>
                    {
                        return templateAnalysis.NamedElementTypes.TryGetValue(targetName, out var elementType)
                            ? elementType
                            : null;
                    }));
        }

        Log.Information("[XamlLoader] BuildControlTemplate completed triggerCount={TriggerCount} bindingCount={BindingCount}",
            template.Triggers.Count, templateAnalysis.Bindings.Count);
        return template;
    }


    private static List<XElement> ExtractTemplateVisualStateGroupElements(XElement templateVisualRoot)
    {
        Log.Debug("[XamlLoader] ExtractTemplateVisualStateGroupElements entered");

        var extracted = new List<XElement>();
        var visualStatePropertyElements = templateVisualRoot.Elements()
            .Where(static child => string.Equals(child.Name.LocalName, "VisualStateManager.VisualStateGroups", StringComparison.Ordinal))
            .ToList();

        Log.Debug("[XamlLoader] ExtractTemplateVisualStateGroupElements found VisualStateManager.VisualStateGroups elements count={Count}",
            visualStatePropertyElements.Count);

        foreach (var propertyElement in visualStatePropertyElements)
        {
            foreach (var child in propertyElement.Elements())
            {
                extracted.Add(new XElement(child));
            }

            propertyElement.Remove();
        }

        Log.Information("[XamlLoader] ExtractTemplateVisualStateGroupElements completed extractedCount={ExtractedCount}", extracted.Count);
        return extracted;
    }


    private static VisualStateGroupCollection BuildVisualStateGroupCollection(
        IEnumerable<XElement> groupElements,
        Type rootElementType,
        FrameworkElement? resourceScope,
        Func<string, Type?> setterTargetTypeResolver)
    {
        Log.Debug("[XamlLoader] BuildVisualStateGroupCollection entered rootElementType={RootElementType}", rootElementType.Name);

        var groups = new VisualStateGroupCollection();
        var groupCount = 0;
        foreach (var groupElement in groupElements)
        {
            groups.Add(BuildVisualStateGroup(groupElement, rootElementType, resourceScope, setterTargetTypeResolver));
            groupCount++;
        }

        Log.Information("[XamlLoader] BuildVisualStateGroupCollection completed groupCount={GroupCount}", groupCount);
        return groups;
    }


    private static VisualStateGroup BuildVisualStateGroup(
        XElement element,
        Type rootElementType,
        FrameworkElement? resourceScope,
        Func<string, Type?> setterTargetTypeResolver)
    {
        var elementName = element.Name.LocalName;
        Log.Debug("[XamlLoader] BuildVisualStateGroup entered element={ElementName}", elementName);

        if (!string.Equals(element.Name.LocalName, nameof(VisualStateGroup), StringComparison.Ordinal))
        {
            Log.Error("[XamlLoader] BuildVisualStateGroup invalid element type={ElementType}", element.Name.LocalName);
            throw CreateXamlException(
                $"VisualStateManager.VisualStateGroups can only contain '{nameof(VisualStateGroup)}' elements.",
                element);
        }

        var name = ResolveVisualStateName(element, nameof(VisualStateGroup));
        Log.Debug("[XamlLoader] BuildVisualStateGroup resolved name={Name}", name);

        var group = new VisualStateGroup(name);

        foreach (var child in element.Elements())
        {
            if (string.Equals(child.Name.LocalName, "VisualStateGroup.States", StringComparison.Ordinal))
            {
                Log.Debug("[XamlLoader] BuildVisualStateGroup found VisualStateGroup.States");
                foreach (var stateElement in child.Elements())
                {
                    group.States.Add(BuildVisualState(stateElement, rootElementType, resourceScope, setterTargetTypeResolver));
                }

                continue;
            }

            group.States.Add(BuildVisualState(child, rootElementType, resourceScope, setterTargetTypeResolver));
        }

        Log.Information("[XamlLoader] BuildVisualStateGroup completed name={Name} stateCount={StateCount}", name, group.States.Count);
        return group;
    }


    private static VisualState BuildVisualState(
        XElement element,
        Type rootElementType,
        FrameworkElement? resourceScope,
        Func<string, Type?> setterTargetTypeResolver)
    {
        Log.Debug("[XamlLoader] BuildVisualState entered");

        if (!string.Equals(element.Name.LocalName, nameof(VisualState), StringComparison.Ordinal))
        {
            Log.Error("[XamlLoader] BuildVisualState invalid element type={ElementType}", element.Name.LocalName);
            throw CreateXamlException(
                $"'{nameof(VisualStateGroup)}' can only contain '{nameof(VisualState)}' elements.",
                element);
        }

        var state = new VisualState(ResolveVisualStateName(element, nameof(VisualState)));
        Log.Debug("[XamlLoader] BuildVisualState name={StateName}", state.Name);

        foreach (var child in element.Elements())
        {
            if (string.Equals(child.Name.LocalName, nameof(Storyboard), StringComparison.Ordinal))
            {
                state.Storyboard = (Storyboard)BuildObject(child, null, resourceScope);
                Log.Debug("[XamlLoader] BuildVisualState assigned Storyboard");
                continue;
            }

            if (string.Equals(child.Name.LocalName, "VisualState.Storyboard", StringComparison.Ordinal))
            {
                var storyboardElement = GetSingleChildElementOrThrow(
                    child,
                    "VisualState.Storyboard must contain exactly one Storyboard element.",
                    child);
                state.Storyboard = (Storyboard)BuildObject(storyboardElement, null, resourceScope);
                Log.Debug("[XamlLoader] BuildVisualState assigned Storyboard from VisualState.Storyboard");
                continue;
            }

            if (string.Equals(child.Name.LocalName, "VisualState.Setters", StringComparison.Ordinal))
            {
                foreach (var setterElement in child.Elements())
                {
                    state.Setters.Add(BuildSetter(setterElement, rootElementType, resourceScope, setterTargetTypeResolver));
                }

                Log.Debug("[XamlLoader] BuildVisualState added setters count={SetterCount}", state.Setters.Count);
                continue;
            }

            Log.Error("[XamlLoader] BuildVisualState unsupported nested child={ChildName}", child.Name.LocalName);
            throw CreateXamlException(
                $"Element '{nameof(VisualState)}' does not support nested child '{child.Name.LocalName}'.",
                child);
        }

        Log.Information("[XamlLoader] BuildVisualState completed name={StateName} setterCount={SetterCount} hasStoryboard={HasStoryboard}",
            state.Name, state.Setters.Count, state.Storyboard != null);
        return state;
    }


    private static string ResolveVisualStateName(XElement element, string typeName)
    {
        Log.Debug("[XamlLoader] ResolveVisualStateName entered typeName={TypeName}", typeName);

        var xName = element.Attribute(XName.Get("Name", XamlNamespace.NamespaceName))?.Value?.Trim();
        if (!string.IsNullOrWhiteSpace(xName))
        {
            Log.Debug("[XamlLoader] ResolveVisualStateName resolved via x:Name={XName}", xName);
            return xName;
        }

        var name = element.Attribute(nameof(VisualState.Name))?.Value?.Trim();
        if (!string.IsNullOrWhiteSpace(name))
        {
            Log.Debug("[XamlLoader] ResolveVisualStateName resolved via Name={Name}", name);
            return name;
        }

        Log.Error("[XamlLoader] ResolveVisualStateName failed - no Name attribute found");
        throw CreateXamlException($"'{typeName}' requires x:Name or Name.", element);
    }


    private static TemplateAnalysis AnalyzeTemplateVisualRoot(
        XElement templateVisualRoot,
        Type templateTargetType,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] AnalyzeTemplateVisualRoot entered templateTargetType={TemplateTargetType}", templateTargetType.Name);

        var templateElements = new List<XElement>();
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        CollectTemplateElements(templateVisualRoot, templateElements, usedNames);
        Log.Debug("[XamlLoader] AnalyzeTemplateVisualRoot collected templateElements count={Count} usedNames count={UsedNamesCount}",
            templateElements.Count, usedNames.Count);

        var bindings = new List<TemplateBindingRegistration>();
        var namedElementTypes = new Dictionary<string, Type>(StringComparer.Ordinal);
        var autoNameCounter = 0;

        for (var i = 0; i < templateElements.Count; i++)
        {
            var templateElement = templateElements[i];
            var elementType = ResolveElementType(templateElement.Name.LocalName);
            if (TryGetTemplateElementName(templateElement, out var existingName))
            {
                namedElementTypes[existingName] = elementType;
                Log.Debug("[XamlLoader] AnalyzeTemplateVisualRoot named element name={Name} type={ElementType}",
                    existingName, elementType.Name);
            }

            var isRoot = i == 0;
            for (var attribute = templateElement.FirstAttribute; attribute != null;)
            {
                var nextAttribute = attribute.NextAttribute;
                if (!attribute.IsNamespaceDeclaration && string.IsNullOrEmpty(attribute.Name.NamespaceName))
                {
                    var targetPropertyName = attribute.Name.LocalName;
                    if (!targetPropertyName.Contains('.', StringComparison.Ordinal) &&
                        TryParseTemplateBindingMarkup(attribute.Value, attribute, out var markup))
                    {
                        Log.Debug("[XamlLoader] AnalyzeTemplateVisualRoot parsing TemplateBinding markup value={Value}", attribute.Value);

                        var sourceProperty = ResolveDependencyProperty(templateTargetType, markup.SourcePropertyName);
                        if (sourceProperty == null)
                        {
                            Log.Error("[XamlLoader] AnalyzeTemplateVisualRoot TemplateBinding source property not found propertyName={PropertyName}",
                                markup.SourcePropertyName);
                            throw CreateXamlException(
                                $"TemplateBinding source property '{markup.SourcePropertyName}' was not found on '{templateTargetType.Name}'.",
                                attribute);
                        }

                        var targetProperty = ResolveDependencyProperty(elementType, targetPropertyName);
                        if (targetProperty == null)
                        {
                            Log.Error("[XamlLoader] AnalyzeTemplateVisualRoot TemplateBinding target property not found propertyName={PropertyName} elementType={ElementType}",
                                targetPropertyName, elementType.Name);
                            throw CreateXamlException(
                                $"TemplateBinding target property '{targetPropertyName}' was not found on '{elementType.Name}'.",
                                attribute);
                        }

                        var targetName = ResolveTemplateBindingTargetName(
                            templateElement,
                            elementType,
                            isRoot,
                            usedNames,
                            ref autoNameCounter,
                            attribute);
                        if (targetName.Length > 0)
                        {
                            namedElementTypes[targetName] = elementType;
                        }

                        object? fallbackValue = null;
                        if (markup.HasFallbackValue)
                        {
                            fallbackValue = ConvertTemplateBindingOptionValue(
                                markup.FallbackValueText,
                                sourceProperty.PropertyType,
                                resourceScope,
                                attribute,
                                nameof(Binding.FallbackValue));
                        }

                        object? targetNullValue = null;
                        if (markup.HasTargetNullValue)
                        {
                            targetNullValue = ConvertTemplateBindingOptionValue(
                                markup.TargetNullValueText,
                                sourceProperty.PropertyType,
                                resourceScope,
                                attribute,
                                nameof(Binding.TargetNullValue));
                        }

                        bindings.Add(
                            new TemplateBindingRegistration(
                                targetName,
                                targetProperty,
                                sourceProperty,
                                fallbackValue,
                                targetNullValue));

                        Log.Debug("[XamlLoader] AnalyzeTemplateVisualRoot added TemplateBinding targetName={TargetName} sourceProperty={SourceProperty}",
                            targetName, sourceProperty.Name);
                        attribute.Remove();
                    }
                }

                attribute = nextAttribute;
            }
        }

        Log.Information("[XamlLoader] AnalyzeTemplateVisualRoot completed bindingCount={BindingCount} namedElementCount={NamedElementCount}",
            bindings.Count, namedElementTypes.Count);
        return new TemplateAnalysis(bindings, namedElementTypes);
    }


    private static void CollectTemplateElements(
        XElement element,
        ICollection<XElement> elements,
        ISet<string> usedNames)
    {
        if (!IsPropertyElementName(element.Name.LocalName))
        {
            elements.Add(element);
            if (TryGetTemplateElementName(element, out var existingName))
            {
                usedNames.Add(existingName);
                Log.Debug("[XamlLoader] CollectTemplateElements registered name={Name}", existingName);
            }
        }

        foreach (var child in element.Elements())
        {
            CollectTemplateElements(child, elements, usedNames);
        }
    }


    private static bool IsPropertyElementName(string localName)
    {
        var separatorIndex = localName.IndexOf('.');
        var result = separatorIndex > 0 && separatorIndex < localName.Length - 1;
        Log.Debug("[XamlLoader] IsPropertyElementName localName={LocalName} result={Result}", localName, result);
        return result;
    }


    private static bool TryGetTemplateElementName(XElement element, out string name)
    {
        name = string.Empty;

        var localName = element.Attribute(nameof(FrameworkElement.Name))?.Value?.Trim();
        if (!string.IsNullOrWhiteSpace(localName))
        {
            name = localName;
            Log.Debug("[XamlLoader] TryGetTemplateElementName found Name={Name}", name);
            return true;
        }

        var xName = element.Attribute(XName.Get("Name", XamlNamespace.NamespaceName))?.Value?.Trim();
        if (!string.IsNullOrWhiteSpace(xName))
        {
            name = xName;
            Log.Debug("[XamlLoader] TryGetTemplateElementName found x:Name={XName}", name);
            return true;
        }

        return false;
    }


    private static string ResolveTemplateBindingTargetName(
        XElement element,
        Type elementType,
        bool isRoot,
        ISet<string> usedNames,
        ref int autoNameCounter,
        XObject location)
    {
        Log.Debug("[XamlLoader] ResolveTemplateBindingTargetName isRoot={IsRoot} elementType={ElementType}", isRoot, elementType.Name);

        if (isRoot)
        {
            Log.Debug("[XamlLoader] ResolveTemplateBindingTargetName returning empty for root");
            return string.Empty;
        }

        if (TryGetTemplateElementName(element, out var existingName))
        {
            usedNames.Add(existingName);
            Log.Debug("[XamlLoader] ResolveTemplateBindingTargetName returning existingName={ExistingName}", existingName);
            return existingName;
        }

        if (!typeof(FrameworkElement).IsAssignableFrom(elementType))
        {
            Log.Error("[XamlLoader] ResolveTemplateBindingTargetName element not FrameworkElement elementType={ElementType}", elementType.Name);
            throw CreateXamlException(
                $"TemplateBinding target element '{elementType.Name}' must be a FrameworkElement or explicitly named root.",
                location);
        }

        string generatedName;
        do
        {
            generatedName = $"__templateBindingTarget{autoNameCounter.ToString(CultureInfo.InvariantCulture)}";
            autoNameCounter++;
        }
        while (usedNames.Contains(generatedName));

        usedNames.Add(generatedName);
        element.SetAttributeValue(nameof(FrameworkElement.Name), generatedName);
        Log.Debug("[XamlLoader] ResolveTemplateBindingTargetName generated name={GeneratedName}", generatedName);
        return generatedName;
    }


    private static bool TryParseTemplateBindingMarkup(string rawValue, XObject location, out TemplateBindingMarkup markup)
    {
        Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup rawValue={RawValue}", rawValue);

        markup = default;

        if (!TryParseMarkupExtensionExpression(rawValue, out var expression) ||
            !string.Equals(expression.Name, "TemplateBinding", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup not a TemplateBinding expression");
            return false;
        }

        var arguments = expression.Body;
        if (string.IsNullOrWhiteSpace(arguments))
        {
            Log.Error("[XamlLoader] TryParseTemplateBindingMarkup empty arguments");
            throw CreateXamlException("TemplateBinding markup requires a source property.", location);
        }

        var parts = SplitBindingSegments(arguments);
        if (parts.Count == 0)
        {
            Log.Error("[XamlLoader] TryParseTemplateBindingMarkup no segments found");
            throw CreateXamlException("TemplateBinding markup requires a source property.", location);
        }

        Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup parts count={PartsCount}", parts.Count);

        string? sourcePropertyName = null;
        string? fallbackValueText = null;
        var hasFallbackValue = false;
        string? targetNullValueText = null;
        var hasTargetNullValue = false;

        var index = 0;
        if (!parts[0].Contains('=', StringComparison.Ordinal))
        {
            sourcePropertyName = parts[0].Trim();
            index = 1;
            Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup sourcePropertyName from first part={SourcePropertyName}", sourcePropertyName);
        }

        for (var i = index; i < parts.Count; i++)
        {
            var part = parts[i];
            var equalsIndex = part.IndexOf('=');
            if (equalsIndex <= 0 || equalsIndex == part.Length - 1)
            {
                Log.Error("[XamlLoader] TryParseTemplateBindingMarkup invalid segment={Part}", part);
                throw CreateXamlException($"TemplateBinding segment '{part}' is invalid.", location);
            }

            var key = part[..equalsIndex].Trim();
            var value = part[(equalsIndex + 1)..].Trim();
            if (string.Equals(key, "Property", StringComparison.OrdinalIgnoreCase))
            {
                sourcePropertyName = value;
                Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup Property={Value}", value);
                continue;
            }

            if (string.Equals(key, nameof(Binding.FallbackValue), StringComparison.OrdinalIgnoreCase))
            {
                fallbackValueText = value;
                hasFallbackValue = true;
                Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup FallbackValue={FallbackValue}", value);
                continue;
            }

            if (string.Equals(key, nameof(Binding.TargetNullValue), StringComparison.OrdinalIgnoreCase))
            {
                targetNullValueText = value;
                hasTargetNullValue = true;
                Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup TargetNullValue={TargetNullValue}", value);
                continue;
            }

            Log.Error("[XamlLoader] TryParseTemplateBindingMarkup unsupported key={Key}", key);
            throw CreateXamlException($"TemplateBinding option '{key}' is not supported.", location);
        }

        if (string.IsNullOrWhiteSpace(sourcePropertyName))
        {
            Log.Error("[XamlLoader] TryParseTemplateBindingMarkup no source property name found");
            throw CreateXamlException("TemplateBinding markup requires a source property.", location);
        }

        markup = new TemplateBindingMarkup(
            sourcePropertyName!,
            fallbackValueText,
            hasFallbackValue,
            targetNullValueText,
            hasTargetNullValue);
        Log.Debug("[XamlLoader] TryParseTemplateBindingMarkup succeeded sourcePropertyName={SourcePropertyName}", sourcePropertyName);
        return true;
    }


    private static object? ConvertTemplateBindingOptionValue(
        string? rawValueText,
        Type valueType,
        FrameworkElement? resourceScope,
        XObject location,
        string optionName)
    {
        Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue optionName={OptionName} valueType={ValueType} rawValue={RawValue}",
            optionName, valueType.Name, rawValueText ?? "null");

        if (rawValueText == null)
        {
            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue returning null - rawValueText is null");
            return null;
        }

        var trimmed = rawValueText.Trim();
        if (TryParseDynamicResourceKey(trimmed, out _))
        {
            var result = new DynamicResourceReferenceExpression(GetMarkupExtensionRequiredValue(trimmed, "DynamicResource", "resource key"));
            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue returning DynamicResourceReferenceExpression");
            return result;
        }

        if (TryParseStaticResourceKey(trimmed, out var staticResourceKey))
        {
            var resolved = ResolveStaticResourceValue(staticResourceKey, resourceScope);
            try
            {
                var result = CoerceResolvedResourceValue(resolved, valueType, $"TemplateBinding {optionName}");
                Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue resolved static resource key={Key}", staticResourceKey);
                return result;
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
            {
                Log.Warning("[XamlLoader] ConvertTemplateBindingOptionValue coercion failed message={Message}", ex.Message);
                throw CreateXamlException($"Failed to parse TemplateBinding {optionName}: {ex.Message}", location, ex);
            }
        }

        if (TryResolveXNull(trimmed, out var isXNull) && isXNull)
        {
            if (valueType.IsValueType && Nullable.GetUnderlyingType(valueType) == null)
            {
                Log.Error("[XamlLoader] ConvertTemplateBindingOptionValue x:Null not assignable to valueType={ValueType}", valueType.Name);
                throw CreateXamlException($"Failed to parse TemplateBinding {optionName}: x:Null is not assignable to '{valueType.Name}'.", location);
            }

            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue returning null for x:Null");
            return null;
        }

        if (TryResolveXType(trimmed, out var xType))
        {
            if (valueType != typeof(object) && valueType != typeof(Type))
            {
                Log.Error("[XamlLoader] ConvertTemplateBindingOptionValue x:Type not assignable to valueType={ValueType}", valueType.Name);
                throw CreateXamlException($"Failed to parse TemplateBinding {optionName}: x:Type is not assignable to '{valueType.Name}'.", location);
            }

            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue returning x:Type");
            return xType;
        }

        if (TryResolveXReference(trimmed, resourceScope, out var xReferenceValue, location))
        {
            if (xReferenceValue is DeferredXReference deferredReference)
            {
                Log.Error("[XamlLoader] ConvertTemplateBindingOptionValue x:Reference not resolved target={Target}", deferredReference.Name);
                throw CreateXamlException(
                    $"TemplateBinding {optionName} could not resolve x:Reference target '{deferredReference.Name}'.",
                    location);
            }

            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue returning x:Reference");
            return xReferenceValue;
        }

        if (TryResolveXStatic(trimmed, out var xStaticValue, location))
        {
            var result = ResourceReferenceResolver.Coerce(xStaticValue, valueType, $"TemplateBinding {optionName}");
            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue returning x:Static");
            return result;
        }

        if (IsMarkupExtensionSyntax(trimmed))
        {
            Log.Error("[XamlLoader] ConvertTemplateBindingOptionValue unsupported markup extension={Value}", trimmed);
            ThrowUnsupportedMarkupExtension(trimmed, $"TemplateBinding {optionName}", location);
        }

        try
        {
            var result = ConvertValue(trimmed, valueType);
            Log.Debug("[XamlLoader] ConvertTemplateBindingOptionValue converted value type={ResultType}", result?.GetType().Name ?? "null");
            return result;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
        {
            Log.Warning("[XamlLoader] ConvertTemplateBindingOptionValue conversion failed message={Message}", ex.Message);
            throw CreateXamlException($"Failed to parse TemplateBinding {optionName}: {ex.Message}", location, ex);
        }
    }


    private static TriggerBase BuildTriggerBase(
        XElement element,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        Func<string, Type?>? setterTargetTypeResolver = null)
    {
        Log.Debug("[XamlLoader] BuildTriggerBase elementName={ElementName} styleTargetType={StyleTargetType}",
            element.Name.LocalName, styleTargetType.Name);

        if (string.Equals(element.Name.LocalName, nameof(Trigger), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerBase building Trigger");
            return BuildPropertyTrigger(element, styleTargetType, resourceScope, setterTargetTypeResolver);
        }

        if (string.Equals(element.Name.LocalName, nameof(DataTrigger), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerBase building DataTrigger");
            return BuildDataTrigger(element, styleTargetType, resourceScope, setterTargetTypeResolver);
        }

        if (string.Equals(element.Name.LocalName, nameof(MultiTrigger), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerBase building MultiTrigger");
            return BuildMultiTrigger(element, styleTargetType, resourceScope, setterTargetTypeResolver);
        }

        if (string.Equals(element.Name.LocalName, nameof(MultiDataTrigger), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerBase building MultiDataTrigger");
            return BuildMultiDataTrigger(element, styleTargetType, resourceScope, setterTargetTypeResolver);
        }

        if (string.Equals(element.Name.LocalName, nameof(EventTrigger), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerBase building EventTrigger");
            return BuildEventTrigger(element, styleTargetType, resourceScope);
        }

        Log.Error("[XamlLoader] BuildTriggerBase invalid trigger element={ElementName}", element.Name.LocalName);
        throw CreateXamlException($"Element '{element.Name.LocalName}' is not a valid trigger.", element);
    }


    private static EventTrigger BuildEventTrigger(XElement element, Type styleTargetType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildEventTrigger entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        var trigger = new EventTrigger
        {
            RoutedEvent = GetRequiredAttributeValue(element, nameof(EventTrigger.RoutedEvent))
        };
        Log.Debug("[XamlLoader] BuildEventTrigger RoutedEvent={RoutedEvent}", trigger.RoutedEvent);

        var sourceName = GetOptionalAttributeValue(element, nameof(EventTrigger.SourceName));
        if (!string.IsNullOrWhiteSpace(sourceName))
        {
            trigger.SourceName = sourceName;
            Log.Debug("[XamlLoader] BuildEventTrigger SourceName={SourceName}", sourceName);
        }

        foreach (var actionElement in EnumerateEventActionElements(element))
        {
            trigger.Actions.Add(BuildTriggerAction(actionElement, styleTargetType, resourceScope));
        }

        Log.Information("[XamlLoader] BuildEventTrigger completed actionCount={ActionCount}", trigger.Actions.Count);
        return trigger;
    }


    private static Trigger BuildPropertyTrigger(
        XElement element,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        Func<string, Type?>? setterTargetTypeResolver)
    {
        Log.Debug("[XamlLoader] BuildPropertyTrigger entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        var propertyText = GetRequiredAttributeValue(element, nameof(Trigger.Property));
        var dependencyProperty = ResolveSetterProperty(styleTargetType, propertyText);
        Log.Debug("[XamlLoader] BuildPropertyTrigger property={Property}", dependencyProperty.Name);

        var rawValue = GetRequiredAttributeValue(element, nameof(Trigger.Value));
        var triggerValue = ConvertValue(rawValue, dependencyProperty.PropertyType);
        Log.Debug("[XamlLoader] BuildPropertyTrigger value={Value}", rawValue);

        var trigger = new Trigger(dependencyProperty, triggerValue);
        foreach (var setterElement in EnumerateSetterElements(element, "Trigger.Setters"))
        {
            trigger.Setters.Add(BuildSetter(setterElement, styleTargetType, resourceScope, setterTargetTypeResolver));
        }

        Log.Debug("[XamlLoader] BuildPropertyTrigger building trigger actions");
        BuildTriggerActions(element, styleTargetType, resourceScope, trigger, "Trigger.EnterActions", "Trigger.ExitActions");

        Log.Information("[XamlLoader] BuildPropertyTrigger completed setterCount={SetterCount} enterActionCount={EnterActionCount} exitActionCount={ExitActionCount}",
            trigger.Setters.Count, trigger.EnterActions.Count, trigger.ExitActions.Count);
        return trigger;
    }


    private static DataTrigger BuildDataTrigger(
        XElement element,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        Func<string, Type?>? setterTargetTypeResolver)
    {
        Log.Debug("[XamlLoader] BuildDataTrigger entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        Binding? binding = null;
        var bindingText = GetOptionalAttributeValue(element, nameof(DataTrigger.Binding));
        if (!string.IsNullOrWhiteSpace(bindingText))
        {
            Log.Debug("[XamlLoader] BuildDataTrigger parsing binding text={BindingText}", bindingText);
            binding = ParseBindingMarkup(bindingText, resourceScope);
        }

        foreach (var child in element.Elements())
        {
            if (!string.Equals(child.Name.LocalName, "DataTrigger.Binding", StringComparison.Ordinal))
            {
                continue;
            }

            var bindingChild = GetSingleChildElementOrThrow(child, "DataTrigger.Binding must contain a single Binding element.", child);
            if (!string.Equals(bindingChild.Name.LocalName, nameof(Binding), StringComparison.Ordinal))
            {
                Log.Error("[XamlLoader] BuildDataTrigger invalid binding child element={ElementName}", bindingChild.Name.LocalName);
                throw CreateXamlException("DataTrigger.Binding must contain a single Binding element.", child);
            }

            binding = BuildBindingElement(bindingChild, typeof(object), resourceScope);
        }

        if (binding == null)
        {
            Log.Error("[XamlLoader] BuildDataTrigger no binding found");
            throw CreateXamlException("DataTrigger requires a Binding.", element);
        }

        var valueText = GetRequiredAttributeValue(element, nameof(DataTrigger.Value));
        var dataTrigger = new DataTrigger(binding, ParseLooseValue(valueText));
        Log.Debug("[XamlLoader] BuildDataTrigger value={Value}", valueText);

        foreach (var setterElement in EnumerateSetterElements(element, "DataTrigger.Setters"))
        {
            dataTrigger.Setters.Add(BuildSetter(setterElement, styleTargetType, resourceScope, setterTargetTypeResolver));
        }

        Log.Debug("[XamlLoader] BuildDataTrigger building trigger actions");
        BuildTriggerActions(element, styleTargetType, resourceScope, dataTrigger, "DataTrigger.EnterActions", "DataTrigger.ExitActions");

        Log.Information("[XamlLoader] BuildDataTrigger completed setterCount={SetterCount} enterActionCount={EnterActionCount} exitActionCount={ExitActionCount}",
            dataTrigger.Setters.Count, dataTrigger.EnterActions.Count, dataTrigger.ExitActions.Count);
        return dataTrigger;
    }


    private static MultiDataTrigger BuildMultiDataTrigger(
        XElement element,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        Func<string, Type?>? setterTargetTypeResolver)
    {
        Log.Debug("[XamlLoader] BuildMultiDataTrigger entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        var multiDataTrigger = new MultiDataTrigger();

        foreach (var conditionElement in EnumerateConditionElements(element, "MultiDataTrigger.Conditions"))
        {
            var condition = BuildCondition(conditionElement, styleTargetType, resourceScope);
            if (condition.Binding == null || condition.Property != null)
            {
                Log.Error("[XamlLoader] BuildMultiDataTrigger invalid condition - requires Binding and forbids Property");
                throw CreateXamlException("MultiDataTrigger condition requires Binding and forbids Property.", conditionElement);
            }

            multiDataTrigger.Conditions.Add(condition);
        }

        if (multiDataTrigger.Conditions.Count == 0)
        {
            Log.Error("[XamlLoader] BuildMultiDataTrigger no conditions found");
            throw CreateXamlException("MultiDataTrigger requires at least one Condition.", element);
        }

        Log.Debug("[XamlLoader] BuildMultiDataTrigger conditionCount={ConditionCount}", multiDataTrigger.Conditions.Count);

        foreach (var setterElement in EnumerateSetterElements(element, "MultiDataTrigger.Setters"))
        {
            multiDataTrigger.Setters.Add(BuildSetter(setterElement, styleTargetType, resourceScope, setterTargetTypeResolver));
        }

        Log.Debug("[XamlLoader] BuildMultiDataTrigger building trigger actions");
        BuildTriggerActions(
            element,
            styleTargetType,
            resourceScope,
            multiDataTrigger,
            "MultiDataTrigger.EnterActions",
            "MultiDataTrigger.ExitActions");

        Log.Information("[XamlLoader] BuildMultiDataTrigger completed setterCount={SetterCount} enterActionCount={EnterActionCount} exitActionCount={ExitActionCount}",
            multiDataTrigger.Setters.Count, multiDataTrigger.EnterActions.Count, multiDataTrigger.ExitActions.Count);
        return multiDataTrigger;
    }


    private static MultiTrigger BuildMultiTrigger(
        XElement element,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        Func<string, Type?>? setterTargetTypeResolver)
    {
        Log.Debug("[XamlLoader] BuildMultiTrigger entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        var multiTrigger = new MultiTrigger();

        foreach (var conditionElement in EnumerateConditionElements(element, "MultiTrigger.Conditions"))
        {
            var condition = BuildCondition(conditionElement, styleTargetType, resourceScope);
            if (condition.Property == null || condition.Binding != null)
            {
                Log.Error("[XamlLoader] BuildMultiTrigger invalid condition - requires Property and forbids Binding");
                throw CreateXamlException("MultiTrigger condition requires Property and forbids Binding.", conditionElement);
            }

            multiTrigger.Conditions.Add(condition);
        }

        if (multiTrigger.Conditions.Count == 0)
        {
            Log.Error("[XamlLoader] BuildMultiTrigger no conditions found");
            throw CreateXamlException("MultiTrigger requires at least one Condition.", element);
        }

        Log.Debug("[XamlLoader] BuildMultiTrigger conditionCount={ConditionCount}", multiTrigger.Conditions.Count);

        foreach (var setterElement in EnumerateSetterElements(element, "MultiTrigger.Setters"))
        {
            multiTrigger.Setters.Add(BuildSetter(setterElement, styleTargetType, resourceScope, setterTargetTypeResolver));
        }

        Log.Debug("[XamlLoader] BuildMultiTrigger building trigger actions");
        BuildTriggerActions(
            element,
            styleTargetType,
            resourceScope,
            multiTrigger,
            "MultiTrigger.EnterActions",
            "MultiTrigger.ExitActions");

        Log.Information("[XamlLoader] BuildMultiTrigger completed setterCount={SetterCount} enterActionCount={EnterActionCount} exitActionCount={ExitActionCount}",
            multiTrigger.Setters.Count, multiTrigger.EnterActions.Count, multiTrigger.ExitActions.Count);
        return multiTrigger;
    }


    private static IEnumerable<XElement> EnumerateSetterElements(XElement triggerElement, string propertyElementName)
    {
        Log.Debug("[XamlLoader] EnumerateSetterElements propertyElementName={PropertyElementName}", propertyElementName);

        foreach (var child in triggerElement.Elements())
        {
            if (string.Equals(child.Name.LocalName, nameof(Setter), StringComparison.Ordinal))
            {
                yield return child;
                continue;
            }

            if (!string.Equals(child.Name.LocalName, propertyElementName, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var setterElement in child.Elements())
            {
                if (!string.Equals(setterElement.Name.LocalName, nameof(Setter), StringComparison.Ordinal))
                {
                    Log.Error("[XamlLoader] EnumerateSetterElements invalid element in {PropertyElementName} element={ElementName}",
                        propertyElementName, setterElement.Name.LocalName);
                    throw CreateXamlException($"{propertyElementName} can only contain Setter elements.", setterElement);
                }

                yield return setterElement;
            }
        }
    }


    private static IEnumerable<XElement> EnumerateConditionElements(XElement triggerElement, string propertyElementName)
    {
        Log.Debug("[XamlLoader] EnumerateConditionElements propertyElementName={PropertyElementName}", propertyElementName);

        foreach (var child in triggerElement.Elements())
        {
            if (string.Equals(child.Name.LocalName, nameof(Condition), StringComparison.Ordinal))
            {
                yield return child;
                continue;
            }

            if (!string.Equals(child.Name.LocalName, propertyElementName, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var conditionElement in child.Elements())
            {
                if (!string.Equals(conditionElement.Name.LocalName, nameof(Condition), StringComparison.Ordinal))
                {
                    Log.Error("[XamlLoader] EnumerateConditionElements invalid element in {PropertyElementName} element={ElementName}",
                        propertyElementName, conditionElement.Name.LocalName);
                    throw CreateXamlException($"{propertyElementName} can only contain Condition elements.", conditionElement);
                }

                yield return conditionElement;
            }
        }
    }


    private static Condition BuildCondition(XElement element, Type styleTargetType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildCondition entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        DependencyProperty? property = null;
        var propertyText = GetOptionalAttributeValue(element, nameof(Condition.Property));
        if (!string.IsNullOrWhiteSpace(propertyText))
        {
            property = ResolveSetterProperty(styleTargetType, propertyText);
            Log.Debug("[XamlLoader] BuildCondition property={Property}", property?.Name ?? "null");
        }

        Binding? binding = null;
        var bindingText = GetOptionalAttributeValue(element, nameof(Condition.Binding));
        if (!string.IsNullOrWhiteSpace(bindingText))
        {
            Log.Debug("[XamlLoader] BuildCondition parsing binding text={BindingText}", bindingText);
            binding = ParseBindingMarkup(bindingText, resourceScope);
        }

        var rawValue = GetRequiredAttributeValue(element, nameof(Condition.Value));
        var value = property == null
            ? ParseLooseValue(rawValue)
            : ConvertValue(rawValue, property.PropertyType);
        Log.Debug("[XamlLoader] BuildCondition value={Value}", rawValue);

        foreach (var child in element.Elements())
        {
            if (!string.Equals(child.Name.LocalName, "Condition.Binding", StringComparison.Ordinal))
            {
                continue;
            }

            var bindingChild = GetSingleChildElementOrThrow(child, "Condition.Binding must contain a single Binding element.", child);
            if (!string.Equals(bindingChild.Name.LocalName, nameof(Binding), StringComparison.Ordinal))
            {
                Log.Error("[XamlLoader] BuildCondition invalid binding child element={ElementName}", bindingChild.Name.LocalName);
                throw CreateXamlException("Condition.Binding must contain a single Binding element.", child);
            }

            binding = BuildBindingElement(bindingChild, typeof(object), resourceScope);
        }

        Log.Information("[XamlLoader] BuildCondition completed hasProperty={HasProperty} hasBinding={HasBinding}",
            property != null, binding != null);
        return new Condition
        {
            Property = property,
            Binding = binding,
            Value = value
        };
    }


    private static void BuildTriggerActions(
        XElement triggerElement,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        TriggerBase trigger,
        string enterActionsElementName,
        string exitActionsElementName)
    {
        Log.Debug("[XamlLoader] BuildTriggerActions enterActionsElement={EnterActionsElement} exitActionsElement={ExitActionsElement}",
            enterActionsElementName, exitActionsElementName);

        foreach (var actionElement in EnumerateActionElements(triggerElement, enterActionsElementName))
        {
            trigger.EnterActions.Add(BuildTriggerAction(actionElement, styleTargetType, resourceScope));
        }

        foreach (var actionElement in EnumerateActionElements(triggerElement, exitActionsElementName))
        {
            trigger.ExitActions.Add(BuildTriggerAction(actionElement, styleTargetType, resourceScope));
        }

        Log.Debug("[XamlLoader] BuildTriggerActions completed enterActionCount={EnterActionCount} exitActionCount={ExitActionCount}",
            trigger.EnterActions.Count, trigger.ExitActions.Count);
    }


    private static IEnumerable<XElement> EnumerateActionElements(XElement triggerElement, string propertyElementName)
    {
        Log.Debug("[XamlLoader] EnumerateActionElements propertyElementName={PropertyElementName}", propertyElementName);

        foreach (var child in triggerElement.Elements())
        {
            if (!string.Equals(child.Name.LocalName, propertyElementName, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var actionElement in child.Elements())
            {
                yield return actionElement;
            }
        }
    }


    private static IEnumerable<XElement> EnumerateEventActionElements(XElement triggerElement)
    {
        Log.Debug("[XamlLoader] EnumerateEventActionElements entered");

        foreach (var child in triggerElement.Elements())
        {
            if (string.Equals(child.Name.LocalName, "EventTrigger.Actions", StringComparison.Ordinal))
            {
                foreach (var actionElement in child.Elements())
                {
                    yield return actionElement;
                }

                continue;
            }

            // Allow direct action children for convenience.
            if (string.Equals(child.Name.LocalName, nameof(SetValueAction), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(BeginStoryboard), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(StopStoryboard), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(PauseStoryboard), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(ResumeStoryboard), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(SeekStoryboard), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(RemoveStoryboard), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(SetStoryboardSpeedRatio), StringComparison.Ordinal) ||
                string.Equals(child.Name.LocalName, nameof(SkipStoryboardToFill), StringComparison.Ordinal))
            {
                yield return child;
            }
        }
    }


    private static TriggerAction BuildTriggerAction(XElement actionElement, Type styleTargetType, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildTriggerAction actionName={ActionName} styleTargetType={StyleTargetType}",
            actionElement.Name.LocalName, styleTargetType.Name);

        if (string.Equals(actionElement.Name.LocalName, nameof(SetValueAction), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerAction building SetValueAction");
            var propertyText = GetRequiredAttributeValue(actionElement, nameof(Setter.Property));
            var dependencyProperty = ResolveSetterProperty(styleTargetType, propertyText);
            var valueText = GetRequiredAttributeValue(actionElement, nameof(Setter.Value));

            Log.Debug("[XamlLoader] BuildTriggerAction SetValueAction property={Property} value={Value}", dependencyProperty.Name, valueText);

            object convertedValue;
            if (TryParseDynamicResourceKey(valueText, out _))
            {
                convertedValue = new DynamicResourceReferenceExpression(
                    GetMarkupExtensionRequiredValue(valueText, "DynamicResource", "resource key"));
                Log.Debug("[XamlLoader] BuildTriggerAction SetValueAction using DynamicResource");
            }
            else if (TryParseStaticResourceKey(valueText, out var staticResourceKey))
            {
                var resolved = ResolveStaticResourceValue(staticResourceKey, resourceScope);
                convertedValue = CoerceResolvedResourceValue(
                    resolved,
                    dependencyProperty.PropertyType,
                    $"SetValueAction for {styleTargetType.Name}.{dependencyProperty.Name}");
                Log.Debug("[XamlLoader] BuildTriggerAction SetValueAction resolved StaticResource key={Key}", staticResourceKey);
            }
            else
            {
                convertedValue = ConvertAssignableTextValue(
                    valueText,
                    dependencyProperty.PropertyType,
                    resourceScope,
                    actionElement,
                    $"SetValueAction for {styleTargetType.Name}.{dependencyProperty.Name}");

                if (convertedValue is DeferredXReference deferredReference)
                {
                    Log.Error("[XamlLoader] BuildTriggerAction SetValueAction unresolved x:Reference target={Target}", deferredReference.Name);
                    throw CreateXamlException(
                        $"SetValueAction for {styleTargetType.Name}.{dependencyProperty.Name} could not resolve x:Reference target '{deferredReference.Name}'.",
                        actionElement);
                }
            }

            Log.Information("[XamlLoader] BuildTriggerAction SetValueAction completed property={Property}", dependencyProperty.Name);
            return new SetValueAction(dependencyProperty, convertedValue);
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(BeginStoryboard), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerAction building BeginStoryboard");
            var action = new BeginStoryboard();
            var name = GetOptionalAttributeValue(actionElement, nameof(BeginStoryboard.Name));
            if (!string.IsNullOrWhiteSpace(name))
            {
                action.Name = name;
                Log.Debug("[XamlLoader] BuildTriggerAction BeginStoryboard Name={Name}", name);
            }

            var handoff = GetOptionalAttributeValue(actionElement, nameof(BeginStoryboard.HandoffBehavior));
            if (!string.IsNullOrWhiteSpace(handoff))
            {
                action.HandoffBehavior = ParseEnumValue<HandoffBehavior>(handoff);
                Log.Debug("[XamlLoader] BuildTriggerAction BeginStoryboard HandoffBehavior={HandoffBehavior}", handoff);
            }

            var storyboardValue = GetOptionalAttributeValue(actionElement, nameof(BeginStoryboard.Storyboard));
            if (!string.IsNullOrWhiteSpace(storyboardValue))
            {
                if (TryParseStaticResourceKey(storyboardValue, out var storyboardResourceKey))
                {
                    var resolved = ResolveStaticResourceValue(storyboardResourceKey, resourceScope);
                    action.Storyboard = resolved as Storyboard
                        ?? throw CreateXamlException(
                            $"BeginStoryboard Storyboard resource '{storyboardResourceKey}' is not a Storyboard.",
                            actionElement);
                    Log.Debug("[XamlLoader] BuildTriggerAction BeginStoryboard resolved StaticResource key={Key}", storyboardResourceKey);
                }
                else if (TryParseDynamicResourceKey(storyboardValue, out var dynamicStoryboardResourceKey))
                {
                    action.StoryboardResourceReference = new DynamicResourceReferenceExpression(dynamicStoryboardResourceKey);
                    Log.Debug("[XamlLoader] BuildTriggerAction BeginStoryboard using DynamicResource");
                }
            }

            foreach (var child in actionElement.Elements())
            {
                if (string.Equals(child.Name.LocalName, nameof(Storyboard), StringComparison.Ordinal))
                {
                    action.Storyboard = (Storyboard)BuildObject(child, null, resourceScope);
                }
            }

            if (action.Storyboard == null && action.StoryboardResourceReference == null)
            {
                Log.Error("[XamlLoader] BuildTriggerAction BeginStoryboard no Storyboard found");
                throw CreateXamlException("BeginStoryboard requires a Storyboard.", actionElement);
            }

            Log.Information("[XamlLoader] BuildTriggerAction BeginStoryboard completed hasStoryboard={HasStoryboard} hasResourceReference={HasResourceReference}",
                action.Storyboard != null, action.StoryboardResourceReference != null);
            return action;
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(StopStoryboard), StringComparison.Ordinal))
        {
            var beginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(StopStoryboard.BeginStoryboardName));
            Log.Debug("[XamlLoader] BuildTriggerAction StopStoryboard BeginStoryboardName={BeginStoryboardName}", beginStoryboardName);
            Log.Information("[XamlLoader] BuildTriggerAction StopStoryboard completed");
            return new StopStoryboard
            {
                BeginStoryboardName = beginStoryboardName
            };
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(PauseStoryboard), StringComparison.Ordinal))
        {
            var beginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(PauseStoryboard.BeginStoryboardName));
            Log.Debug("[XamlLoader] BuildTriggerAction PauseStoryboard BeginStoryboardName={BeginStoryboardName}", beginStoryboardName);
            Log.Information("[XamlLoader] BuildTriggerAction PauseStoryboard completed");
            return new PauseStoryboard
            {
                BeginStoryboardName = beginStoryboardName
            };
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(ResumeStoryboard), StringComparison.Ordinal))
        {
            var beginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(ResumeStoryboard.BeginStoryboardName));
            Log.Debug("[XamlLoader] BuildTriggerAction ResumeStoryboard BeginStoryboardName={BeginStoryboardName}", beginStoryboardName);
            Log.Information("[XamlLoader] BuildTriggerAction ResumeStoryboard completed");
            return new ResumeStoryboard
            {
                BeginStoryboardName = beginStoryboardName
            };
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(RemoveStoryboard), StringComparison.Ordinal))
        {
            var beginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(RemoveStoryboard.BeginStoryboardName));
            Log.Debug("[XamlLoader] BuildTriggerAction RemoveStoryboard BeginStoryboardName={BeginStoryboardName}", beginStoryboardName);
            Log.Information("[XamlLoader] BuildTriggerAction RemoveStoryboard completed");
            return new RemoveStoryboard
            {
                BeginStoryboardName = beginStoryboardName
            };
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(SeekStoryboard), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerAction building SeekStoryboard");
            var seek = new SeekStoryboard
            {
                BeginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(SeekStoryboard.BeginStoryboardName))
            };

            var offset = GetOptionalAttributeValue(actionElement, nameof(SeekStoryboard.Offset));
            if (!string.IsNullOrWhiteSpace(offset))
            {
                seek.Offset = TimeSpan.Parse(offset, CultureInfo.InvariantCulture);
                Log.Debug("[XamlLoader] BuildTriggerAction SeekStoryboard Offset={Offset}", offset);
            }

            var origin = GetOptionalAttributeValue(actionElement, nameof(SeekStoryboard.Origin));
            if (!string.IsNullOrWhiteSpace(origin))
            {
                seek.Origin = ParseEnumValue<TimeSeekOrigin>(origin);
                Log.Debug("[XamlLoader] BuildTriggerAction SeekStoryboard Origin={Origin}", origin);
            }

            Log.Information("[XamlLoader] BuildTriggerAction SeekStoryboard completed");
            return seek;
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(SetStoryboardSpeedRatio), StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] BuildTriggerAction building SetStoryboardSpeedRatio");
            var setSpeedRatio = new SetStoryboardSpeedRatio
            {
                BeginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(SetStoryboardSpeedRatio.BeginStoryboardName))
            };

            var speedRatioText = GetOptionalAttributeValue(actionElement, nameof(SetStoryboardSpeedRatio.SpeedRatio));
            if (!string.IsNullOrWhiteSpace(speedRatioText))
            {
                if (!float.TryParse(speedRatioText, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedSpeedRatio))
                {
                    Log.Error("[XamlLoader] BuildTriggerAction SetStoryboardSpeedRatio invalid SpeedRatio={SpeedRatio}", speedRatioText);
                    throw CreateXamlException(
                        $"SetStoryboardSpeedRatio SpeedRatio value '{speedRatioText}' is not valid. Use a finite positive number.",
                        actionElement);
                }

                if (!float.IsFinite(parsedSpeedRatio) || parsedSpeedRatio <= 0f)
                {
                    Log.Error("[XamlLoader] BuildTriggerAction SetStoryboardSpeedRatio invalid SpeedRatio={SpeedRatio}", parsedSpeedRatio);
                    throw CreateXamlException(
                        $"SetStoryboardSpeedRatio SpeedRatio value '{speedRatioText}' must be finite and greater than 0.",
                        actionElement);
                }

                setSpeedRatio.SpeedRatio = parsedSpeedRatio;
                Log.Debug("[XamlLoader] BuildTriggerAction SetStoryboardSpeedRatio SpeedRatio={SpeedRatio}", parsedSpeedRatio);
            }

            Log.Information("[XamlLoader] BuildTriggerAction SetStoryboardSpeedRatio completed");
            return setSpeedRatio;
        }

        if (string.Equals(actionElement.Name.LocalName, nameof(SkipStoryboardToFill), StringComparison.Ordinal))
        {
            var beginStoryboardName = GetRequiredAttributeValue(actionElement, nameof(SkipStoryboardToFill.BeginStoryboardName));
            Log.Debug("[XamlLoader] BuildTriggerAction SkipStoryboardToFill BeginStoryboardName={BeginStoryboardName}", beginStoryboardName);
            Log.Information("[XamlLoader] BuildTriggerAction SkipStoryboardToFill completed");
            return new SkipStoryboardToFill
            {
                BeginStoryboardName = beginStoryboardName
            };
        }

        Log.Error("[XamlLoader] BuildTriggerAction unsupported action type={ActionType}", actionElement.Name.LocalName);
        throw CreateXamlException(
            $"Trigger action '{actionElement.Name.LocalName}' is not supported.",
            actionElement,
            code: XamlDiagnosticCode.UnsupportedConstruct,
            hint: "Use BeginStoryboard or supported trigger actions only.");
    }


    private static Setter BuildSetter(
        XElement element,
        Type styleTargetType,
        FrameworkElement? resourceScope,
        Func<string, Type?>? setterTargetTypeResolver = null)
    {
        Log.Debug("[XamlLoader] BuildSetter entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        var targetName = GetOptionalAttributeValue(element, "TargetName") ?? string.Empty;
        var propertyText = GetRequiredAttributeValue(element, nameof(Setter.Property));
        var dependencyProperty = ResolveSetterProperty(styleTargetType, propertyText, targetName, setterTargetTypeResolver);
        Log.Debug("[XamlLoader] BuildSetter targetName={TargetName} property={Property}", targetName, dependencyProperty.Name);

        var convertedValue = BuildSetterValue(element, styleTargetType, dependencyProperty, resourceScope);
        Log.Debug("[XamlLoader] BuildSetter completed targetName={TargetName} property={Property}", targetName, dependencyProperty.Name);

        return new Setter(targetName, dependencyProperty, convertedValue);
    }


    private static EventSetter BuildEventSetter(XElement element, Type styleTargetType, object? codeBehind)
    {
        Log.Debug("[XamlLoader] BuildEventSetter entered styleTargetType={StyleTargetType}", styleTargetType.Name);

        var eventName = GetRequiredAttributeValue(element, "Event");
        var handlerName = GetRequiredAttributeValue(element, "Handler");
        var handledEventsTooText = GetOptionalAttributeValue(element, "HandledEventsToo");
        var handledEventsToo = false;

        Log.Debug("[XamlLoader] BuildEventSetter eventName={EventName} handlerName={HandlerName}", eventName, handlerName);

        if (!string.IsNullOrWhiteSpace(handledEventsTooText) &&
            !bool.TryParse(handledEventsTooText, out handledEventsToo))
        {
            Log.Error("[XamlLoader] BuildEventSetter invalid HandledEventsToo value={Value}", handledEventsTooText);
            throw CreateXamlException(
                $"EventSetter HandledEventsToo value '{handledEventsTooText}' is not valid. Use 'True' or 'False'.",
                element);
        }

        if (codeBehind == null)
        {
            Log.Error("[XamlLoader] BuildEventSetter codeBehind is null");
            throw CreateXamlException(
                $"EventSetter for '{eventName}' requires a code-behind instance to resolve handler '{handlerName}'.",
                element);
        }

        var routedEvent = EventTrigger.ResolveRoutedEvent(styleTargetType, eventName);
        if (routedEvent == null)
        {
            Log.Error("[XamlLoader] BuildEventSetter could not resolve RoutedEvent eventName={EventName} styleTargetType={StyleTargetType}",
                eventName, styleTargetType.Name);
            throw CreateXamlException(
                $"RoutedEvent '{eventName}' could not be resolved on '{styleTargetType.Name}'.",
                element);
        }

        var method = ResolveCodeBehindHandlerMethod(codeBehind, handlerName);
        if (!IsSupportedEventSetterHandlerSignature(method, styleTargetType))
        {
            Log.Error("[XamlLoader] BuildEventSetter unsupported handler signature handlerName={HandlerName}", handlerName);
            throw CreateXamlException(
                $"EventSetter handler '{handlerName}' is not supported. Use 0, 1, or 2 parameters compatible with sender/args.",
                element);
        }

        var parameters = XamlTypeResolver.GetMethodParameters(method);
        var delegateType = parameters.Length switch
        {
            0 => typeof(Action),
            1 => typeof(Action<>).MakeGenericType(parameters[0].ParameterType),
            2 => typeof(Action<,>).MakeGenericType(parameters[0].ParameterType, parameters[1].ParameterType),
            _ => throw CreateXamlException(
                $"EventSetter handler '{handlerName}' is not supported. Use 0, 1, or 2 parameters compatible with sender/args.",
                element)
        };

        Log.Debug("[XamlLoader] BuildEventSetter delegateType={DelegateType} parameterCount={ParameterCount}", delegateType.Name, parameters.Length);

        Delegate handler;
        try
        {
            handler = Delegate.CreateDelegate(delegateType, codeBehind, method);
        }
        catch (ArgumentException ex)
        {
            Log.Error("[XamlLoader] BuildEventSetter could not create delegate ex={Message}", ex.Message);
            throw CreateXamlException(
                $"Handler method '{handlerName}' on code-behind type '{codeBehind.GetType().Name}' could not be bound to a supported EventSetter delegate shape.",
                element,
                ex);
        }

        Log.Information("[XamlLoader] BuildEventSetter completed eventName={EventName} handlerName={HandlerName} handledEventsToo={HandledEventsToo}",
            eventName, handlerName, handledEventsToo);
        return new EventSetter(eventName, handler, handledEventsToo);
    }


    private static object BuildSetterValue(
        XElement setterElement,
        Type styleTargetType,
        DependencyProperty dependencyProperty,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] BuildSetterValue entered styleTargetType={StyleTargetType} property={Property}",
            styleTargetType.Name, dependencyProperty.Name);

        var valueText = GetOptionalAttributeValue(setterElement, nameof(Setter.Value));
        var valueElements = setterElement.Elements()
            .Where(child => string.Equals(child.Name.LocalName, "Setter.Value", StringComparison.Ordinal))
            .ToList();

        if (!string.IsNullOrWhiteSpace(valueText) && valueElements.Count > 0)
        {
            Log.Error("[XamlLoader] BuildSetterValue both Value attribute and Setter.Value property element defined");
            throw CreateXamlException("Setter cannot define both Value attribute and Setter.Value property element.", setterElement);
        }

        if (valueElements.Count > 1)
        {
            Log.Error("[XamlLoader] BuildSetterValue multiple Setter.Value elements count={Count}", valueElements.Count);
            throw CreateXamlException("Setter can contain at most one Setter.Value property element.", setterElement);
        }

        var unexpectedChild = setterElement.Elements()
            .FirstOrDefault(child => !string.Equals(child.Name.LocalName, "Setter.Value", StringComparison.Ordinal));
        if (unexpectedChild != null)
        {
            Log.Error("[XamlLoader] BuildSetterValue unexpected child element={ElementName}", unexpectedChild.Name.LocalName);
            throw CreateXamlException("Setter only supports Setter.Value child elements.", unexpectedChild);
        }

        if (!string.IsNullOrWhiteSpace(valueText))
        {
            var result = ConvertSetterTextValue(
                valueText,
                styleTargetType,
                dependencyProperty,
                resourceScope,
                setterElement);
            Log.Debug("[XamlLoader] BuildSetterValue completed with text value");
            return result;
        }

        if (valueElements.Count == 1)
        {
            var valueElement = valueElements[0];
            var contentCardinality = GetChildElementCardinality(valueElement, out var contentElement);
            if (contentCardinality == ChildElementCardinality.Multiple)
            {
                Log.Error("[XamlLoader] BuildSetterValue Setter.Value has multiple children");
                throw CreateXamlException("Setter.Value must contain either one object element or text content.", valueElement);
            }

            if (contentCardinality == ChildElementCardinality.Single && contentElement != null)
            {
                var built = BuildObject(contentElement, codeBehind: null, resourceScope);
                var result = CoerceResolvedResourceValue(
                    built,
                    dependencyProperty.PropertyType,
                    $"Setter for {styleTargetType.Name}.{dependencyProperty.Name}");
                Log.Debug("[XamlLoader] BuildSetterValue completed with single child object builtType={BuiltType}",
                    built?.GetType().Name ?? "null");
                return result;
            }

            var rawText = (valueElement.Value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(rawText))
            {
                Log.Error("[XamlLoader] BuildSetterValue Setter.Value has empty text content");
                throw CreateXamlException("Setter.Value requires either text content or a single child object element.", valueElement);
            }

            var textResult = ConvertSetterTextValue(
                rawText,
                styleTargetType,
                dependencyProperty,
                resourceScope,
                valueElement);
            Log.Debug("[XamlLoader] BuildSetterValue completed with text content");
            return textResult;
        }

        Log.Error("[XamlLoader] BuildSetterValue no Value or Setter.Value found");
        throw CreateXamlException(
            $"Element '{setterElement.Name.LocalName}' requires attribute '{nameof(Setter.Value)}' or a Setter.Value property element.",
            setterElement);
    }


    private static object ConvertSetterTextValue(
        string rawValueText,
        Type styleTargetType,
        DependencyProperty dependencyProperty,
        FrameworkElement? resourceScope,
        XObject location)
    {
        Log.Debug("[XamlLoader] ConvertSetterTextValue rawValue={RawValue} property={Property}", rawValueText, dependencyProperty.Name);

        if (TryParseDynamicResourceKey(rawValueText, out _))
        {
            var result = new DynamicResourceReferenceExpression(
                GetMarkupExtensionRequiredValue(rawValueText, "DynamicResource", "resource key"));
            Log.Debug("[XamlLoader] ConvertSetterTextValue returning DynamicResourceReferenceExpression");
            return result;
        }

        if (TryParseStaticResourceKey(rawValueText, out var staticResourceKey))
        {
            var resolved = ResolveStaticResourceValue(staticResourceKey, resourceScope);
            var result = CoerceResolvedResourceValue(
                resolved,
                dependencyProperty.PropertyType,
                $"Setter for {styleTargetType.Name}.{dependencyProperty.Name}");
            Log.Debug("[XamlLoader] ConvertSetterTextValue resolved StaticResource key={Key}", staticResourceKey);
            return result;
        }

        var converted = ConvertAssignableTextValue(
            rawValueText,
            dependencyProperty.PropertyType,
            resourceScope,
            location,
            $"Setter for {styleTargetType.Name}.{dependencyProperty.Name}");
        if (converted is DeferredXReference deferredReference)
        {
            Log.Error("[XamlLoader] ConvertSetterTextValue unresolved x:Reference target={Target}", deferredReference.Name);
            throw CreateXamlException(
                $"Setter for {styleTargetType.Name}.{dependencyProperty.Name} could not resolve x:Reference target '{deferredReference.Name}'.",
                location);
        }

        Log.Debug("[XamlLoader] ConvertSetterTextValue completed convertedType={ConvertedType}", converted?.GetType().Name ?? "null");
        return converted;
    }


    private static DependencyProperty ResolveSetterProperty(
        Type styleTargetType,
        string propertyText,
        string? targetName = null,
        Func<string, Type?>? setterTargetTypeResolver = null)
    {
        Log.Debug("[XamlLoader] ResolveSetterProperty styleTargetType={StyleTargetType} propertyText={PropertyText} targetName={TargetName}",
            styleTargetType.Name, propertyText, targetName ?? "null");

        if (propertyText.Contains('.', StringComparison.Ordinal))
        {
            var separatorIndex = propertyText.IndexOf('.');
            var ownerTypeName = propertyText[..separatorIndex];
            var propertyName = propertyText[(separatorIndex + 1)..];
            var ownerType = ResolveElementType(ownerTypeName);
            var result = ResolveDependencyProperty(ownerType, propertyName)
                   ?? throw new InvalidOperationException(
                       $"Dependency property '{propertyText}' was not found.");
            Log.Debug("[XamlLoader] ResolveSetterProperty resolved via owner.type={OwnerType}.{PropertyName}", ownerTypeName, propertyName);
            return result;
        }

        if (!string.IsNullOrWhiteSpace(targetName) && setterTargetTypeResolver != null)
        {
            var targetType = setterTargetTypeResolver(targetName);
            if (targetType == null)
            {
                Log.Error("[XamlLoader] ResolveSetterProperty template target not found targetName={TargetName}", targetName);
                throw new InvalidOperationException(
                    $"Template target '{targetName}' was not found while resolving dependency property '{propertyText}'.");
            }

            var result = ResolveDependencyProperty(targetType, propertyText)
                   ?? throw new InvalidOperationException(
                       $"Dependency property '{propertyText}' was not found on template target '{targetType.Name}'.");
            Log.Debug("[XamlLoader] ResolveSetterProperty resolved via template target targetType={TargetType}.{PropertyName}", targetType.Name, propertyText);
            return result;
        }

        var finalResult = ResolveDependencyProperty(styleTargetType, propertyText)
               ?? throw new InvalidOperationException(
                   $"Dependency property '{propertyText}' was not found on '{styleTargetType.Name}'.");
        Log.Debug("[XamlLoader] ResolveSetterProperty resolved styleTargetType={StyleTargetType}.{PropertyName}", styleTargetType.Name, propertyText);
        return finalResult;
    }


    private readonly record struct TemplateBindingRegistration(
        string TargetName,
        DependencyProperty TargetProperty,
        DependencyProperty SourceProperty,
        object? FallbackValue,
        object? TargetNullValue);


    private readonly record struct TemplateAnalysis(
        IReadOnlyList<TemplateBindingRegistration> Bindings,
        IReadOnlyDictionary<string, Type> NamedElementTypes);


    private readonly record struct TemplateBindingMarkup(
        string SourcePropertyName,
        string? FallbackValueText,
        bool HasFallbackValue,
        string? TargetNullValueText,
        bool HasTargetNullValue);


}
