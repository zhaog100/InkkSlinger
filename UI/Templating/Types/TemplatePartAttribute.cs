using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = true)]
public sealed class TemplatePartAttribute : Attribute
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TemplatePartAttribute>();

    public TemplatePartAttribute(string name, Type type)
    {
        Log.Debug("[TemplatePartAttribute] Constructor entered with name={Name}, type={Type}", name, type);

        Name = name;
        Type = type;

        Log.Debug("[TemplatePartAttribute] Constructor completed, Name={Name}, Type={TypeName}", Name, Type?.Name);
    }

    public string Name { get; }

    public Type Type { get; }
}
