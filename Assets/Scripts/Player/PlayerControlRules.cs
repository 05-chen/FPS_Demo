/// <summary>本地输入和第一人称视角的权限判断。不读写网络状态。</summary>
public static class PlayerControlRules
{
    /// <summary>联网后只有 Owner 读输入；离线练习看 SetControlled。</summary>
    public static bool CanReadLocalInput(
        bool isSpawned,
        bool isOwner,
        bool isControlled,
        bool dead,
        bool gameplayBlocked,
        bool paused)
    {
        if (dead || gameplayBlocked || paused)
        {
            return false;
        }

        return isSpawned ? isOwner : isControlled;
    }

    /// <summary>只有本地控制的玩家能打开自己的摄像机。</summary>
    public static bool CanEnableLocalView(bool isSpawned, bool isOwner, bool viewRequested)
    {
        return viewRequested && (!isSpawned || isOwner);
    }
}
