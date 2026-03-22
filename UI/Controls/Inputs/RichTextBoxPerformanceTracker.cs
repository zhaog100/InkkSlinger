using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class RichTextBoxPerformanceTracker
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RichTextBoxPerformanceTracker>();

    private const int PerfSampleCap = 256;
    private readonly List<double> _layoutBuildSamplesMs = [];
    private int _layoutCacheHitCount;
    private int _layoutCacheMissCount;
    private int _layoutBuildSampleCount;
    private double _layoutBuildTotalMs;
    private double _layoutBuildMaxMs;
    private int _renderSampleCount;
    private double _renderTotalMs;
    private double _renderLastMs;
    private double _renderMaxMs;
    private int _selectionGeometrySampleCount;
    private double _selectionGeometryTotalMs;
    private double _selectionGeometryLastMs;
    private double _selectionGeometryMaxMs;
    private int _clipboardSerializeSampleCount;
    private double _clipboardSerializeTotalMs;
    private double _clipboardSerializeLastMs;
    private double _clipboardSerializeMaxMs;
    private int _clipboardDeserializeSampleCount;
    private double _clipboardDeserializeTotalMs;
    private double _clipboardDeserializeLastMs;
    private double _clipboardDeserializeMaxMs;
    private int _editSampleCount;
    private double _editTotalMs;
    private double _editLastMs;
    private double _editMaxMs;

    public RichTextBoxPerformanceSnapshot GetSnapshot(DocumentUndoManager undoManager)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] GetSnapshot called with undoManager={UndoManager}", undoManager);

        var snapshot = new RichTextBoxPerformanceSnapshot(
            _layoutCacheHitCount,
            _layoutCacheMissCount,
            _layoutBuildSampleCount,
            Average(_layoutBuildTotalMs, _layoutBuildSampleCount),
            Percentile(_layoutBuildSamplesMs, 0.95),
            Percentile(_layoutBuildSamplesMs, 0.99),
            _layoutBuildMaxMs,
            _renderSampleCount,
            _renderLastMs,
            Average(_renderTotalMs, _renderSampleCount),
            _renderMaxMs,
            _selectionGeometrySampleCount,
            _selectionGeometryLastMs,
            Average(_selectionGeometryTotalMs, _selectionGeometrySampleCount),
            _selectionGeometryMaxMs,
            _clipboardSerializeSampleCount,
            _clipboardSerializeLastMs,
            Average(_clipboardSerializeTotalMs, _clipboardSerializeSampleCount),
            _clipboardSerializeMaxMs,
            _clipboardDeserializeSampleCount,
            _clipboardDeserializeLastMs,
            Average(_clipboardDeserializeTotalMs, _clipboardDeserializeSampleCount),
            _clipboardDeserializeMaxMs,
            _editSampleCount,
            _editLastMs,
            Average(_editTotalMs, _editSampleCount),
            _editMaxMs,
            undoManager.UndoDepth,
            undoManager.RedoDepth,
            undoManager.UndoOperationCount,
            undoManager.RedoOperationCount);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] GetSnapshot completed with layoutCacheHits={LayoutCacheHits}, layoutCacheMisses={LayoutCacheMisses}, renderSamples={RenderSamples}, editSamples={EditSamples}",
            _layoutCacheHitCount, _layoutCacheMissCount, _renderSampleCount, _editSampleCount);

        return snapshot;
    }

    public void Reset()
    {
        Log.Information("[RichTextBoxPerformanceTracker] Reset called");

        _layoutCacheHitCount = 0;
        _layoutCacheMissCount = 0;
        _layoutBuildSampleCount = 0;
        _layoutBuildTotalMs = 0d;
        _layoutBuildMaxMs = 0d;
        _layoutBuildSamplesMs.Clear();
        _renderSampleCount = 0;
        _renderTotalMs = 0d;
        _renderLastMs = 0d;
        _renderMaxMs = 0d;
        _selectionGeometrySampleCount = 0;
        _selectionGeometryTotalMs = 0d;
        _selectionGeometryLastMs = 0d;
        _selectionGeometryMaxMs = 0d;
        _clipboardSerializeSampleCount = 0;
        _clipboardSerializeTotalMs = 0d;
        _clipboardSerializeLastMs = 0d;
        _clipboardSerializeMaxMs = 0d;
        _clipboardDeserializeSampleCount = 0;
        _clipboardDeserializeTotalMs = 0d;
        _clipboardDeserializeLastMs = 0d;
        _clipboardDeserializeMaxMs = 0d;
        _editSampleCount = 0;
        _editTotalMs = 0d;
        _editLastMs = 0d;
        _editMaxMs = 0d;

        Log.Information("[RichTextBoxPerformanceTracker] Reset completed");
    }

    public void RecordLayoutCacheHit()
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordLayoutCacheHit called");
        _layoutCacheHitCount++;
        Log.Debug("[RichTextBoxPerformanceTracker] RecordLayoutCacheHit incremented to {Count}", _layoutCacheHitCount);
    }

    public void RecordLayoutCacheMiss()
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordLayoutCacheMiss called");
        _layoutCacheMissCount++;
        Log.Debug("[RichTextBoxPerformanceTracker] RecordLayoutCacheMiss incremented to {Count}", _layoutCacheMissCount);
    }

    public void RecordLayoutBuild(double elapsedMs)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordLayoutBuild called with elapsedMs={ElapsedMs}", elapsedMs);

        var bounded = Math.Max(0d, elapsedMs);
        if (bounded != elapsedMs)
        {
            Log.Warning("[RichTextBoxPerformanceTracker] RecordLayoutBuild clamped negative elapsedMs={ElapsedMs} to {Bounded}", elapsedMs, bounded);
        }

        _layoutBuildSampleCount++;
        _layoutBuildTotalMs += bounded;
        _layoutBuildMaxMs = Math.Max(_layoutBuildMaxMs, bounded);
        AppendSample(_layoutBuildSamplesMs, bounded);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] RecordLayoutBuild completed: sampleCount={SampleCount}, totalMs={TotalMs}, maxMs={MaxMs}",
            _layoutBuildSampleCount, _layoutBuildTotalMs, _layoutBuildMaxMs);
    }

    public void RecordRender(double elapsedMs)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordRender called with elapsedMs={ElapsedMs}", elapsedMs);

        var bounded = Math.Max(0d, elapsedMs);
        if (bounded != elapsedMs)
        {
            Log.Warning("[RichTextBoxPerformanceTracker] RecordRender clamped negative elapsedMs={ElapsedMs} to {Bounded}", elapsedMs, bounded);
        }

        _renderSampleCount++;
        _renderTotalMs += bounded;
        _renderLastMs = bounded;
        _renderMaxMs = Math.Max(_renderMaxMs, bounded);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] RecordRender completed: sampleCount={SampleCount}, lastMs={LastMs}, maxMs={MaxMs}",
            _renderSampleCount, _renderLastMs, _renderMaxMs);
    }

    public void RecordSelectionGeometry(double elapsedMs)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordSelectionGeometry called with elapsedMs={ElapsedMs}", elapsedMs);

        var bounded = Math.Max(0d, elapsedMs);
        if (bounded != elapsedMs)
        {
            Log.Warning("[RichTextBoxPerformanceTracker] RecordSelectionGeometry clamped negative elapsedMs={ElapsedMs} to {Bounded}", elapsedMs, bounded);
        }

        _selectionGeometrySampleCount++;
        _selectionGeometryTotalMs += bounded;
        _selectionGeometryLastMs = bounded;
        _selectionGeometryMaxMs = Math.Max(_selectionGeometryMaxMs, bounded);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] RecordSelectionGeometry completed: sampleCount={SampleCount}, lastMs={LastMs}, maxMs={MaxMs}",
            _selectionGeometrySampleCount, _selectionGeometryLastMs, _selectionGeometryMaxMs);
    }

    public void RecordClipboardSerialize(double elapsedMs)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordClipboardSerialize called with elapsedMs={ElapsedMs}", elapsedMs);

        var bounded = Math.Max(0d, elapsedMs);
        if (bounded != elapsedMs)
        {
            Log.Warning("[RichTextBoxPerformanceTracker] RecordClipboardSerialize clamped negative elapsedMs={ElapsedMs} to {Bounded}", elapsedMs, bounded);
        }

        _clipboardSerializeSampleCount++;
        _clipboardSerializeTotalMs += bounded;
        _clipboardSerializeLastMs = bounded;
        _clipboardSerializeMaxMs = Math.Max(_clipboardSerializeMaxMs, bounded);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] RecordClipboardSerialize completed: sampleCount={SampleCount}, lastMs={LastMs}, maxMs={MaxMs}",
            _clipboardSerializeSampleCount, _clipboardSerializeLastMs, _clipboardSerializeMaxMs);
    }

    public void RecordClipboardDeserialize(double elapsedMs)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordClipboardDeserialize called with elapsedMs={ElapsedMs}", elapsedMs);

        var bounded = Math.Max(0d, elapsedMs);
        if (bounded != elapsedMs)
        {
            Log.Warning("[RichTextBoxPerformanceTracker] RecordClipboardDeserialize clamped negative elapsedMs={ElapsedMs} to {Bounded}", elapsedMs, bounded);
        }

        _clipboardDeserializeSampleCount++;
        _clipboardDeserializeTotalMs += bounded;
        _clipboardDeserializeLastMs = bounded;
        _clipboardDeserializeMaxMs = Math.Max(_clipboardDeserializeMaxMs, bounded);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] RecordClipboardDeserialize completed: sampleCount={SampleCount}, lastMs={LastMs}, maxMs={MaxMs}",
            _clipboardDeserializeSampleCount, _clipboardDeserializeLastMs, _clipboardDeserializeMaxMs);
    }

    public void RecordEdit(double elapsedMs)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] RecordEdit called with elapsedMs={ElapsedMs}", elapsedMs);

        var bounded = Math.Max(0d, elapsedMs);
        if (bounded != elapsedMs)
        {
            Log.Warning("[RichTextBoxPerformanceTracker] RecordEdit clamped negative elapsedMs={ElapsedMs} to {Bounded}", elapsedMs, bounded);
        }

        _editSampleCount++;
        _editTotalMs += bounded;
        _editLastMs = bounded;
        _editMaxMs = Math.Max(_editMaxMs, bounded);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] RecordEdit completed: sampleCount={SampleCount}, lastMs={LastMs}, maxMs={MaxMs}",
            _editSampleCount, _editLastMs, _editMaxMs);
    }

    private static void AppendSample(List<double> samples, double value)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] AppendSample called with value={Value}, count={Count}", value, samples.Count);

        if (samples.Count >= PerfSampleCap)
        {
            Log.Debug("[RichTextBoxPerformanceTracker] AppendSample capacity reached {Cap}, removing oldest sample", PerfSampleCap);
            samples.RemoveAt(0);
        }

        samples.Add(value);

        Log.Debug("[RichTextBoxPerformanceTracker] AppendSample completed, new count={Count}", samples.Count);
    }

    private static double Average(double total, int count)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] Average called with total={Total}, count={Count}", total, count);

        if (count <= 0)
        {
            Log.Debug("[RichTextBoxPerformanceTracker] Average returning 0 due to count <= 0");
            return 0d;
        }

        var result = total / count;
        Log.Debug("[RichTextBoxPerformanceTracker] Average returning {Result}", result);
        return result;
    }

    private static double Percentile(List<double> samples, double percentile)
    {
        Log.Debug("[RichTextBoxPerformanceTracker] Percentile called with percentile={Percentile}, count={Count}", percentile, samples.Count);

        if (samples.Count == 0)
        {
            Log.Debug("[RichTextBoxPerformanceTracker] Percentile returning 0 due to empty samples");
            return 0d;
        }

        var ordered = samples.ToArray();
        Array.Sort(ordered);
        var rawIndex = (ordered.Length - 1) * percentile;
        var lower = (int)Math.Floor(rawIndex);
        var upper = (int)Math.Ceiling(rawIndex);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] Percentile rawIndex={RawIndex}, lower={Lower}, upper={Upper}",
            rawIndex, lower, upper);

        if (lower == upper)
        {
            var result = ordered[lower];
            Log.Debug("[RichTextBoxPerformanceTracker] Percentile returning {Result} (lower == upper)", result);
            return result;
        }

        var fraction = rawIndex - lower;
        var result2 = ordered[lower] + ((ordered[upper] - ordered[lower]) * fraction);

        Log.Debug(
            "[RichTextBoxPerformanceTracker] Percentile returning {Result} (fraction={Fraction}, ordered[{Lower}]={LowerValue}, ordered[{Upper}]={UpperValue})",
            result2, fraction, lower, ordered[lower], upper, ordered[upper]);

        return result2;
    }
}
