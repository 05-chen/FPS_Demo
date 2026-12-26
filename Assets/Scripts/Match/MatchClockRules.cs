using UnityEngine;
using World;

namespace Match
{
    /// <summary>比赛剩余时间。选阵营阶段读尚未开表的时长，开战后按服务器截止时间计算。</summary>
    public static class MatchClockRules
    {
        public const double StoppedDeadline = 0d;

        public static float RemainingSeconds(
            bool spawned,
            bool matchEnded,
            MatchRoundPhase phase,
            float matchTimer,
            double deadline,
            double serverTime)
        {
            if (!spawned || matchEnded)
            {
                return 0f;
            }

            if (phase != MatchRoundPhase.Playing || deadline <= 0d)
            {
                return Mathf.Max(0f, matchTimer);
            }

            return Mathf.Max(0f, (float)(deadline - serverTime));
        }

        /// <summary>进入 Playing 后才写入截止时间。</summary>
        public static double StartDeadline(double serverTime, float durationSeconds)
        {
            return serverTime + durationSeconds;
        }

        public static bool ShouldRun(MatchRoundPhase phase, bool matchEnded)
        {
            return !matchEnded && phase == MatchRoundPhase.Playing;
        }
    }
}
