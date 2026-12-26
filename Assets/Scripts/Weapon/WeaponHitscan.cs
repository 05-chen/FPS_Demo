using Config;
using Enemy;
using UnityEngine;

namespace Weapon
{
    /// <summary>射线射击：收集命中、选最佳部位、结算玩家伤害并给出特效点。</summary>
    public sealed class WeaponHitscan
    {
        static readonly RaycastHit[] Hits = new RaycastHit[32];

        readonly Transform _owner;
        readonly LayerMask _hitLayers;

        public WeaponHitscan(Transform owner, LayerMask hitLayers)
        {
            _owner = owner;
            _hitLayers = hitLayers;
        }

        /// <summary>执行一次权威射线。返回是否打到可展示特效的表面。</summary>
        public bool Execute(
            Vector3 origin,
            Vector3 direction,
            WeaponStats stats,
            out Vector3 effectPoint,
            out Vector3 effectNormal,
            out bool isHeadshot)
        {
            effectPoint = default;
            effectNormal = Vector3.up;
            isHeadshot = false;

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                direction,
                Hits,
                stats.FireRange,
                _hitLayers,
                QueryTriggerInteraction.Collide);

            int valid = 0;
            for (int i = 0; i < hitCount; i++)
            {
                if (IsSelfCollider(Hits[i].collider) || BodyPartHitbox.IsInvisibleTrigger(Hits[i].collider))
                {
                    continue;
                }

                Hits[valid] = Hits[i];
                valid++;
            }

            if (valid <= 0)
            {
                return false;
            }

            BodyPartHitbox hitbox = BodyPartHitbox.PickBestAlongRay(Hits, valid);
            isHeadshot = hitbox != null && hitbox.bodyPart == DetailedBodyPart.Head;

            if (hitbox != null && hitbox.GetComponentInParent<PracticeDummyHealth>() != null)
            {
                hitbox.TakeHit("Hitscan");
            }

            ApplyPlayerDamage(valid, hitbox, stats.HitscanDamage);

            if (!TryGetEffectHit(hitbox, valid, out RaycastHit effectHit))
            {
                return false;
            }

            effectPoint = effectHit.point;
            effectNormal = effectHit.normal;
            return true;
        }

        bool IsSelfCollider(Collider col)
        {
            if (col == null)
            {
                return true;
            }

            Transform hitTransform = col.transform;
            return hitTransform == _owner || hitTransform.IsChildOf(_owner);
        }

        void ApplyPlayerDamage(int hitCount, BodyPartHitbox bestHitbox, int damage)
        {
            float closest = float.MaxValue;
            PlayerHealth closestHealth = null;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.collider == null)
                {
                    continue;
                }

                PlayerHealth targetHealth = hit.collider.GetComponentInParent<PlayerHealth>();
                if (targetHealth == null || (_owner != null && targetHealth.gameObject == _owner.gameObject))
                {
                    continue;
                }

                if (hit.distance < closest)
                {
                    closest = hit.distance;
                    closestHealth = targetHealth;
                }
            }

            if (closestHealth == null)
            {
                return;
            }

            bool instantKill = bestHitbox != null
                && bestHitbox.bodyPart == DetailedBodyPart.Head
                && bestHitbox.GetComponentInParent<PlayerHealth>() == closestHealth;

            if (bestHitbox != null && bestHitbox.GetComponentInParent<PlayerHealth>() == closestHealth)
            {
                closestHealth.TakeDamage(damage, bestHitbox.bodyPart);
                return;
            }

            closestHealth.TakeDamage(damage, instantKill);
        }

        static bool TryGetEffectHit(BodyPartHitbox hitbox, int hitCount, out RaycastHit effectHit)
        {
            effectHit = default;
            if (hitCount <= 0)
            {
                return false;
            }

            if (hitbox != null)
            {
                float bestDistance = float.MaxValue;
                bool found = false;
                for (int i = 0; i < hitCount; i++)
                {
                    Collider col = Hits[i].collider;
                    if (col == null)
                    {
                        continue;
                    }

                    BodyPartHitbox box = col.GetComponentInParent<BodyPartHitbox>();
                    if (box != hitbox)
                    {
                        continue;
                    }

                    if (Hits[i].distance < bestDistance)
                    {
                        bestDistance = Hits[i].distance;
                        effectHit = Hits[i];
                        found = true;
                    }
                }

                if (found)
                {
                    return true;
                }
            }

            int closest = 0;
            for (int i = 1; i < hitCount; i++)
            {
                if (Hits[i].distance < Hits[closest].distance)
                {
                    closest = i;
                }
            }

            effectHit = Hits[closest];
            return effectHit.collider != null;
        }
    }
}
