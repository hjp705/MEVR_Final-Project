using UnityEngine;

namespace BirdPose
{
    /// <summary>
    /// One Euro filter: strong smoothing when the signal is still (kills jitter),
    /// little smoothing when it moves fast (keeps latency low).
    /// </summary>
    public sealed class OneEuroFilter
    {
        readonly float minCutoff, beta, dCutoff;
        bool has;
        float prevRaw, xHat, dxHat;

        public OneEuroFilter(float minCutoff = 1.6f, float beta = 8f, float dCutoff = 1f)
        {
            this.minCutoff = minCutoff;
            this.beta = beta;
            this.dCutoff = dCutoff;
        }

        static float Alpha(float cutoff, float dt)
        {
            float tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }

        public float Filter(float value, float dt)
        {
            dt = Mathf.Max(dt, 1e-4f);
            if (!has)
            {
                has = true;
                prevRaw = value;
                xHat = value;
                dxHat = 0f;
                return value;
            }

            float dx = (value - prevRaw) / dt;
            prevRaw = value;
            float aD = Alpha(dCutoff, dt);
            dxHat = aD * dx + (1f - aD) * dxHat;

            float cutoff = minCutoff + beta * Mathf.Abs(dxHat);
            float a = Alpha(cutoff, dt);
            xHat = a * value + (1f - a) * xHat;
            return xHat;
        }

        public void Reset()
        {
            has = false;
        }
    }
}
