namespace Config
{
    /// <summary>一次射击实际使用的射速、射程和射线伤害。</summary>
    public readonly struct WeaponStats
    {
        public readonly float FireRate;
        public readonly float FireRange;
        public readonly int HitscanDamage;

        public WeaponStats(float fireRate, float fireRange, int hitscanDamage)
        {
            FireRate = fireRate;
            FireRange = fireRange;
            HitscanDamage = hitscanDamage;
        }

        public static WeaponStats FromConfig(WeaponConfig config)
        {
            return new WeaponStats(config.FireRate, config.FireRange, config.HitscanDamage);
        }
    }
}
