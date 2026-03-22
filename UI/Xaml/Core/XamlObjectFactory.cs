using System;
using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Reflection;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class XamlObjectFactory
{
    private static readonly ConcurrentDictionary<Type, Func<object?>> Activators = new();
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(XamlObjectFactory));

    public static object? CreateInstance(Type type)
    {
        Log.Debug("[XamlObjectFactory] CreateInstance entering with type={TypeFullName}", type.FullName);

        if (type == null)
        {
            Log.Warning("[XamlObjectFactory] CreateInstance received null type, returning null");
            return null;
        }

        try
        {
            var result = Activators.GetOrAdd(type, CreateActivator)();
            Log.Debug("[XamlObjectFactory] CreateInstance exiting for type={TypeFullName}, result={ResultIsNull}",
                type.FullName, result == null ? "null" : "non-null");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[XamlObjectFactory] CreateInstance failed for type={TypeFullName}", type.FullName);
            throw;
        }
    }

    private static Func<object?> CreateActivator(Type type)
    {
        Log.Debug("[XamlObjectFactory] CreateActivator creating activator for type={TypeFullName}", type.FullName);

        var defaultConstructor = type.GetConstructor(Type.EmptyTypes);
        if (defaultConstructor != null)
        {
            Log.Information("[XamlObjectFactory] CreateActivator found default constructor for type={TypeFullName}, using Expression-based activator", type.FullName);

            var newExpression = Expression.New(defaultConstructor);
            var convertExpression = Expression.Convert(newExpression, typeof(object));
            var lambda = Expression.Lambda<Func<object?>>(convertExpression).Compile();

            Log.Debug("[XamlObjectFactory] CreateActivator Expression-based activator compiled successfully for type={TypeFullName}", type.FullName);
            return lambda;
        }

        Log.Debug("[XamlObjectFactory] CreateActivator no default constructor found for type={TypeFullName}, searching for constructor with optional parameters", type.FullName);

        var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
        Log.Debug("[XamlObjectFactory] CreateActivator found {ConstructorCount} public instance constructors for type={TypeFullName}",
            constructors.Length, type.FullName);

        foreach (var constructor in constructors)
        {
            var parameters = constructor.GetParameters();
            Log.Debug("[XamlObjectFactory] CreateActivator evaluating constructor with {ParameterCount} parameters for type={TypeFullName}",
                parameters.Length, type.FullName);

            var allOptional = true;
            var arguments = new object?[parameters.Length];
            for (var i = 0; i < parameters.Length; i++)
            {
                if (!parameters[i].IsOptional)
                {
                    Log.Debug("[XamlObjectFactory] CreateActivator parameter {ParameterIndex}={ParameterName} is required for type={TypeFullName}, skipping constructor",
                        i, parameters[i].Name, type.FullName);
                    allOptional = false;
                    break;
                }

                arguments[i] = Type.Missing;
                Log.Debug("[XamlObjectFactory] CreateActivator parameter {ParameterIndex}={ParameterName} is optional, using Type.Missing for type={TypeFullName}",
                    i, parameters[i].Name, type.FullName);
            }

            if (!allOptional)
            {
                Log.Debug("[XamlObjectFactory] CreateActivator constructor does not have all optional parameters for type={TypeFullName}, continuing to next constructor", type.FullName);
                continue;
            }

            Log.Information("[XamlObjectFactory] CreateActivator found suitable constructor with all optional parameters for type={TypeFullName}, creating Reflection-based activator", type.FullName);

            var reflector = () =>
            {
                try
                {
                    return constructor.Invoke(arguments);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[XamlObjectFactory] CreateActivator Reflection-based invocation failed for type={TypeFullName}", type.FullName);
                    throw;
                }
            };
            return reflector;
        }

        Log.Warning("[XamlObjectFactory] CreateActivator no suitable constructor found for type={TypeFullName}, returning null activator", type.FullName);
        return static () =>
        {
            Log.Debug("[XamlObjectFactory] Null activator invoked for type (no suitable constructor was found)");
            return null;
        };
    }
}
