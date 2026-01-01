using System;
using System.Numerics;
using OpenTabletDriver.Plugin;
using OpenTabletDriver.Plugin.Attributes;
using OpenTabletDriver.Plugin.Output;
using OpenTabletDriver.Plugin.Tablet;

namespace SimplePrecisionPlugin
{
    internal static class PrecisionState
    {
        public static float Scale = 1f;
        public static void Apply(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return;
            s = s.Trim();
            // Parse number (skipping + or - prefix)
            if (float.TryParse(s.TrimStart('+', '-'), out float v))
            {
                // Logic: If starts with +, Add. If -, Subtract. Otherwise, Set.
                Scale = s.StartsWith("+") ? Scale + v : 
                        s.StartsWith("-") ? Scale - v : v;
                if (Scale < 0.01f) Scale = 0.01f; // Safety clamp
            }
        }
    }

    [PluginName("Precision Binding")]
    public class PrecisionBinding : IStateBinding
    {
        [Property("Press"), DefaultPropertyValue("")] public string P { get; set; } = "";
        [Property("Release"), DefaultPropertyValue("")] public string R { get; set; } = "";

        public void Press(TabletReference t, IDeviceReport r) => PrecisionState.Apply(P);
        public void Release(TabletReference t, IDeviceReport r) => PrecisionState.Apply(R);
    }

    [PluginName("Precision Filter")]
    public class PrecisionFilter : IPositionedPipelineElement<IDeviceReport>
    {
        public event Action<IDeviceReport>? Emit;
        public PipelinePosition Position => PipelinePosition.PostTransform;

        [SliderProperty("Initial Precision", 0.1f, 5f, 1f), DefaultPropertyValue(1f)]
        public float Start { get; set; } = 1f;

        private Vector2 _anchor;
        private float _last = -1f;

        public void Consume(IDeviceReport value)
        {
            if (value is ITabletReport r)
            {
                // First run initialization
                if (_last < 0) PrecisionState.Scale = _last = Start;

                float s = PrecisionState.Scale;
                // If scale changed, reset anchor to current position
                if (Math.Abs(s - _last) > 1e-4f)
                {
                    _anchor = r.Position;
                    _last = s;
                }

                // Apply relative scaling
                r.Position = _anchor + (r.Position - _anchor) * s;
            }
            Emit?.Invoke(value);
        }
    }
}
