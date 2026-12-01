using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

internal enum CodexAccountScope { Personal, Workspace }

internal sealed class CodexDisplayUsage
{
    public CodexUsageSnapshot Main { get; set; }
    public CodexUsageSnapshot Workspace { get; set; }
}

internal static class CodexAccounts
{
    public static Process Connect(CodexAccountScope scope)
    {
        string profile = ProfileDirectory(scope);
        Directory.CreateDirectory(profile);
        return Process.Start(CodexUsageClient.CreateStartInfo("login", profile));
    }

    public static CodexUsageSnapshot CheckConnection(CodexAccountScope scope, CancellationToken token)
    {
        var usage = CodexUsageClient.Fetch(token, ProfileDirectory(scope), false);
        return Select(scope, usage, null);
    }

    public static CodexDisplayUsage FetchCover(CancellationToken token)
    {
        var personalRead = ReadProfile(CodexAccountScope.Personal, token);
        var workspaceRead = ReadProfile(CodexAccountScope.Workspace, token);
        Task.WaitAll(personalRead, workspaceRead);

        var personal = personalRead.Result;
        var workspace = workspaceRead.Result;
        var current = ScopeOf(personal) == CodexAccountScope.Personal && ScopeOf(workspace) == CodexAccountScope.Workspace
            ? null : CodexUsageClient.Fetch(token, null, false);

        return new CodexDisplayUsage
        {
            Main = Select(CodexAccountScope.Personal, personal, current),
            Workspace = Select(CodexAccountScope.Workspace, workspace, current)
        };
    }

    public static string Label(CodexAccountScope scope)
    {
        return scope == CodexAccountScope.Personal ? "个人账号" : "工作空间";
    }

    private static Task<CodexUsageSnapshot> ReadProfile(CodexAccountScope scope, CancellationToken token)
    {
        string directory = ProfileDirectory(scope);
        return Directory.Exists(directory)
            ? Task.Run(() => CodexUsageClient.Fetch(token, directory, false))
            : Task.FromResult<CodexUsageSnapshot>(null);
    }

    private static string ProfileDirectory(CodexAccountScope scope)
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SinWay", "ScreenCover", "Codex", scope.ToString());
    }

    private static CodexUsageSnapshot Select(CodexAccountScope scope, CodexUsageSnapshot profile, CodexUsageSnapshot current)
    {
        var profileScope = ScopeOf(profile);
        if (profileScope == scope)
            return profile;
        if (ScopeOf(current) == scope)
            return current;

        string message;
        if (profileScope.HasValue)
            message = "所选登录属于" + Label(profileScope.Value) + "。请在设置中重新连接。";
        else if (profile != null)
            message = profile.LimitsError ?? "无法确认账号类型。请在设置中重新连接。";
        else
            message = "尚未连接。请在 change.exe 中连接" + Label(scope) + "。";

        return new CodexUsageSnapshot { LimitsError = message, UpdatedAt = DateTimeOffset.Now };
    }

    private static CodexAccountScope? ScopeOf(CodexUsageSnapshot usage)
    {
        if (usage == null || string.IsNullOrEmpty(usage.PlanType))
            return null;

        switch (usage.PlanType.ToLowerInvariant())
        {
            case "guest":
            case "free":
            case "go":
            case "plus":
            case "pro":
            case "prolite":
            case "promax":
                return CodexAccountScope.Personal;

            case "free_workspace":
            case "team":
            case "business":
            case "self_serve_business_prolite":
            case "self_serve_business_usage_based":
            case "ent26":
            case "enterprise":
            case "enterprise_cbp_automation":
            case "enterprise_cbp_usage_based":
            case "edu":
            case "edu_plus":
            case "edu_pro":
            case "education":
            case "healthcare":
            case "k12":
            case "quorum":
                return CodexAccountScope.Workspace;

            default:
                return null;
        }
    }
}
