using System;
using System.Collections;
using UnityEngine;

namespace Redliner.Core
{
    /// <summary>
    /// Standard easing curves and unscaled-safe coroutine tween helper.
    /// </summary>
    public static class Ease
    {
        public static float OutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        public static float OutBack(float t)
        {
            t = Mathf.Clamp01(t);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float m = t - 1f;
            return 1f + c3 * m * m * m + c1 * m * m;
        }

        public static float InOutSine(float t)
        {
            t = Mathf.Clamp01(t);
            return -0.5f * (Mathf.Cos(Mathf.PI * t) - 1f);
        }

        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
        {
            if (duration <= 0.0001f)
            {
                apply?.Invoke(1f);
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
                elapsed += dt;
                float u = Mathf.Clamp01(elapsed / duration);
                apply?.Invoke(ease(u));
                yield return null;
            }

            apply?.Invoke(1f);
        }
    }
}
