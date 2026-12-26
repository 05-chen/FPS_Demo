using Core;
using Player;

/// <summary>死亡显隐和本地生命 UI。不写 NetworkVariable。</summary>
public sealed class PlayerLifePresentation
{
    readonly PlayerController _player;
    readonly PlayerStatusController _status;

    public PlayerLifePresentation(PlayerController player, PlayerStatusController status)
    {
        _player = player;
        _status = status;
    }

    /// <summary>按生命状态刷新伤情、黑屏读秒和模型显隐。</summary>
    public void Apply(PlayerLifeState state, bool isOwner, bool isSpawned, float bleedOutSeconds, float deadRespawnDelay)
    {
        _player?.SetDeadPresentation(state == PlayerLifeState.Dead);

        if (!isOwner && isSpawned)
        {
            _status?.SetInjuryFromLifeState(ToInjury(state));
            return;
        }

        switch (state)
        {
            case PlayerLifeState.Downed:
                _status?.SetInjuryFromLifeState(InjuryState.DBNO_Torso);
                UI.Presenters.CombatStatusPresenter.ShowDowned(bleedOutSeconds);
                break;
            case PlayerLifeState.Dead:
                _status?.SetInjuryFromLifeState(InjuryState.InstanceDeath_Head);
                UI.Presenters.CombatStatusPresenter.ShowDead(deadRespawnDelay);
                break;
            default:
                _status?.ResetStatus();
                break;
        }
    }

    public void ApplyNetworkInjury(InjuryState injury, PlayerLifeState lifeState)
    {
        if (injury == InjuryState.None || lifeState != PlayerLifeState.Alive)
        {
            return;
        }

        _status?.SetInjuryFromLifeState(injury);
    }

    static InjuryState ToInjury(PlayerLifeState state)
    {
        switch (state)
        {
            case PlayerLifeState.Downed:
                return InjuryState.DBNO_Torso;
            case PlayerLifeState.Dead:
                return InjuryState.InstanceDeath_Head;
            default:
                return InjuryState.None;
        }
    }
}
