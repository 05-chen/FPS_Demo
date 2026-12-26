using System.Collections.Generic;
using Config;
using Core;
using Infrastructure;
using World;

namespace Match
{
    /// <summary>胜负执行：读总部和占领数，产出结算快照。不写网络状态。</summary>
    public static class MatchOutcomeExecution
    {
        public static TeamId EvaluateSweep(MapConfig map, SectorRuntimeSet sectors)
        {
            if (map == null || sectors == null)
            {
                return TeamId.None;
            }

            SectorManager redHq = sectors.Find(map.RedHQ);
            SectorManager blueHq = sectors.Find(map.BlueHQ);
            TeamId ownerRedHq = redHq != null && redHq.IsSpawned ? redHq.OwnerTeam.Value : TeamId.None;
            TeamId ownerBlueHq = blueHq != null && blueHq.IsSpawned ? blueHq.OwnerTeam.Value : TeamId.None;
            return MatchOutcomeRules.EvaluateSweep(ownerRedHq, ownerBlueHq);
        }

        public static TeamId EvaluateTimeout(SectorRuntimeSet sectors, List<SectorManager> scratch)
        {
            CountOwnedSectors(sectors, scratch, out int redOwned, out int blueOwned);
            return MatchOutcomeRules.EvaluateTimeout(redOwned, blueOwned);
        }

        public static void CountOwnedSectors(
            SectorRuntimeSet sectors,
            List<SectorManager> scratch,
            out int redOwned,
            out int blueOwned)
        {
            redOwned = 0;
            blueOwned = 0;
            if (sectors == null || scratch == null)
            {
                return;
            }

            sectors.CopyTo(scratch);
            for (int i = 0; i < scratch.Count; i++)
            {
                SectorManager manager = scratch[i];
                if (manager == null || !manager.IsSpawned)
                {
                    continue;
                }

                if (manager.OwnerTeam.Value == TeamId.Red)
                {
                    redOwned++;
                }
                else if (manager.OwnerTeam.Value == TeamId.Blue)
                {
                    blueOwned++;
                }
            }
        }
    }
}
