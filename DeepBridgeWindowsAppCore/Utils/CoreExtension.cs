using System;

namespace DeepBridgeWindowsApp.Utils
{
    public static class CoreExtension
    {
        public static float Clamp(float value, float min, float max)
        {
            if (min > max)
            {
                throw new ArgumentException($"min ({min}) cannot be greater than max ({max}).");
            }

            return Math.Max(min, Math.Min(max, value));
        }

        public static double Clamp(double value, double min, double max)
        {
            if (min > max)
            {
                throw new ArgumentException($"min ({min}) cannot be greater than max ({max}).");
            }

            return Math.Max(min, Math.Min(max, value));
        }
    }
}
