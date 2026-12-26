using UnityEngine;

/// <summary>大厅场景绑定。用 Inspector 引用离线展示角色，不按物体名称搜索。</summary>
public sealed class SceneLobbyBindings : MonoBehaviour
{
    public static SceneLobbyBindings Instance { get; private set; }

    [SerializeField] GameObject redOfflinePlayer;
    [SerializeField] GameObject blueOfflinePlayer;
    [SerializeField] UI.FactionSelectionPanel factionPanel;
    [SerializeField] UI.Runtime.LegacyFactionSelectAdapter offlineFactionUi;

    public GameObject RedOfflinePlayer => redOfflinePlayer;
    public GameObject BlueOfflinePlayer => blueOfflinePlayer;
    public UI.FactionSelectionPanel FactionPanel => factionPanel;
    public UI.Runtime.LegacyFactionSelectAdapter OfflineFactionUi => offlineFactionUi;
    public bool HasOfflinePlayers => redOfflinePlayer != null || blueOfflinePlayer != null;

    public void Assign(GameObject red, GameObject blue)
    {
        redOfflinePlayer = red;
        blueOfflinePlayer = blue;
    }

    void OnEnable()
    {
        Instance = this;
    }

    void OnDisable()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
