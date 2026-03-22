using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class Label : ContentControl
{
    private static readonly Lazy<Style> DefaultLabelStyle = new(BuildDefaultLabelStyle);
    private static readonly Serilog.ILogger Log = Logger.GetFor<Label>();

    public static readonly DependencyProperty TargetProperty =
        DependencyProperty.Register(
            nameof(Target),
            typeof(UIElement),
            typeof(Label),
            new FrameworkPropertyMetadata(
                null,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Label label)
                    {
                        label.OnTargetChanged(args.OldValue as UIElement, args.NewValue as UIElement);
                    }
                }));

    public Label()
    {
        Log.Debug("[Label] Label constructor entered");
        try
        {
            Focusable = false;
            Log.Debug("[Label] Label constructor completed, Focusable=false");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] Label constructor failed");
            throw;
        }
    }

    public UIElement? Target
    {
        get
        {
            var value = GetValue<UIElement>(TargetProperty);
            Log.Debug("[Label] Target getter returned {Target}", value);
            return value;
        }
        set
        {
            Log.Debug("[Label] Target setter called with {NewTarget}", value);
            SetValue(TargetProperty, value);
        }
    }

    internal UIElement? ResolveAccessKeyTarget()
    {
        Log.Debug("[Label] ResolveAccessKeyTarget entered");
        try
        {
            if (Target != null)
            {
                Log.Debug("[Label] ResolveAccessKeyTarget returning explicit Target={Target}", Target);
                return Target;
            }
            Log.Debug("[Label] ResolveAccessKeyTarget returning this={This}", this);
            return this;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] ResolveAccessKeyTarget failed");
            throw;
        }
    }

    internal string GetAutomationContentText()
    {
        Log.Debug("[Label] GetAutomationContentText entered");
        try
        {
            var result = ExtractAutomationText(Content);
            Log.Debug("[Label] GetAutomationContentText completed with result={Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] GetAutomationContentText failed");
            throw;
        }
    }

    protected override Style? GetFallbackStyle()
    {
        Log.Debug("[Label] GetFallbackStyle entered");
        try
        {
            var result = DefaultLabelStyle.Value;
            Log.Debug("[Label] GetFallbackStyle completed, returning default style");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] GetFallbackStyle failed");
            throw;
        }
    }

    private void OnTargetChanged(UIElement? oldTarget, UIElement? newTarget)
    {
        Log.Debug("[Label] OnTargetChanged entered with oldTarget={OldTarget}, newTarget={NewTarget}", oldTarget, newTarget);
        try
        {
            if (oldTarget != null &&
                ReferenceEquals(AutomationProperties.GetLabeledBy(oldTarget), this))
            {
                Log.Debug("[Label] OnTargetChanged clearing labeled-by reference on oldTarget={OldTarget}", oldTarget);
                AutomationProperties.SetLabeledBy(oldTarget, null);
            }
            else
            {
                Log.Debug("[Label] OnTargetChanged skipping oldTarget clear, condition not met: oldTarget={OldTarget}, labeledBy={LabeledBy}",
                    oldTarget, oldTarget != null ? AutomationProperties.GetLabeledBy(oldTarget) : null);
            }

            if (newTarget != null)
            {
                Log.Debug("[Label] OnTargetChanged setting labeled-by reference on newTarget={NewTarget} to this={This}", newTarget, this);
                AutomationProperties.SetLabeledBy(newTarget, this);
            }
            else
            {
                Log.Debug("[Label] OnTargetChanged skipping newTarget assignment, newTarget is null");
            }

            Log.Debug("[Label] OnTargetChanged completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] OnTargetChanged failed");
            throw;
        }
    }

    private static Style BuildDefaultLabelStyle()
    {
        Log.Debug("[Label] BuildDefaultLabelStyle entered");
        try
        {
            var style = new Style(typeof(Label));
            Log.Debug("[Label] BuildDefaultLabelStyle created new Style, adding template setter");
            style.Setters.Add(new Setter(TemplateProperty, BuildDefaultLabelTemplate()));
            Log.Debug("[Label] BuildDefaultLabelStyle completed, returning style");
            return style;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] BuildDefaultLabelStyle failed");
            throw;
        }
    }

    private static ControlTemplate BuildDefaultLabelTemplate()
    {
        Log.Debug("[Label] BuildDefaultLabelTemplate entered");
        try
        {
            var template = new ControlTemplate(static _ =>
            {
                Log.Debug("[Label] BuildDefaultLabelTemplate creating border with Name=PART_Border");
                var border = new Border
                {
                    Name = "PART_Border"
                };

                border.Child = new ContentPresenter
                {
                    Name = "PART_ContentPresenter",
                    ContentSource = nameof(Content),
                    RecognizesAccessKey = true
                };

                Log.Debug("[Label] BuildDefaultLabelTemplate border setup completed");
                return border;
            })
            {
                TargetType = typeof(Label)
            };

            Log.Debug("[Label] BuildDefaultLabelTemplate binding PART_Border to BackgroundProperty");
            template.BindTemplate("PART_Border", Border.BackgroundProperty, BackgroundProperty);
            Log.Debug("[Label] BuildDefaultLabelTemplate binding PART_Border to BorderBrushProperty");
            template.BindTemplate("PART_Border", Border.BorderBrushProperty, BorderBrushProperty);
            Log.Debug("[Label] BuildDefaultLabelTemplate binding PART_Border to BorderThicknessProperty");
            template.BindTemplate("PART_Border", Border.BorderThicknessProperty, BorderThicknessProperty);
            Log.Debug("[Label] BuildDefaultLabelTemplate binding PART_Border to PaddingProperty");
            template.BindTemplate("PART_Border", Border.PaddingProperty, PaddingProperty);
            Log.Debug("[Label] BuildDefaultLabelTemplate binding PART_ContentPresenter to HorizontalContentAlignmentProperty");
            template.BindTemplate("PART_ContentPresenter", ContentPresenter.HorizontalContentAlignmentProperty, HorizontalContentAlignmentProperty);
            Log.Debug("[Label] BuildDefaultLabelTemplate binding PART_ContentPresenter to VerticalContentAlignmentProperty");
            template.BindTemplate("PART_ContentPresenter", ContentPresenter.VerticalContentAlignmentProperty, VerticalContentAlignmentProperty);

            Log.Debug("[Label] BuildDefaultLabelTemplate completed, returning ControlTemplate");
            return template;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] BuildDefaultLabelTemplate failed");
            throw;
        }
    }

    internal static string ExtractAutomationText(object? value)
    {
        Log.Debug("[Label] ExtractAutomationText entered with value={Value}", value);
        try
        {
            var result = value switch
            {
                null => string.Empty,
                string text => MenuAccessText.StripAccessMarkers(text),
                AccessText accessText => accessText.DisplayText,
                Label label => label.GetAutomationContentText(),
                TextBlock textBlock => textBlock.Text,
                ContentControl contentControl => ExtractAutomationText(contentControl.Content),
                _ => value.ToString() ?? string.Empty
            };

            Log.Debug("[Label] ExtractAutomationText pattern match result={Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Label] ExtractAutomationText failed");
            throw;
        }
    }
}
