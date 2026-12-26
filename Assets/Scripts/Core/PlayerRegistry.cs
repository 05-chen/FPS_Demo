using System.Collections.Generic;
using Config;
using Core;
using Infrastructure;

/// <summary>
/// 玩家实例登记入口。真正的名单在 <see cref="PlayerRuntimeSet"/>，这里只保留原有查询方法。
/// </summary>
public static class PlayerRegistry
{
    static readonly List<PlayerController> View = new List<PlayerController>(4);

    public static IReadOnlyList<PlayerController> All
    {
        get
        {
            View.Clear();
            ResolveSet()?.CopyTo(View);
            return View;
        }
    }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        View.Clear();
        ResolveSet()?.Clear();
    }

    public static void Register(PlayerController player)
    {
        PlayerRuntimeSet set = ResolveSet();
        if (set == null)
        {
            GameLog.Error("Registry", "登记玩家失败：缺少 PlayerRuntimeSet。");
            return;
        }

        set.Register(player);
    }

    public static void Unregister(PlayerController player)
    {
        ResolveSet()?.Unregister(player);
    }

    public static PlayerController FindLocalOwned()
    {
        IReadOnlyList<PlayerController> players = All;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerController player = players[i];
            if (player != null && player.IsSpawned && player.IsOwner)
            {
                return player;
            }
        }

        return null;
    }

    public static TeamId GetPlayerTeam(ulong clientId)
    {
        IReadOnlyList<PlayerController> players = All;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerController player = players[i];
            if (player == null || !player.IsSpawned)
            {
                continue;
            }

            if (player.OwnerClientId == clientId)
            {
                return player.ResolveTeam();
            }
        }

        return TeamId.None;
    }

    public static bool IsTeamTaken(TeamId team, PlayerController except = null)
    {
        if (team == TeamId.None)
        {
            return false;
        }

        IReadOnlyList<PlayerController> players = All;
        for (int i = 0; i < players.Count; i++)
        {
            PlayerController player = players[i];
            if (player == null || player == except || !player.IsSpawned)
            {
                continue;
            }

            if (player.OccupiesTeam(team))
            {
                return true;
            }
        }

        return false;
    }

    static PlayerRuntimeSet ResolveSet() => GameConfigCatalog.Players;
}
