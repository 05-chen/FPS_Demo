using Core;
using UI.Runtime;
using UnityEngine;
using UnityEngine.UI;
using World;

namespace UI
{
    /// <summary>
    /// 《人间地狱》风格顶栏：正中倒计时 + 按地图顺序排列的战区链条（锁头 / 双色填充 / 徽章）。
    /// </summary>
    public class SectorHUDUI : MonoBehaviour
    {
        static int _cacheVersion;

        static readonly string[] LegacyChildNames =
        {
            "RedBar", "BlueBar", "PointNameText", "OwnerText", "SectorStrip", "MatchTimer", "CaptureTrend"
        };

        [Header("阵营颜色")]
        [SerializeField] Color redFillColor = new Color(0.80f, 0.27f, 0.13f, 1f);
        [SerializeField] Color blueFillColor = new Color(0.00f, 0.53f, 1.00f, 1f);
        [SerializeField] Color grayFillColor = new Color(0.38f, 0.38f, 0.40f, 1f);
        [SerializeField] Color lockOverlayColor = new Color(0.05f, 0.07f, 0.10f, 0.88f);
        [SerializeField] Color lockIconColor = new Color(1f, 1f, 1f, 0.95f);

        Text _timerText;
        HudBlock[] _blocks;
        Config.MapConfig _map;
        SectorRuntimeSet _sectors;
        Transform _chain;
        Sprite _whiteSprite;
        int _seenVersion;
        int _displayedSeconds = -1;
        bool _dirty;

        sealed class HudBlock
        {
            public Image GrayFill;
            public Image BlueFill;
            public Image RedFill;
            public GameObject LockOverlay;
            public Image LockDimmer;
            public Text Badge;
        }

        void Awake()
        {
            HideLegacyChildren();
            BuildHeader();
        }

        void OnEnable()
        {
            _dirty = true;
            RefreshHud();
        }

        void OnDisable()
        {
            BindSectors(null);
        }

        void OnDestroy()
        {
            if (_whiteSprite != null)
                Destroy(_whiteSprite);
        }

        void LateUpdate() => RefreshHud();

        /// <summary>处理延迟生成和换图，合并同帧通知；首次绑定直接读取当前快照。</summary>
        void RefreshHud()
        {
            MatchGameManager match = MatchGameManager.Instance;
            bool ready = match != null && match.IsSpawned;
            Config.MapConfig map = ready ? match.Map : null;
            int count = map != null ? map.Count : 0;
            if (!ReferenceEquals(_map, map) || (_blocks?.Length ?? 0) != count)
                RebuildChain(map, count);

            BindSectors(ready ? match.Sectors : null);
            RefreshTimer(ready ? Mathf.Max(0, Mathf.CeilToInt(match.RemainingSeconds)) : -1);
            if (!_dirty && _seenVersion == _cacheVersion)
                return;

            _dirty = false;
            _seenVersion = _cacheVersion;
            for (int i = 0; i < count; i++)
                ApplyBlock(_blocks[i], _sectors?.Find(map.IdAt(i)));
        }

        void BindSectors(SectorRuntimeSet sectors)
        {
            if (ReferenceEquals(_sectors, sectors))
                return;

            if (_sectors != null)
                _sectors.Changed -= MarkDirty;
            _sectors = sectors;
            if (_sectors != null)
                _sectors.Changed += MarkDirty;
            _dirty = true;
        }

        void MarkDirty() => _dirty = true;

        void HideLegacyChildren()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                for (int n = 0; n < LegacyChildNames.Length; n++)
                {
                    if (child.name == LegacyChildNames[n])
                    {
                        child.gameObject.SetActive(false);
                        break;
                    }
                }
            }
        }

        void BuildHeader()
        {
            RectTransform root = transform as RectTransform;
            if (root != null)
            {
                root.anchorMin = new Vector2(0.5f, 1f);
                root.anchorMax = new Vector2(0.5f, 1f);
                root.pivot = new Vector2(0.5f, 1f);
                root.anchoredPosition = new Vector2(0f, -12f);
                root.sizeDelta = new Vector2(640f, 88f);
            }

            _whiteSprite = CreateWhiteSprite();
            _timerText = CreateTimer(GetHudFont());
        }

        void RebuildChain(Config.MapConfig map, int count)
        {
            if (_chain != null)
            {
                _chain.gameObject.SetActive(false);
                Destroy(_chain.gameObject);
            }

            _map = map;
            _dirty = true;
            _blocks = new HudBlock[count];
            if (count == 0)
                return;

            _chain = CreateChain();
            for (int i = 0; i < count; i++)
            {
                string badge = i < 26 ? ((char)('A' + i)).ToString() : (i + 1).ToString();
                _blocks[i] = CreateBlock(_chain, map.IdAt(i), badge, _timerText.font);
            }
            GameLog.Info("SectorHUD", $"已生成 {count} 格战区链条");
        }

        Text CreateTimer(Font font)
        {
            GameObject go = new GameObject("MatchTimerText", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, 28f);

            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = 22;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = "--:--";
            return text;
        }

        Transform CreateChain()
        {
            GameObject go = new GameObject("SectorChain", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(0f, 0f);
            rect.offsetMax = new Vector2(0f, -30f);

            HorizontalLayoutGroup layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = Mathf.Min(3f, 64f / _blocks.Length);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.padding = new RectOffset(0, 0, 0, 0);
            return go.transform;
        }

        HudBlock CreateBlock(Transform chain, string sectorId, string badge, Font font)
        {
            GameObject blockGo = new GameObject("Block_" + sectorId, typeof(RectTransform));
            blockGo.transform.SetParent(chain, false);
            blockGo.AddComponent<LayoutElement>().flexibleWidth = 1f;

            Image gray = CreateSolid(blockGo.transform, "GrayFill", grayFillColor);
            Image red = CreateFill(blockGo.transform, "RedFill", redFillColor, Image.OriginHorizontal.Left);
            Image blue = CreateFill(blockGo.transform, "BlueFill", blueFillColor, Image.OriginHorizontal.Right);

            GameObject overlayGo = new GameObject("LockOverlay", typeof(RectTransform));
            overlayGo.transform.SetParent(blockGo.transform, false);
            Stretch(overlayGo.GetComponent<RectTransform>());
            Image dimmer = overlayGo.AddComponent<Image>();
            dimmer.sprite = _whiteSprite;
            dimmer.color = Color.clear;
            dimmer.raycastTarget = false;
            dimmer.enabled = false;

            int availableWidth = Mathf.Max(1, 576 / _blocks.Length);
            Text lockText = CreateCenteredText(overlayGo.transform, "LockIcon", "锁", font, Mathf.Min(18, availableWidth));
            lockText.color = lockIconColor;

            int badgeSize = Mathf.Clamp(availableWidth / badge.Length, 1, 22);
            Text badgeText = CreateCenteredText(blockGo.transform, "BadgeIcon", badge, font, badgeSize);
            badgeText.fontStyle = FontStyle.Bold;

            return new HudBlock
            {
                GrayFill = gray,
                BlueFill = blue,
                RedFill = red,
                LockOverlay = overlayGo,
                LockDimmer = dimmer,
                Badge = badgeText
            };
        }

        Image CreateSolid(Transform parent, string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>());
            Image image = go.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = color;
            image.type = Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        Image CreateFill(Transform parent, string name, Color color, Image.OriginHorizontal origin)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>());
            Image image = go.AddComponent<Image>();
            image.sprite = _whiteSprite;
            image.color = color;
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)origin;
            image.fillAmount = 0f;
            image.raycastTarget = false;
            return image;
        }

        static Text CreateCenteredText(Transform parent, string name, string content, Font font, int size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Stretch(go.GetComponent<RectTransform>());
            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static Sprite CreateWhiteSprite()
        {
            Texture2D texture = Texture2D.whiteTexture;
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                4f);
        }

        static Font GetHudFont()
        {
            Font osFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "Arial" },
                22);
            return osFont != null ? osFont : RuntimeUiFactory.GetUiFont();
        }

        /// <summary>兼容开局和重载通知，让所有 HUD 在下一次刷新时重读快照。</summary>
        public static void InvalidateManagerCache() => _cacheVersion++;

        void RefreshTimer(int total)
        {
            if (_displayedSeconds == total)
                return;

            _displayedSeconds = total;
            if (total < 0)
            {
                _timerText.text = "--:--";
                return;
            }

            int hours = total / 3600;
            int minutes = total % 3600 / 60;
            int seconds = total % 60;
            _timerText.text = hours > 0
                ? hours + ":" + minutes.ToString("00") + ":" + seconds.ToString("00")
                : minutes.ToString("00") + ":" + seconds.ToString("00");
        }

        static void ApplyBlock(HudBlock block, SectorManager manager)
        {
            bool spawned = manager != null && manager.IsSpawned;
            TeamId owner = spawned ? manager.OwnerTeam.Value : TeamId.None;
            bool capturable = spawned && manager.IsCapturable;
            bool rearGuarded = spawned && manager.IsRearGuarded;
            bool isLocked = SectorCaptureRules.IsHudLocked(owner, capturable, rearGuarded);
            float progress = spawned ? manager.CaptureProgress.Value : 0f;
            bool hasBeenCaptured = spawned && manager.HasBeenCaptured.Value;
            bool hasBeenContested = spawned && manager.HasBeenContested.Value;
            int redCount = spawned ? manager.OccupantRedCount.Value : 0;
            int blueCount = spawned ? manager.OccupantBlueCount.Value : 0;
            SectorCaptureRules.ToHudBarFills(
                owner,
                progress,
                hasBeenCaptured,
                isLocked,
                hasBeenContested,
                redCount,
                blueCount,
                out float redFill,
                out float blueFill,
                out bool showGray);

            ApplyBarImages(block, redFill, blueFill, showGray);

            // 上锁只显示锁标，禁用深色遮罩，避免 D 等后方区残留未填满灰缝
            if (block.LockDimmer != null)
            {
                block.LockDimmer.enabled = false;
                block.LockDimmer.color = Color.clear;
            }

            block.LockOverlay.SetActive(isLocked);
            block.Badge.gameObject.SetActive(!isLocked);
        }

        /// <summary>
        /// 中立未完成占领时显示灰底和实际填充；已占领或争夺时显示从进度映射出的双色分界。
        /// </summary>
        static void ApplyBarImages(HudBlock block, float redFill, float blueFill, bool showGray)
        {
            block.GrayFill.gameObject.SetActive(showGray);
            if (showGray)
            {
                SetHorizontalFill(block.RedFill, Image.OriginHorizontal.Left, redFill);
                SetHorizontalFill(block.BlueFill, Image.OriginHorizontal.Right, blueFill);
                return;
            }

            // 已占领或争夺：用红底承载整格，再由蓝条从右侧覆盖到真实分界。
            block.RedFill.type = Image.Type.Simple;
            block.RedFill.fillAmount = 1f;
            block.RedFill.enabled = true;
            SetHorizontalFill(block.BlueFill, Image.OriginHorizontal.Right, blueFill);
        }

        static void SetHorizontalFill(Image image, Image.OriginHorizontal origin, float amount)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)origin;
            image.fillAmount = Mathf.Clamp01(amount);
            image.enabled = true;
        }
    }
}
