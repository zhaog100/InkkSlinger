using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class GroupDescription
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GroupDescription>();

    public abstract object? GroupNameFromItem(object? item);
}
