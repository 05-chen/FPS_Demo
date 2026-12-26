using Core;

/// <summary>一次受伤结算后的生命结果。不写网络状态。</summary>
public readonly struct PlayerDamageOutcome
{
    public readonly bool Applied;
    public readonly PlayerLifeState NextLifeState;
    public readonly int NextHealth;
    public readonly bool InstantKill;
    public readonly InjuryState Injury;

    public PlayerDamageOutcome(
        bool applied,
        PlayerLifeState nextLifeState,
        int nextHealth,
        bool instantKill,
        InjuryState injury)
    {
        Applied = applied;
        NextLifeState = nextLifeState;
        NextHealth = nextHealth;
        InstantKill = instantKill;
        Injury = injury;
    }
}

/// <summary>按部位和当前生命计算受伤结果。服务器仍是唯一写入者。</summary>
public static class PlayerDamageRules
{
    /// <summary>爆头立即死亡；躯干倒地；四肢扣血并附加伤情。</summary>
    public static PlayerDamageOutcome Resolve(
        PlayerLifeState current,
        int health,
        int damage,
        DetailedBodyPart hitPart)
    {
        if (current == PlayerLifeState.Dead || current == PlayerLifeState.Downed)
        {
            return new PlayerDamageOutcome(false, current, health, false, InjuryState.None);
        }

        if (hitPart == DetailedBodyPart.Head)
        {
            return new PlayerDamageOutcome(
                true,
                PlayerLifeState.Dead,
                0,
                true,
                InjuryState.InstanceDeath_Head);
        }

        if (hitPart == DetailedBodyPart.Torso)
        {
            return new PlayerDamageOutcome(
                true,
                PlayerLifeState.Downed,
                0,
                false,
                InjuryState.DBNO_Torso);
        }

        int nextHealth = health - damage;
        if (nextHealth < 0)
        {
            nextHealth = 0;
        }

        InjuryState injury = hitPart == DetailedBodyPart.Legs
            ? InjuryState.Crippled_Legs
            : hitPart == DetailedBodyPart.Arms
                ? InjuryState.Light_Arms
                : InjuryState.None;

        if (nextHealth <= 0)
        {
            return new PlayerDamageOutcome(
                true,
                PlayerLifeState.Downed,
                0,
                false,
                injury == InjuryState.None ? InjuryState.DBNO_Torso : injury);
        }

        return new PlayerDamageOutcome(true, PlayerLifeState.Alive, nextHealth, false, injury);
    }

    /// <summary>无部位信息时的普通伤害：扣到 0 进入倒地。</summary>
    public static PlayerDamageOutcome ResolveGeneric(
        PlayerLifeState current,
        int health,
        int damage,
        bool instantKill)
    {
        if (current == PlayerLifeState.Dead)
        {
            return new PlayerDamageOutcome(false, current, health, false, InjuryState.None);
        }

        if (instantKill)
        {
            return new PlayerDamageOutcome(
                true,
                PlayerLifeState.Dead,
                0,
                true,
                InjuryState.InstanceDeath_Head);
        }

        if (current == PlayerLifeState.Downed)
        {
            return new PlayerDamageOutcome(false, current, health, false, InjuryState.None);
        }

        int nextHealth = health - damage;
        if (nextHealth < 0)
        {
            nextHealth = 0;
        }

        if (nextHealth > 0)
        {
            return new PlayerDamageOutcome(true, PlayerLifeState.Alive, nextHealth, false, InjuryState.None);
        }

        return new PlayerDamageOutcome(
            true,
            PlayerLifeState.Downed,
            0,
            false,
            InjuryState.DBNO_Torso);
    }
}
