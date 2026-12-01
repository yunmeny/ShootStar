using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    [CreateAssetMenu(menuName = "ShootStar/Encounters/Speed Profile")]
    public sealed class EncounterSpeedProfile : ScriptableObject
    {
        [Tooltip("横轴为 0–1 时间进度，纵轴为非负相对速度；积分归一化后驱动轨迹，总用时不变。零值区间可停顿，整条曲线不可全零。")]
        public AnimationCurve speedCurve = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        const int Steps = 256;

        public IEnumerable<string> Validate()
        {
            if (speedCurve == null || speedCurve.length < 2) { yield return "速度曲线至少需要两个关键帧。"; yield break; }
            var keys = speedCurve.keys;
            if (keys[0].time != 0f || keys[keys.Length - 1].time != 1f)
                yield return "速度曲线首尾时间必须为 0 和 1。";
            foreach (var key in keys)
                if (!Finite(key.time) || !Finite(key.value) || key.value < 0f || float.IsNaN(key.inTangent) || float.IsNaN(key.outTangent) ||
                    !Finite(key.inWeight) || !Finite(key.outWeight))
                { yield return "速度曲线关键帧必须有效，速度不可为负。"; yield break; }
            double sum = 0;
            for (int i = 0; i <= Steps; i++)
            {
                float value = speedCurve.Evaluate((float)i / Steps);
                if (!Finite(value)) { yield return "速度曲线采样无效。"; yield break; }
                sum += Mathf.Max(0f, value) * (i == 0 || i == Steps ? 0.5 : 1.0);
            }
            if (sum <= 0) yield return "速度曲线不能全程停止。";
        }

        public SampledEncounterSpeed Compile()
        {
            foreach (var issue in Validate()) throw new System.InvalidOperationException(issue);
            var cumulative = new double[Steps + 1];
            float previous = Mathf.Max(0f, speedCurve.Evaluate(0f));
            for (int i = 1; i <= Steps; i++)
            {
                float next = Mathf.Max(0f, speedCurve.Evaluate((float)i / Steps));
                cumulative[i] = cumulative[i - 1] + ((double)previous + next) * 0.5;
                previous = next;
            }
            var samples = new float[Steps + 1];
            for (int i = 0; i <= Steps; i++) samples[i] = (float)(cumulative[i] / cumulative[Steps]);
            return new SampledEncounterSpeed(samples);
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }

    // Immutable per-plan lookup: no curve integration or shared-asset mutation during movement.
    public sealed class SampledEncounterSpeed
    {
        readonly float[] progress;
        internal SampledEncounterSpeed(float[] progress) { this.progress = progress; }
        public float Remap(float time)
        {
            float position = Mathf.Clamp01(time) * (progress.Length - 1);
            int index = Mathf.Min(Mathf.FloorToInt(position), progress.Length - 2);
            return Mathf.LerpUnclamped(progress[index], progress[index + 1], position - index);
        }
    }
}
