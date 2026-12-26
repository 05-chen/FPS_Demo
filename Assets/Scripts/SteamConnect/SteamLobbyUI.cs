using Steamworks;
using UI;
using UI.Runtime;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using World;

/// <summary>
/// Steam 联机测试界面：创建房间、邀请好友、粘贴大厅 ID 加入。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(10)]
public sealed class SteamLobbyUI : MonoBehaviour
{
    public static SteamLobbyUI Instance { get; private set; }

    [SerializeField] LegacyFactionSelectAdapter offlineFactionUi;
    [SerializeField] GameObject redPlayer;
    [SerializeField] GameObject bluePlayer;

    /// <summary>大厅界面还在时挡住玩家输入，否则主机会锁鼠标，点不了邀请按钮。</summary>
    public static bool IsBlockingGameplay => GameplayGate.IsBlocked;

    Text _statusText;
    InputField _lobbyIdInput;
    GameObject _panelRoot;
    GameObject _lobbyCanvasRoot;
    Camera _overviewCamera;
    bool _sessionBound;

    /// <summary>结算后新加入客户端：只显示等待，不显示旧局结算/阵营选择。</summary>
    public static bool IsAwaitingPostMatchAdmission => UI.LocalMatchUiState.AwaitingPostMatchAdmission;

    static readonly Vector3 OverviewPosition = new Vector3(26f, 7f, 8f);
    static readonly Vector3 OverviewLookAt = new Vector3(26f, 3f, 15.2f);

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            enabled = false;
            return;
        }

        Instance = this;
        // 会话物体由 SteamLobbySession 跨场景保留。界面在换场景后重新绑定，不缓存旧场景引用。
        if (GetComponent<UI.GameplayUiBinder>() == null)
        {
            gameObject.AddComponent<UI.GameplayUiBinder>();
        }

        RuntimeUiFactory.EnsureEventSystem();
        _overviewCamera = RuntimeUiFactory.CreateOverviewCamera(transform, "LobbyOverviewCamera", OverviewPosition, OverviewLookAt);
        _overviewCamera.tag = "MainCamera";
        BuildUi();
        DisableScenePlayers();
        UI.Presenters.LobbyPresenter.EnterBlockingLobby();
        PauseMenuUI.Create(transform, QuitToLobby);
        HideFactionSelect();
    }

    void OnEnable()
    {
        BindSession();
        MatchGameManager.RoundPhaseChanged += OnMatchRoundPhaseChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void Start()
    {
        BindSession();
    }

    void OnDisable()
    {
        UnbindSession();
        MatchGameManager.RoundPhaseChanged -= OnMatchRoundPhaseChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    void BindSession()
    {
        SteamLobbySession session = SteamLobbySession.Instance;
        if (session == null || _sessionBound)
        {
            return;
        }

        session.StatusChanged += OnStatusChanged;
        session.NetworkStarted += ShowOnlineFactionSelect;
        session.ReturnedToLobby += ShowLobby;
        _sessionBound = true;
    }

    void UnbindSession()
    {
        if (!_sessionBound || SteamLobbySession.Instance == null)
        {
            return;
        }

        SteamLobbySession.Instance.StatusChanged -= OnStatusChanged;
        SteamLobbySession.Instance.NetworkStarted -= ShowOnlineFactionSelect;
        SteamLobbySession.Instance.ReturnedToLobby -= ShowLobby;
        _sessionBound = false;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (redPlayer != null && !redPlayer.scene.isLoaded)
        {
            redPlayer = null;
        }

        if (bluePlayer != null && !bluePlayer.scene.isLoaded)
        {
            bluePlayer = null;
        }

        DisableScenePlayers();
    }

    void DisableScenePlayers()
    {
        ResolveScenePlayers();

        if (redPlayer != null)
        {
            redPlayer.SetActive(false);
        }

        if (bluePlayer != null)
        {
            bluePlayer.SetActive(false);
        }
    }

    void ResolveScenePlayers()
    {
        SceneLobbyBindings bindings = SceneLobbyBindings.Instance;
        if (bindings == null)
        {
            return;
        }

        if (redPlayer == null)
        {
            redPlayer = bindings.RedOfflinePlayer;
        }

        if (bluePlayer == null)
        {
            bluePlayer = bindings.BlueOfflinePlayer;
        }

        if (offlineFactionUi == null)
        {
            offlineFactionUi = bindings.OfflineFactionUi;
        }
    }

    void HideLobbyVisuals(bool hideOverviewCamera)
    {
        if (_panelRoot != null)
        {
            _panelRoot.SetActive(false);
        }

        if (_lobbyCanvasRoot != null)
        {
            _lobbyCanvasRoot.SetActive(false);
        }

        if (hideOverviewCamera)
        {
            if (_overviewCamera != null)
            {
                _overviewCamera.tag = "Untagged";
            }

            RuntimeUiFactory.SetCameraActive(_overviewCamera, false);
        }
    }

    /// <summary>选完阵营、玩家相机开启后再关掉俯视相机。</summary>
    public static void HideOverviewForGameplay()
    {
        SteamLobbyUI lobbyUi = Instance;
        if (lobbyUi == null)
        {
            return;
        }

        if (lobbyUi._overviewCamera != null)
        {
            lobbyUi._overviewCamera.tag = "Untagged";
        }

        RuntimeUiFactory.SetCameraActive(lobbyUi._overviewCamera, false);
    }

    /// <summary>
    /// 收起大厅视觉，但保留大厅场景相机，供主机和客户端统一切换到选阵营界面。
    /// </summary>
    public static void HideForFactionSelection()
    {
        SteamLobbyUI lobbyUi = Instance;
        if (lobbyUi == null)
        {
            return;
        }

        lobbyUi.HideLobbyVisuals(hideOverviewCamera: false);
    }

    /// <summary>结算等待结束后，在客户端切换到下一局选阵营界面。</summary>
    public static void ShowPostMatchFactionSelect()
    {
        if (Instance == null)
        {
            return;
        }

        UI.LocalMatchUiState.AwaitingPostMatchAdmission = false;
        UI.Presenters.MatchEndPresenter.ForceHide();
        Instance.OnStatusChanged("下一局已准备完成，请选择阵营。");
        HideForFactionSelection();
        UI.Presenters.FactionSelectionPresenter.Show();
    }

    /// <summary>显示结算期已连接但尚未获准进入下一局的等待提示。</summary>
    public static void ShowPostMatchWaiting()
    {
        if (Instance == null)
        {
            return;
        }

        UI.LocalMatchUiState.AwaitingPostMatchAdmission = true;
        UI.Presenters.MatchEndPresenter.ForceHide();
        UI.Presenters.FactionSelectionPresenter.Hide();

        Instance.ShowLobby();
        Instance.OnStatusChanged("已连接服务器，本局已结束。请等待当前结算结束。");
    }

    /// <summary>本机参与者在结算点击后、下一局尚未就绪时的等待提示。</summary>
    public static void ShowPostMatchWaitingForParticipant()
    {
        if (Instance == null)
        {
            return;
        }

        UI.Presenters.MatchEndPresenter.ForceHide();
        UI.Presenters.FactionSelectionPresenter.Hide();

        Instance.OnStatusChanged("本局已结束。请等待当前结算结束。");
    }

    void BuildUi()
    {
        Canvas canvas = RuntimeUiFactory.CreateOverlayCanvas(transform, "SteamLobbyCanvas", RuntimeUiFactory.LobbySortingOrder);
        _lobbyCanvasRoot = canvas.gameObject;
        _panelRoot = RuntimeUiFactory.CreatePanel(canvas.transform, "Panel", new Color(0f, 0f, 0f, 0.55f));

        RuntimeUiFactory.CreateText(_panelRoot.transform, "Title", "Steam 1v1 联机测试", 56, new Vector2(0f, 280f), new Vector2(900f, 80f), FontStyle.Bold);
        _statusText = RuntimeUiFactory.CreateText(_panelRoot.transform, "Status", "正在连接 Steam...", 26, new Vector2(0f, 190f), new Vector2(1200f, 80f));

        RuntimeUiFactory.CreateButton(_panelRoot.transform, "Host", "创建房间（主机）", new Vector2(0f, 80f), new Color(0.16f, 0.55f, 0.32f), () =>
        {
            SteamLobbySession.Instance?.HostGame();
        });

        RuntimeUiFactory.CreateButton(_panelRoot.transform, "Invite", "邀请好友", new Vector2(0f, -20f), new Color(0.18f, 0.38f, 0.75f), () =>
        {
            SteamLobbySession.Instance?.InviteFriends();
        });

        RuntimeUiFactory.CreateButton(_panelRoot.transform, "CopyId", "复制邀请码", new Vector2(0f, -120f), new Color(0.35f, 0.35f, 0.4f), () =>
        {
            SteamLobbySession.Instance?.CopyLobbyId();
        });

        _lobbyIdInput = RuntimeUiFactory.CreateInput(_panelRoot.transform, "LobbyInput", "粘贴 6 位邀请码", new Vector2(-160f, -220f), new Vector2(420f, 56f));
        RuntimeUiFactory.CreateButton(_panelRoot.transform, "Join", "加入房间", new Vector2(220f, -220f), new Color(0.7f, 0.45f, 0.12f), JoinFromInput, new Vector2(240f, 56f));
        RuntimeUiFactory.CreateButton(_panelRoot.transform, "Offline", "单机练习（不联机）", new Vector2(0f, -320f), new Color(0.4f, 0.4f, 0.4f), StartOffline);
    }

    void JoinFromInput()
    {
        if (_lobbyIdInput == null || string.IsNullOrWhiteSpace(_lobbyIdInput.text))
        {
            OnStatusChanged("请先粘贴 6 位邀请码。");
            return;
        }

        string raw = JoinCodeUtility.Normalize(_lobbyIdInput.text);
        if (JoinCodeUtility.IsValid(raw))
        {
            SteamLobbySession.Instance?.JoinByCode(raw);
            return;
        }

        if (raw.Length >= 10 && ulong.TryParse(raw, out ulong lobbyValue))
        {
            SteamLobbySession.Instance?.JoinLobby(new CSteamID(lobbyValue));
            return;
        }

        OnStatusChanged("邀请码必须是 6 位，例如 K7M2QX。");
    }

    /// <summary>玩家退出房间：真正断开连接并回到开房大厅。只有这条路会断网。</summary>
    public void QuitToLobby()
    {
        UI.LocalMatchUiState.AwaitingPostMatchAdmission = false;
        if (SteamLobbySession.Instance != null)
        {
            SteamLobbySession.Instance.LeaveSession();
            return;
        }

        ShowLobby();
    }

    /// <summary>
    /// 结算播报被点击后：以服务器 RoundPhase 为准。
    /// 下一局未就绪则只显示等待；已进入 FactionSelection 才弹选阵营。
    /// </summary>
    public void EnterPostMatchWaiting()
    {
        UI.Presenters.CombatStatusPresenter.Hide();

        MatchRoundPhase phase = MatchGameManager.CurrentPhase;
        if (phase == MatchRoundPhase.FactionSelection || phase == MatchRoundPhase.Playing)
        {
            ShowPostMatchFactionSelect();
            return;
        }

        // MatchEnded / PostMatchWaiting / PreparingNextRound：禁止本地提前开下一局或弹选阵营。
        ShowPostMatchWaitingForParticipant();
    }

    void OnMatchRoundPhaseChanged(MatchRoundPhase previous, MatchRoundPhase current)
    {
        if (!UI.LocalMatchUiState.AwaitingPostMatchAdmission)
        {
            return;
        }

        if (current == MatchRoundPhase.FactionSelection || current == MatchRoundPhase.Playing)
        {
            ShowPostMatchFactionSelect();
        }
    }

    /// <summary>结算播报显示期间先收起大厅，等玩家点击后再打开。</summary>
    public static void HideForMatchEnd()
    {
        if (Instance == null)
        {
            return;
        }

        Instance.HideLobbyVisuals(true);
    }

    void ShowLobby()
    {
        if (UI.LocalMatchUiState.MatchEndAwaitingDismiss || UI.LocalMatchUiState.DisconnectAwaitingDismiss)
        {
            return;
        }
        PauseGate.Resume();
        UI.Presenters.LobbyPresenter.EnterBlockingLobby();
        UI.Presenters.CombatStatusPresenter.Hide(); // 兜底：任何回到大厅的路径都不该带着死亡黑幕

        if (_lobbyCanvasRoot != null)
        {
            _lobbyCanvasRoot.SetActive(true);
        }

        if (_panelRoot != null)
        {
            _panelRoot.SetActive(true);
        }

        if (_overviewCamera != null)
        {
            _overviewCamera.tag = "MainCamera";
        }

        RuntimeUiFactory.SetCameraActive(_overviewCamera, true);
        HideFactionSelect();
        DisableScenePlayers();
        if (!SceneManager.GetActiveScene().name.Equals(GameScenes.OfflinePractice)
            && (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening))
        {
            SceneManager.LoadScene(GameScenes.OfflinePractice);
        }

        OnStatusChanged("已返回大厅。可以重新创建房间或加入。");
    }

    void StartOffline()
    {
        DisableScenePlayers();
        if (SteamLobbySession.Instance == null)
        {
            OnStatusChanged("找不到会话组件。");
            return;
        }

        if (!SteamLobbySession.Instance.StartOfflineHost())
        {
            OnStatusChanged("单机练习启动失败。请确认场景里有 UnityTransport。");
            ShowLobby();
        }
    }

    /// <summary>
    /// 主机侧需要选阵营时弹面板。客户端不再走这里（它拿不到权威的对局状态），
    /// 改由主机定向发 RequestFactionSelectForClient。
    /// </summary>
    void ShowOnlineFactionSelect()
    {
        ShowFactionSelect();
        OnStatusChanged("请选择红方或蓝方。");
    }

    void ShowFactionSelect()
    {
        HideLobbyVisuals(hideOverviewCamera: false);

        // 只有人还在大厅场景时才切俯视相机。结算后重新开局时人已经在对局场景，
        // 打开这台相机会把镜头拉到大厅坐标，还会通过 SetExclusiveAudioListener
        // 关掉玩家相机的 AudioListener（表现为对局中突然没有声音）。
        if (IsInLobbyScene() && _overviewCamera != null)
        {
            _overviewCamera.tag = "MainCamera";
            RuntimeUiFactory.SetCameraActive(_overviewCamera, true);
        }

        UI.Presenters.FactionSelectionPresenter.Show();
    }

    /// <summary>当前是否还在大厅（单机练习）场景。俯视相机只在大厅场景有意义。</summary>
    static bool IsInLobbyScene() =>
        SceneManager.GetActiveScene().name.Equals(GameScenes.OfflinePractice);

    void HideFactionSelect()
    {
        if (FactionSelectionPanel.Instance != null)
        {
            FactionSelectionPanel.Instance.ShowUI(false);
        }

        if (offlineFactionUi != null)
        {
            offlineFactionUi.ResetVisuals();
            offlineFactionUi.gameObject.SetActive(false);
        }
    }

    /// <summary>选完阵营后才真正开始操作角色。</summary>
    public static void ReleaseGameplay()
    {
        GameplayGate.ReleaseAll();
    }

    void OnStatusChanged(string message)
    {
        if (_statusText != null)
        {
            _statusText.text = message;
        }
    }
}
