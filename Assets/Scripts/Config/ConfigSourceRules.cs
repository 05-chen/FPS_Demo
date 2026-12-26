namespace Config
{
    /// <summary>配置来源标签：Inspector 覆盖、整理后的 SO、Resources 兼容入口。</summary>
    public static class ConfigSourceRules
    {
        public static string Describe(bool hasExplicitOverride, bool hasConfigSet, bool hasResourcesFallback)
        {
            if (hasExplicitOverride)
            {
                return "Inspector";
            }

            if (hasConfigSet)
            {
                return "ScriptableObjects";
            }

            if (hasResourcesFallback)
            {
                return "Resources";
            }

            return "Missing";
        }
    }
}
