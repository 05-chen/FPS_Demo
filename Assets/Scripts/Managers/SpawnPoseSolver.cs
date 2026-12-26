using UnityEngine;

namespace Managers
{
    /// <summary>在出生区域内找一个尽量不重叠的站立点。</summary>
    public static class SpawnPoseSolver
    {
        public static Vector3 GetRandomPointInZone(BoxCollider zoneCollider)
        {
            Bounds bounds = zoneCollider.bounds;
            Vector3 randomPoint = zoneCollider.transform.position;
            bool validPointFound = false;
            const int maxAttempts = 10;

            for (int i = 0; i < maxAttempts; i++)
            {
                float randomX = Random.Range(bounds.min.x, bounds.max.x);
                float randomZ = Random.Range(bounds.min.z, bounds.max.z);
                float pointY = bounds.min.y + 0.5f;
                Vector3 candidatePoint = new Vector3(randomX, pointY, randomZ);
                if (!Physics.CheckSphere(candidatePoint, 0.8f))
                {
                    randomPoint = candidatePoint;
                    validPointFound = true;
                    break;
                }
            }

            return validPointFound ? randomPoint : bounds.center;
        }
    }
}
