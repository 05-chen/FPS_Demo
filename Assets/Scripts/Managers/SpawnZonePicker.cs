using System.Collections.Generic;
using Config;
using Core;
using Infrastructure;
using UnityEngine;

namespace Managers
{
    /// <summary>按阵营从运行时出生区或场景列表里挑一个区域。</summary>
    public sealed class SpawnZonePicker
    {
        readonly List<BoxCollider> _redFallback;
        readonly List<BoxCollider> _blueFallback;
        readonly SpawnZoneRuntimeSet _overrideSet;
        readonly List<SpawnZone> _scratch = new List<SpawnZone>();

        public SpawnZonePicker(
            SpawnZoneRuntimeSet overrideSet,
            List<BoxCollider> redFallback,
            List<BoxCollider> blueFallback)
        {
            _overrideSet = overrideSet;
            _redFallback = redFallback;
            _blueFallback = blueFallback;
        }

        public BoxCollider Pick(TeamId team)
        {
            SpawnZoneRuntimeSet set = _overrideSet != null ? _overrideSet : GameConfigCatalog.SpawnZones;
            if (set != null && set.Count > 0)
            {
                set.CopyTo(_scratch);
                int matchCount = 0;
                for (int i = 0; i < _scratch.Count; i++)
                {
                    SpawnZone zone = _scratch[i];
                    if (zone != null && zone.Team == team && zone.Zone != null)
                    {
                        _scratch[matchCount] = zone;
                        matchCount++;
                    }
                }

                if (matchCount > 0)
                {
                    return _scratch[Random.Range(0, matchCount)].Zone;
                }
            }

            List<BoxCollider> list = team == TeamId.Red
                ? _redFallback
                : team == TeamId.Blue
                    ? _blueFallback
                    : null;
            if (list == null || list.Count == 0)
            {
                return null;
            }

            return list[Random.Range(0, list.Count)];
        }
    }
}
