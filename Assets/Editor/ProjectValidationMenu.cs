#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Tools/Project Validation：扫描工程并输出错误与警告。</summary>
public static class ProjectValidationMenu
{
    [MenuItem("Tools/Project Validation", false, 1)]
    public static void RunProjectValidation()
    {
        List<ProjectValidationIssue> issues = ProjectValidationScanner.Scan();
        int errors = 0;
        int warnings = 0;
        for (int i = 0; i < issues.Count; i++)
        {
            ProjectValidationIssue issue = issues[i];
            if (issue.Severity == ProjectValidationSeverity.Error)
            {
                errors++;
                Debug.LogError("[Project Validation] " + issue.Message);
            }
            else
            {
                warnings++;
                Debug.LogWarning("[Project Validation] " + issue.Message);
            }
        }

        if (errors == 0)
        {
            Debug.Log("[Project Validation] 检查通过。警告=" + warnings);
        }
        else
        {
            Debug.LogError("[Project Validation] 错误=" + errors + " 警告=" + warnings);
        }
    }
}
#endif
