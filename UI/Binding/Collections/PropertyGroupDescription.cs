using System;
using System.Reflection;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class PropertyGroupDescription : GroupDescription
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PropertyGroupDescription>();

    public string PropertyName { get; set; } = string.Empty;

    public override object? GroupNameFromItem(object? item)
    {
        Log.Debug("[PropertyGroupDescription] GroupNameFromItem called with item={Item}", item);

        if (item == null)
        {
            Log.Debug("[PropertyGroupDescription] Item is null, returning null early");
            return null;
        }

        if (string.IsNullOrWhiteSpace(PropertyName))
        {
            Log.Debug("[PropertyGroupDescription] PropertyName is null or whitespace, returning item directly");
            return item;
        }

        object? current = item;
        var segments = PropertyName.Split('.', StringSplitOptions.RemoveEmptyEntries);
        Log.Debug("[PropertyGroupDescription] PropertyName={PropertyName} split into {SegmentCount} segments", PropertyName, segments.Length);

        for (var i = 0; i < segments.Length; i++)
        {
            Log.Debug("[PropertyGroupDescription] Processing segment {SegmentIndex}={Segment}", i, segments[i]);

            if (current == null)
            {
                Log.Debug("[PropertyGroupDescription] Current is null at segment {SegmentIndex}, returning null early", i);
                return null;
            }

            var property = current.GetType().GetProperty(
                segments[i],
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);

            if (property == null)
            {
                Log.Debug("[PropertyGroupDescription] Property not found at segment {SegmentIndex}={Segment}, returning null", i, segments[i]);
                return null;
            }

            current = property.GetValue(current);
            Log.Debug("[PropertyGroupDescription] Retrieved property value at segment {SegmentIndex}, current={Current}", i, current);
        }

        Log.Debug("[PropertyGroupDescription] GroupNameFromItem completed, result={Result}", current);
        return current;
    }
}
