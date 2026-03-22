using InkkSlinger.Logging;

namespace InkkSlinger;

// NOTE: C# interfaces cannot contain static fields or executable method bodies.
// Instrumentation (entry/exit/decision logging) must be performed in concrete
// implementing types. The method signature below is declared here; see
// implementing classes for logged invocations of TryConsumeRenderDirtyBoundsHint.
internal interface IRenderDirtyBoundsHintProvider
{
    bool TryConsumeRenderDirtyBoundsHint(out LayoutRect bounds);
}
