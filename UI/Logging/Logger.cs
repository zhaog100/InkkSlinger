using System;
using System.Collections.Concurrent;
using System.IO;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace InkkSlinger.Logging;

public enum LogMode
{
    Console,
    File,
    ConsoleAndFile
}

public static class Logger
{
    private static readonly LogEventLevel DisabledLevel = (LogEventLevel)int.MaxValue;
    private static Serilog.ILogger? _logger;
    private static readonly ConcurrentDictionary<Type, byte> _registeredTypes = new();
    private static readonly ConcurrentDictionary<Type, LoggingLevelSwitch> _typeSwitches = new();
    private static readonly ConcurrentDictionary<Type, Serilog.ILogger> _typeLoggers = new();
    private static LogEventLevel _minimumLevel = LogEventLevel.Debug;

    public static LogMode Mode { get; private set; } = LogMode.Console;

    public static void Initialize(LogMode mode, string? filePath = null)
    {
        CloseAndFlush();
        Mode = mode;
        filePath ??= Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs", "inkslinger-.log");

        var loggerConfig = new Serilog.LoggerConfiguration()
            .MinimumLevel.Verbose();

        switch (mode)
        {
            case LogMode.Console:
                loggerConfig.WriteTo.Console();
                break;
            case LogMode.File:
                loggerConfig.WriteTo.File(
                    filePath,
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}");
                break;
            case LogMode.ConsoleAndFile:
                loggerConfig.WriteTo.Console();
                loggerConfig.WriteTo.File(
                    filePath,
                    rollingInterval: RollingInterval.Day,
                    outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}");
                break;
        }

        _logger = loggerConfig.CreateLogger();
        Serilog.Log.Logger = _logger;
    }

    public static void Register<T>()
    {
        Register(typeof(T));
    }

    public static void Register(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        _registeredTypes[type] = 0;
        GetOrCreateTypeSwitch(type).MinimumLevel = _minimumLevel;
        _typeLoggers.GetOrAdd(type, CreateTypeLogger);
    }

    public static void Unregister<T>()
    {
        Unregister(typeof(T));
    }

    public static void Unregister(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        _registeredTypes.TryRemove(type, out _);
        GetOrCreateTypeSwitch(type).MinimumLevel = DisabledLevel;
    }

    public static bool IsRegistered<T>()
    {
        return IsRegistered(typeof(T));
    }

    public static bool IsRegistered(Type type)
    {
        return _registeredTypes.ContainsKey(type);
    }

    public static void ClearRegistered()
    {
        _registeredTypes.Clear();
        foreach (var levelSwitch in _typeSwitches.Values)
        {
            levelSwitch.MinimumLevel = DisabledLevel;
        }
    }

    public static int RegisteredCount => _registeredTypes.Count;

    public static Serilog.ILogger GetFor<T>()
    {
        return GetFor(typeof(T));
    }

    public static Serilog.ILogger GetFor(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return _typeLoggers.GetOrAdd(type, CreateTypeLogger);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Verbose(string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Verbose, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Debug(string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Debug, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Information(string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Information, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Warning(string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Warning, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Error, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Error(Exception exception, string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Error, exception, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Fatal(string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Fatal, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Fatal(Exception exception, string messageTemplate, params object?[] propertyValues)
        => LogEvent(LogEventLevel.Fatal, exception, messageTemplate, propertyValues);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LogEvent(LogEventLevel level, string messageTemplate, params object?[] propertyValues)
    {
        if (_logger == null || _minimumLevel > level)
        {
            return;
        }

        ResolveLoggerForCaller().Write(level, messageTemplate, propertyValues);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void LogEvent(LogEventLevel level, Exception exception, string messageTemplate, params object?[] propertyValues)
    {
        if (_logger == null || _minimumLevel > level)
        {
            return;
        }

        ResolveLoggerForCaller().Write(level, exception, messageTemplate, propertyValues);
    }

    private static LoggingLevelSwitch GetOrCreateTypeSwitch(Type type)
    {
        return _typeSwitches.GetOrAdd(type, static _ => new LoggingLevelSwitch(DisabledLevel));
    }

    private static Serilog.ILogger CreateTypeLogger(Type type)
    {
        var levelSwitch = GetOrCreateTypeSwitch(type);
        var sourceContext = type.FullName ?? type.Name;

        return new LoggerConfiguration()
            .MinimumLevel.ControlledBy(levelSwitch)
            .Enrich.WithProperty("SourceContext", sourceContext)
            .WriteTo.Sink(new RootDelegatingSink())
            .CreateLogger();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Serilog.ILogger ResolveLoggerForCaller()
    {
        var stackTrace = new StackTrace();
        for (var i = 1; i < stackTrace.FrameCount; i++)
        {
            var declaringType = stackTrace.GetFrame(i)?.GetMethod()?.DeclaringType;
            if (declaringType == null || declaringType == typeof(Logger))
            {
                continue;
            }

            return GetFor(declaringType);
        }

        return _logger ?? Log.Logger;
    }

    public static void CloseAndFlush()
    {
        Serilog.Log.CloseAndFlush();
        _logger = null;
    }

    private sealed class RootDelegatingSink : ILogEventSink
    {
        public void Emit(LogEvent logEvent)
        {
            _logger?.Write(logEvent);
        }
    }
}
