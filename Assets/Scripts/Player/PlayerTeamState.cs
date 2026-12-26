using Core;
using UnityEngine;

/// <summary>本地阵营缓存和外观。网络写入仍由 PlayerController 的 ServerRpc 完成。</summary>
public sealed class PlayerTeamState
{
    readonly PlayerTeamVisual _visual;
    readonly Transform _transform;

    public TeamId Team { get; private set; } = TeamId.None;

    public PlayerTeamState(PlayerTeamVisual visual, Transform transform)
    {
        _visual = visual;
        _transform = transform;
    }

    public void DetectFromName(string objectName)
    {
        TeamId detected = PlayerTeamVisual.DetectTeamByName(objectName);
        if (detected != TeamId.None)
        {
            SetLocal(detected);
        }
        else
        {
            _visual?.ApplyTeamColor(Team);
        }
    }

    public void SetLocal(TeamId team)
    {
        Team = team;
        _visual?.ApplyTeamColor(team);
    }

    public void ApplyNetworkName()
    {
        if (_transform != null)
        {
            _transform.gameObject.name = PlayerTeamVisual.DisplayObjectName(Team);
        }
    }

    public bool Occupies(TeamId team, bool spawned, int syncedTeam)
    {
        if (team == TeamId.None)
        {
            return false;
        }

        return Team == team || (spawned && syncedTeam == (int)team);
    }

    public TeamId Resolve(bool spawned, int syncedTeam)
    {
        if (TeamIdUtil.IsPlayable(Team))
        {
            return Team;
        }

        return spawned ? TeamIdUtil.FromNetwork(syncedTeam) : TeamId.None;
    }
}
