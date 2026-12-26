using System.Collections.Generic;

/// <summary>工程校验问题级别。错误会阻止构建，警告只提示审查。</summary>
public enum ProjectValidationSeverity
{
    Warning = 0,
    Error = 1
}

/// <summary>一条工程校验结果。</summary>
public sealed class ProjectValidationIssue
{
    public ProjectValidationSeverity Severity { get; }
    public string Message { get; }

    public ProjectValidationIssue(ProjectValidationSeverity severity, string message)
    {
        Severity = severity;
        Message = message ?? string.Empty;
    }
}

/// <summary>工程校验纯规则。编辑器扫描器收集数据后交给这里判定。</summary>
public static class ProjectValidationRules
{
    public const int LongComponentLineLimit = 150;

    /// <summary>同一批据点 ID 出现两次即为错误。</summary>
    public static void CheckDuplicateIds(IList<string> ids, List<ProjectValidationIssue> issues)
    {
        if (ids == null || issues == null)
        {
            return;
        }

        var seen = new HashSet<string>();
        for (int i = 0; i < ids.Count; i++)
        {
            string id = ids[i];
            if (string.IsNullOrWhiteSpace(id))
            {
                issues.Add(new ProjectValidationIssue(
                    ProjectValidationSeverity.Error,
                    "据点 ID 为空。"));
                continue;
            }

            if (!seen.Add(id))
            {
                issues.Add(new ProjectValidationIssue(
                    ProjectValidationSeverity.Error,
                    "重复的据点 ID：" + id));
            }
        }
    }

    /// <summary>地图两端总部必须出现在场景据点列表中。</summary>
    public static void CheckHeadquarters(
        string redHq,
        string blueHq,
        ICollection<string> sceneSectorIds,
        List<ProjectValidationIssue> issues)
    {
        if (issues == null)
        {
            return;
        }

        CheckHeadquartersId("红方", redHq, sceneSectorIds, issues);
        CheckHeadquartersId("蓝方", blueHq, sceneSectorIds, issues);
    }

    /// <summary>红蓝出生区域都至少要有一个。</summary>
    public static void CheckSpawnZones(int redCount, int blueCount, List<ProjectValidationIssue> issues)
    {
        if (issues == null)
        {
            return;
        }

        if (redCount <= 0)
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "红方出生区域为空。"));
        }

        if (blueCount <= 0)
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "蓝方出生区域为空。"));
        }
    }

    /// <summary>离线练习和联机对局场景都必须勾进 Build Settings。</summary>
    public static void CheckRequiredScenes(
        ICollection<string> enabledScenes,
        string offlineScene,
        string onlineScene,
        List<ProjectValidationIssue> issues)
    {
        if (issues == null)
        {
            return;
        }

        CheckSceneEnabled(offlineScene, enabledScenes, issues);
        CheckSceneEnabled(onlineScene, enabledScenes, issues);
    }

    /// <summary>玩家预制体必须有 NetworkObject，且 Hash 不能为 0。</summary>
    public static void CheckNetworkObject(
        string path,
        bool hasNetworkObject,
        uint hash,
        List<ProjectValidationIssue> issues)
    {
        if (issues == null)
        {
            return;
        }

        if (!hasNetworkObject)
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "缺少 NetworkObject：" + path));
            return;
        }

        if (hash == 0)
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "NetworkObject Hash 为 0：" + path));
        }
    }

    /// <summary>缺失脚本是错误。</summary>
    public static void CheckMissingScript(string path, int missingCount, List<ProjectValidationIssue> issues)
    {
        if (issues == null || missingCount <= 0)
        {
            return;
        }

        issues.Add(new ProjectValidationIssue(
            ProjectValidationSeverity.Error,
            "缺失脚本 x" + missingCount + "：" + path));
    }

    /// <summary>超过 150 行的组件只提示职责审查。</summary>
    public static void CheckLongComponent(string typeName, int lineCount, List<ProjectValidationIssue> issues)
    {
        if (issues == null || lineCount <= LongComponentLineLimit)
        {
            return;
        }

        issues.Add(new ProjectValidationIssue(
            ProjectValidationSeverity.Warning,
            typeName + " 有 " + lineCount + " 行，请审查职责，不要只为缩短文件拆分。"));
    }

    public static bool HasErrors(IList<ProjectValidationIssue> issues)
    {
        if (issues == null)
        {
            return false;
        }

        for (int i = 0; i < issues.Count; i++)
        {
            if (issues[i] != null && issues[i].Severity == ProjectValidationSeverity.Error)
            {
                return true;
            }
        }

        return false;
    }

    static void CheckHeadquartersId(
        string side,
        string hqId,
        ICollection<string> sceneSectorIds,
        List<ProjectValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(hqId))
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                side + "总部 ID 为空。"));
            return;
        }

        if (sceneSectorIds == null || !sceneSectorIds.Contains(hqId))
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                side + "总部未出现在场景据点中：" + hqId));
        }
    }

    static void CheckSceneEnabled(
        string sceneName,
        ICollection<string> enabledScenes,
        List<ProjectValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "构建场景名为空。"));
            return;
        }

        if (enabledScenes == null || !enabledScenes.Contains(sceneName))
        {
            issues.Add(new ProjectValidationIssue(
                ProjectValidationSeverity.Error,
                "场景未勾进 Build Settings：" + sceneName));
        }
    }
}
