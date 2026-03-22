using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class TextClipboard
{
    private const uint ClipboardFormatText = 1;
    private const uint ClipboardFormatUnicodeText = 13;

    private static string _text = string.Empty;
    private static readonly Dictionary<string, object?> DataByFormat = new(StringComparer.Ordinal);
    private static long _lastExternalSyncTicks;
    private static readonly long ExternalSyncIntervalTicks = Stopwatch.Frequency / 5;
    private static long _syncCallCount;
    private static long _syncThrottleSkipCount;
    private static long _syncExternalReadCount;
    private static double _syncExternalReadMsTotal;
    private static double _lastSyncMs;
    private static string _lastSyncSource = "None";
    private static bool _lastSyncChanged;
    private static bool _lastSyncThrottled;

    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TextClipboard));

    public static System.Func<string?>? GetTextOverride { get; set; }

    public static System.Action<string>? SetTextOverride { get; set; }

    public static bool TryGetText(out string text)
    {
        Log.Debug("[TextClipboard] TryGetText entry");
        SyncFromExternalClipboard();
        text = _text;
        var result = text.Length > 0;
        Log.Debug("[TextClipboard] TryGetText exit, textLength={TextLength}, hasText={HasText}", text.Length, result);
        return result;
    }

    public static void SetText(string text)
    {
        Log.Debug("[TextClipboard] SetText entry, text={TextLength} chars", text?.Length ?? 0);
        text ??= string.Empty;
        Log.Debug("[TextClipboard] SetText null-coalesced text to empty string");
        _text = text;
        Log.Debug("[TextClipboard] SetText assigned _text={TextLength} chars", _text.Length);
        DataByFormat.Clear();
        Log.Debug("[TextClipboard] SetText cleared DataByFormat");

        if (SetTextOverride != null)
        {
            Log.Debug("[TextClipboard] SetText using SetTextOverride, text={TextLength} chars", text.Length);
            SetTextOverride(text);
        }
        else
        {
            Log.Debug("[TextClipboard] SetText calling TryWriteSystemClipboardText, text={TextLength} chars", text.Length);
            TryWriteSystemClipboardText(text);
        }
    }

    public static void SetData(string format, object? value)
    {
        Log.Debug("[TextClipboard] SetData entry, format={Format}", format);
        if (string.IsNullOrWhiteSpace(format))
        {
            Log.Warning("[TextClipboard] SetData ArgumentException: format is required, format={Format}", format);
            throw new ArgumentException("Clipboard format is required.", nameof(format));
        }

        DataByFormat[format] = value;
        Log.Debug("[TextClipboard] SetData added value for format={Format}", format);
    }

    public static bool TryGetData<T>(string format, out T? value)
    {
        Log.Debug("[TextClipboard] TryGetData entry, format={Format}, typeof(T)={TypeName}", format, typeof(T).Name);
        value = default;
        SyncFromExternalClipboard();
        if (string.IsNullOrWhiteSpace(format) || !DataByFormat.TryGetValue(format, out var boxed))
        {
            Log.Debug("[TextClipboard] TryGetData early return: format is null/empty or format not found, format={Format}", format);
            return false;
        }

        if (boxed is T typed)
        {
            value = typed;
            Log.Debug("[TextClipboard] TryGetData success, format={Format}, typeof(T)={TypeName}", format, typeof(T).Name);
            return true;
        }

        Log.Debug("[TextClipboard] TryGetData early return: boxed value is not of type T, format={Format}, typeof(T)={TypeName}", format, typeof(T).Name);
        return false;
    }

    public static void ResetForTests()
    {
        Log.Debug("[TextClipboard] ResetForTests entry");
        _text = string.Empty;
        Log.Debug("[TextClipboard] ResetForTests reset _text to empty");
        DataByFormat.Clear();
        Log.Debug("[TextClipboard] ResetForTests cleared DataByFormat");
        GetTextOverride = null;
        Log.Debug("[TextClipboard] ResetForTests set GetTextOverride to null");
        SetTextOverride = null;
        Log.Debug("[TextClipboard] ResetForTests set SetTextOverride to null");
        _lastExternalSyncTicks = 0;
        _syncCallCount = 0;
        _syncThrottleSkipCount = 0;
        _syncExternalReadCount = 0;
        _syncExternalReadMsTotal = 0d;
        _lastSyncMs = 0d;
        _lastSyncSource = "None";
        _lastSyncChanged = false;
        _lastSyncThrottled = false;
        Log.Debug("[TextClipboard] ResetForTests reset all sync counters and state");
    }

    public static TextClipboardSnapshot GetSnapshot()
    {
        Log.Debug("[TextClipboard] GetSnapshot entry");
        var snapshot = new TextClipboardSnapshot(
            _syncCallCount,
            _syncThrottleSkipCount,
            _syncExternalReadCount,
            _syncExternalReadMsTotal,
            _lastSyncMs,
            _lastSyncSource,
            _lastSyncChanged,
            _lastSyncThrottled);
        Log.Debug("[TextClipboard] GetSnapshot exit, syncCallCount={SyncCallCount}, lastSyncSource={LastSyncSource}",
            snapshot.SyncCallCount, snapshot.LastSyncSource);
        return snapshot;
    }

    public static TextClipboardReadSnapshot CaptureSnapshot()
    {
        Log.Debug("[TextClipboard] CaptureSnapshot entry");
        SyncFromExternalClipboard();
        var snapshot = new TextClipboardReadSnapshot(_text, new Dictionary<string, object?>(DataByFormat, StringComparer.Ordinal));
        Log.Debug("[TextClipboard] CaptureSnapshot exit, textLength={TextLength}, dataFormatsCount={DataFormatsCount}",
            snapshot.Text.Length, snapshot.DataByFormat.Count);
        return snapshot;
    }

    public static bool HasPastePayloadFast()
    {
        Log.Debug("[TextClipboard] HasPastePayloadFast entry");
        if (_text.Length > 0 || DataByFormat.Count > 0)
        {
            Log.Debug("[TextClipboard] HasPastePayloadFast early return true: internal state has content, textLength={TextLength}, dataCount={DataCount}",
                _text.Length, DataByFormat.Count);
            return true;
        }

        if (GetTextOverride != null)
        {
            var overrideResult = !string.IsNullOrEmpty(GetTextOverride());
            Log.Debug("[TextClipboard] HasPastePayloadFast override check, result={Result}", overrideResult);
            return overrideResult;
        }

        if (!OperatingSystem.IsWindows() || IsTestHostProcess())
        {
            Log.Debug("[TextClipboard] HasPastePayloadFast early return false: not Windows or is test host");
            return false;
        }

        var unicodeAvailable = IsClipboardFormatAvailable(ClipboardFormatUnicodeText);
        var textAvailable = IsClipboardFormatAvailable(ClipboardFormatText);
        var result = unicodeAvailable || textAvailable;
        Log.Debug("[TextClipboard] HasPastePayloadFast exit, unicodeAvailable={UnicodeAvailable}, textAvailable={TextAvailable}, result={Result}",
            unicodeAvailable, textAvailable, result);
        return result;
    }

    private static void SyncFromExternalClipboard()
    {
        Log.Debug("[TextClipboard] SyncFromExternalClipboard entry");
        _syncCallCount++;
        _lastSyncChanged = false;
        _lastSyncThrottled = false;
        var now = Stopwatch.GetTimestamp();
        Log.Debug("[TextClipboard] SyncFromExternalClipboard ticks check, now={Now}, lastSync={LastSync}, interval={Interval}",
            now, _lastExternalSyncTicks, ExternalSyncIntervalTicks);

        if (now - _lastExternalSyncTicks < ExternalSyncIntervalTicks)
        {
            _syncThrottleSkipCount++;
            _lastSyncThrottled = true;
            _lastSyncSource = "ThrottleSkip";
            _lastSyncMs = 0d;
            Log.Information("[TextClipboard] SyncFromExternalClipboard throttled, skip count={SkipCount}", _syncThrottleSkipCount);
            return;
        }

        _lastExternalSyncTicks = now;
        Log.Debug("[TextClipboard] SyncFromExternalClipboard reading external clipboard");

        if (!TryReadExternalClipboardText(out var externalText, out var source, out var elapsedMs))
        {
            _lastSyncSource = source;
            _lastSyncMs = elapsedMs;
            Log.Debug("[TextClipboard] SyncFromExternalClipboard no external text, source={Source}, elapsedMs={ElapsedMs}", source, elapsedMs);
            return;
        }

        _syncExternalReadCount++;
        _syncExternalReadMsTotal += elapsedMs;
        _lastSyncSource = source;
        _lastSyncMs = elapsedMs;
        externalText ??= string.Empty;
        Log.Debug("[TextClipboard] SyncFromExternalClipboard read external text, textLength={TextLength}, source={Source}, elapsedMs={ElapsedMs}",
            externalText.Length, source, elapsedMs);

        if (string.Equals(_text, externalText, StringComparison.Ordinal))
        {
            Log.Debug("[TextClipboard] SyncFromExternalClipboard text unchanged, early return");
            return;
        }

        _text = externalText;
        DataByFormat.Clear();
        _lastSyncChanged = true;
        Log.Information("[TextClipboard] SyncFromExternalClipboard text changed, updated internal state, textLength={TextLength}", _text.Length);
    }

    private static bool TryReadExternalClipboardText(out string? text, out string source, out double elapsedMs)
    {
        Log.Debug("[TextClipboard] TryReadExternalClipboardText entry");
        var readStart = Stopwatch.GetTimestamp();
        text = null;
        source = "None";
        elapsedMs = 0d;

        if (GetTextOverride != null)
        {
            text = GetTextOverride();
            source = "Override";
            elapsedMs = Stopwatch.GetElapsedTime(readStart).TotalMilliseconds;
            Log.Debug("[TextClipboard] TryReadExternalClipboardText using GetTextOverride, textLength={TextLength}, elapsedMs={ElapsedMs}",
                text?.Length ?? 0, elapsedMs);
            return true;
        }

        if (!OperatingSystem.IsWindows() || IsTestHostProcess())
        {
            source = "Unsupported";
            elapsedMs = Stopwatch.GetElapsedTime(readStart).TotalMilliseconds;
            Log.Debug("[TextClipboard] TryReadExternalClipboardText unsupported platform or test host, elapsedMs={ElapsedMs}", elapsedMs);
            return false;
        }

        if (TryReadSystemClipboardTextFast(out text))
        {
            source = "SystemNative";
            elapsedMs = Stopwatch.GetElapsedTime(readStart).TotalMilliseconds;
            Log.Debug("[TextClipboard] TryReadExternalClipboardText via SystemNative, textLength={TextLength}, elapsedMs={ElapsedMs}",
                text?.Length ?? 0, elapsedMs);
            return true;
        }

        source = "SystemPowerShellFallback";
        Log.Debug("[TextClipboard] TryReadExternalClipboardText falling back to PowerShell");
        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "powershell",
                    Arguments = "-NoProfile -NonInteractive -Command \"try { $v = Get-Clipboard -Raw -TextFormatType Text -ErrorAction Stop; if ($null -ne $v) { [Console]::Write($v) } } catch { }\"",
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            if (!process.Start())
            {
                source = "SystemStartFailed";
                elapsedMs = Stopwatch.GetElapsedTime(readStart).TotalMilliseconds;
                Log.Warning("[TextClipboard] TryReadExternalClipboardText process start failed, elapsedMs={ElapsedMs}", elapsedMs);
                return false;
            }

            text = process.StandardOutput.ReadToEnd();
            process.WaitForExit(1500);
            source = "SystemPowerShell";
            elapsedMs = Stopwatch.GetElapsedTime(readStart).TotalMilliseconds;
            var exitSuccess = process.ExitCode == 0;
            Log.Debug("[TextClipboard] TryReadExternalClipboardText PowerShell exit, exitCode={ExitCode}, textLength={TextLength}, elapsedMs={ElapsedMs}",
                process.ExitCode, text?.Length ?? 0, elapsedMs);
            return exitSuccess;
        }
        catch (Exception ex)
        {
            source = "SystemPowerShellException";
            elapsedMs = Stopwatch.GetElapsedTime(readStart).TotalMilliseconds;
            Log.Error(ex, "[TextClipboard] TryReadExternalClipboardText PowerShell exception, elapsedMs={ElapsedMs}", elapsedMs);
            return false;
        }
    }

    private static bool TryReadSystemClipboardTextFast(out string? text)
    {
        Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast entry");
        text = null;
        if (!IsClipboardFormatAvailable(ClipboardFormatUnicodeText))
        {
            Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast early return: Unicode format not available");
            return false;
        }

        // Clipboard can be temporarily locked by another process; retry briefly.
        var opened = false;
        Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast attempting to open clipboard, maxAttempts=4");
        for (var attempt = 0; attempt < 4; attempt++)
        {
            Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast open attempt {Attempt}", attempt);
            if (OpenClipboard(IntPtr.Zero))
            {
                opened = true;
                Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast opened clipboard on attempt {Attempt}", attempt);
                break;
            }

            System.Threading.Thread.Sleep(2);
        }

        if (!opened)
        {
            Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast early return: could not open clipboard");
            return false;
        }

        try
        {
            var handle = GetClipboardData(ClipboardFormatUnicodeText);
            Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast got clipboard data handle={Handle}", handle);
            if (handle == IntPtr.Zero)
            {
                Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast early return: handle is zero");
                return false;
            }

            var ptr = GlobalLock(handle);
            Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast locked global memory, ptr={Ptr}", ptr);
            if (ptr == IntPtr.Zero)
            {
                Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast early return: pointer is zero");
                return false;
            }

            try
            {
                text = Marshal.PtrToStringUni(ptr);
                Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast marshalled string, textLength={TextLength}", text?.Length ?? 0);
                return true;
            }
            finally
            {
                GlobalUnlock(handle);
                Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast unlocked global memory");
            }
        }
        finally
        {
            CloseClipboard();
            Log.Debug("[TextClipboard] TryReadSystemClipboardTextFast closed clipboard");
        }
    }

    private static void TryWriteSystemClipboardText(string text)
    {
        Log.Debug("[TextClipboard] TryWriteSystemClipboardText entry, textLength={TextLength}", text.Length);
        if (!OperatingSystem.IsWindows() || IsTestHostProcess())
        {
            Log.Debug("[TextClipboard] TryWriteSystemClipboardText early return: not Windows or is test host");
            return;
        }

        try
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "clip.exe",
                    RedirectStandardInput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            if (!process.Start())
            {
                Log.Warning("[TextClipboard] TryWriteSystemClipboardText process start failed");
                return;
            }

            process.StandardInput.Write(text);
            process.StandardInput.Close();
            process.WaitForExit(1500);
            Log.Debug("[TextClipboard] TryWriteSystemClipboardText wrote to clipboard, exitCode={ExitCode}", process.ExitCode);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[TextClipboard] TryWriteSystemClipboardText best-effort clipboard write failed");
            // Best effort only; app-local clipboard still works.
        }
    }

    private static bool IsTestHostProcess()
    {
        Log.Debug("[TextClipboard] IsTestHostProcess entry");
        try
        {
            var name = Process.GetCurrentProcess().ProcessName;
            var result = name.Contains("testhost", StringComparison.OrdinalIgnoreCase);
            Log.Debug("[TextClipboard] IsTestHostProcess exit, processName={ProcessName}, isTestHost={IsTestHost}", name, result);
            return result;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[TextClipboard] IsTestHostProcess exception, returning false");
            return false;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);
}

public readonly record struct TextClipboardSnapshot(
    long SyncCallCount,
    long SyncThrottleSkipCount,
    long SyncExternalReadCount,
    double SyncExternalReadMsTotal,
    double LastSyncMs,
    string LastSyncSource,
    bool LastSyncChanged,
    bool LastSyncThrottled);

public readonly record struct TextClipboardReadSnapshot(
    string Text,
    IReadOnlyDictionary<string, object?> DataByFormat)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TextClipboardReadSnapshot));

    public bool TryGetText(out string text)
    {
        Log.Debug("[TextClipboardReadSnapshot] TryGetText entry");
        text = Text ?? string.Empty;
        var result = text.Length > 0;
        Log.Debug("[TextClipboardReadSnapshot] TryGetText exit, textLength={TextLength}, hasText={HasText}", text.Length, result);
        return result;
    }

    public bool TryGetData<T>(string format, out T? value)
    {
        Log.Debug("[TextClipboardReadSnapshot] TryGetData entry, format={Format}, typeof(T)={TypeName}", format, typeof(T).Name);
        value = default;
        if (string.IsNullOrWhiteSpace(format) || !DataByFormat.TryGetValue(format, out var boxed))
        {
            Log.Debug("[TextClipboardReadSnapshot] TryGetData early return: format is null/empty or not found, format={Format}", format);
            return false;
        }

        if (boxed is T typed)
        {
            value = typed;
            Log.Debug("[TextClipboardReadSnapshot] TryGetData success, format={Format}, typeof(T)={TypeName}", format, typeof(T).Name);
            return true;
        }

        Log.Debug("[TextClipboardReadSnapshot] TryGetData early return: boxed value is not of type T, format={Format}, typeof(T)={TypeName}",
            format, typeof(T).Name);
        return false;
    }
}
