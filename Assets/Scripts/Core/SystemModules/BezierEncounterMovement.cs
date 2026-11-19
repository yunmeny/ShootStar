using System.Collections.Generic;
using UnityEngine;

namespace Core.SystemModules
{
    [CreateAssetMenu(menuName = "ShootStar/Encounters/Movement/Bezier Pass")]
    public sealed class BezierEncounterMovement : LinearEncounterMovement
    {
        [Tooltip("三次贝塞尔第一控制点，使用归一化视口坐标，允许屏外。")]
        public Vector2 control1 = new Vector2(0.8f, 0.1f);
        [Tooltip("三次贝塞尔第二控制点，使用归一化视口坐标，允许屏外。")]
        public Vector2 control2 = new Vector2(0.3f, 0.9f);

        public override Vector2 Sample(float progress)
        {
            float t = Mathf.Clamp01(progress);
            var a = Vector2.LerpUnclamped(start, control1, t);
            var b = Vector2.LerpUnclamped(control1, control2, t);
            var c = Vector2.LerpUnclamped(control2, end, t);
            return Vector2.LerpUnclamped(Vector2.LerpUnclamped(a, b, t), Vector2.LerpUnclamped(b, c, t), t);
        }

        public override IEnumerable<string> Validate()
        {
            foreach (var point in new[] { start, control1, control2, end })
                if (!Finite(point.x) || !Finite(point.y)) { yield return "贝塞尔起点、控制点及终点必须为有效坐标。"; yield break; }
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
