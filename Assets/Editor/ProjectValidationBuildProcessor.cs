#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

/// <summary>构建前运行工程校验。有错误时抛出 BuildFailedException。</summary>
public sealed class ProjectValidationBuildProcessor : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        List<ProjectValidationIssue> issues = ProjectValidationScanner.Scan();
        if (!ProjectValidationRules.HasErrors(issues))
        {
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine("工程校验失败：");
        for (int i = 0; i < issues.Count; i++)
        {
            if (issues[i].Severity != ProjectValidationSeverity.Error)
            {
                continue;
            }

            builder.AppendLine(issues[i].Message);
        }

        throw new BuildFailedException(builder.ToString());
    }
}
#endif
