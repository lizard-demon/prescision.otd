using System;
using System.Numerics;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Tablet;

namespace SimplePrecisionPlugin
{
    /// <summary>
    /// Shared state management. 
    /// Null = No binding is active (use Filter's BaseScale).
    /// Value = A binding is forcing this specific scale.
    /// </summary>
    internal static class PrecisionState
    {
        internal static float? OverrideScale { get; set; } = null;
    }

    [PluginName("Precision Mode Binding")]
    public class PrecisionBinding : IStateBinding
    {
        public static string[] ValidModes => new[] { "Toggle", "Hold" };

        [Property("Mode"), PropertyValidated(nameof(ValidModes))]
        public string? Mode { set; get; } = "Hold";

        [Property("Target Scale"), DefaultPropertyValue(0.3f)]
        public float TargetScale { get; set; } = 0.3f;

        public void Press(TabletReference tablet, IDeviceReport report)
        {
            if (Mode == "Hold")
            {
                PrecisionState.OverrideScale = TargetScale;
            }
            else if (Mode == "Toggle")
            {
                // If currently set to this scale, turn it off (null). 
                // Otherwise, set it to this scale.
                if (PrecisionState.OverrideScale == TargetScale)
                    PrecisionState.OverrideScale = null;
                else
                    PrecisionState.OverrideScale = TargetScale;
            }
        }

        public void Release(TabletReference tablet, IDeviceReport report)
        {
            if (Mode == "Hold")
            {
                // Only clear if WE are the ones who set it. 
                // Prevents clearing if another binding took over while we were holding.
                if (PrecisionState.OverrideScale == TargetScale)
                    PrecisionState.OverrideScale = null;
            }
        }
    }

    [PluginName("Precision Mode Filter")]
    public class PrecisionFilter : IPositionedPipelineElement<IDeviceReport>
    {
        public event Action<IDeviceReport>? Emit;

        // The "Default" state when no keys are pressed.
        // Set to 1.0 for Standard behavior. 
        // Set to 0.2 (or similar) for "Always Slow" behavior.
        [SliderProperty("Base Scale", 0.0f, 10f, 1f), DefaultPropertyValue(1f)]
        public float BaseScale { get; set; } = 1f;

        public PipelinePosition Position => PipelinePosition.PostTransform;

        private Vector2 _startingPoint;
        private float _lastUsedScale = -1f; 

        public void Consume(IDeviceReport value)
        {
            if (value is ITabletReport report)
            {
                // Determine current effective scale
                float currentScale = PrecisionState.OverrideScale ?? BaseScale;

                // Detect state change to reset the anchor point
                // Float comparison with epsilon is safer, but strictly equality checks work 
                // here because we are comparing the exact same assigned float instances.
                if (currentScale != _lastUsedScale)
                {
                    _startingPoint = report.Position;
                    _lastUsedScale = currentScale;
                }

                // Apply Precision Math
                // Note: If scale is 1.0, this math is technically redundant but harmless.
                // We keep it running to ensure seamless transitions between states.
                var delta = (report.Position - _startingPoint) * currentScale;
                report.Position = _startingPoint + delta;
                
                value = report;
            }

            Emit?.Invoke(value);
        }
    }
}
