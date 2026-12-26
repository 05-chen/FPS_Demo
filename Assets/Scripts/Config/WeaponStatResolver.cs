namespace Config
{
    /// <summary>
    /// 武器数值来源：本地显式覆盖、Inspector 指定 SO、目录默认 SO。
    /// 不再用 0.2 / 100 / 20 猜测是否该读配置。
    /// </summary>
    public static class WeaponStatResolver
    {
        /// <summary>解析本把武器当前应使用的射击参数。</summary>
        public static WeaponStats Resolve(
            WeaponConfig explicitOverride,
            WeaponConfig catalog,
            bool useLocalStats,
            WeaponStats localStats,
            string caller)
        {
            if (useLocalStats)
            {
                return localStats;
            }

            WeaponConfig config = GameConfigCatalog.Resolve(
                explicitOverride,
                catalog,
                "Configs/WeaponConfig",
                caller);
            return config != null ? WeaponStats.FromConfig(config) : localStats;
        }
    }
}
