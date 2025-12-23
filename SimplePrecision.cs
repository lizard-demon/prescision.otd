using System;
using System.Numerics;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Tablet;

namespace SimplePrecisionPlugin
{
    /// <summary>
    /// Holds the global sensitivity multiplier. 
    /// Accessed by Bindings (to write) and the Filter (to read).
    /// </summary>
    internal static class PrecisionState
    {
        // Default to 1f to ensure safety if filter hasn't initialized yet.
        public static float CurrentScale { get; set; } = 1f;

        /// <summary>
        /// Parses the input string and updates the CurrentScale.
        /// Supported formats: "0.5" (Absolute), "+0.1" (Relative Add), "-0.2" (Relative Sub).
        /// </summary>
        public static void Apply(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return;

            input = input.Trim();
            
            // Check for relative operations
            bool isRelativeAdd = input.StartsWith("+");
            bool isRelativeSub = input.StartsWith("-");

            // Strip operators for parsing
            string cleanInput = input.TrimStart('+', '-');

            if (float.TryParse(cleanInput, out float value))
            {
                if (isRelativeAdd)
                    CurrentScale += value;
                else if (isRelativeSub)
                    CurrentScale -= value;
                else
                    CurrentScale = value; // Absolute assignment

                // Safety clamp to prevent negative or zero scale (causes math errors/inversion)
                if (CurrentScale < 0.01f) CurrentScale = 0.01f;
            }
        }
    }

    [PluginName("Precision Math Binding")]
    public class PrecisionBinding : IStateBinding
    {
        [Property("On Press"), DefaultPropertyValue("0.5")]
        public string OnPress { get; set; } = "0.5";

        [Property("On Release"), DefaultPropertyValue("")]
        public string OnRelease { get; set; } = "";

        public void Press(TabletReference tablet, IDeviceReport report)
        {
            PrecisionState.Apply(OnPress);
        }

        public void Release(TabletReference tablet, IDeviceReport report)
        {
            PrecisionState.Apply(OnRelease);
        }
    }

    [PluginName("Precision Math Filter")]
    public class PrecisionFilter : IPositionedPipelineElement<IDeviceReport>
    {
        public event Action<IDeviceReport>? Emit;

        [SliderProperty("Start Sensitivity", 0.1f, 5f, 1f), DefaultPropertyValue(1f)]
        public float StartSensitivity { get; set; } = 1f;

        public PipelinePosition Position => PipelinePosition.PostTransform;

        private Vector2 _anchorPoint;
        private float _lastKnownScale = -1f;
        private bool _initialized = false;

        public void Consume(IDeviceReport value)
        {
            // One-time initialization to sync Global State with UI Slider
            if (!_initialized)
            {
                PrecisionState.CurrentScale = StartSensitivity;
                _initialized = true;
            }

            if (value is ITabletReport report)
            {
                float currentScale = PrecisionState.CurrentScale;

                // If the global scale changed (via a binding), we must reset the 
                // anchor point to prevent the cursor from teleporting.
                if (Math.Abs(currentScale - _lastKnownScale) > 0.0001f)
                {
                    _anchorPoint = report.Position;
                    _lastKnownScale = currentScale;
                }

                // Apply relative scaling from the anchor point
                Vector2 delta = (report.Position - _anchorPoint) * currentScale;
                report.Position = _anchorPoint + delta;

                value = report;
            }

            Emit?.Invoke(value);
        }
    }
}
