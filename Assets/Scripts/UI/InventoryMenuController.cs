using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SilentWorld.UI
{
    using SilentWorld.Core;
    using SilentWorld.Interaction;
    using SilentWorld.Player;
    using SilentWorld.Sonar;

    /// <summary>
    /// Survival-horror grid Inventory Menu ([I] to toggle, [Q] to quick-heal).
    /// Renders square item slots with custom item icons and bottom-right "xN" stack counts.
    /// Collected items glow brightly; pending escape items appear dimmed; clicking the Health Potion slot heals +45 HP.
    /// </summary>
    [DisallowMultipleComponent]
    public class InventoryMenuController : MonoBehaviour
    {
        public static InventoryMenuController Instance { get; private set; }
        public static bool IsOpen { get; private set; } = false;

        [Header("Healing Potion Settings")]
        [SerializeField] private float potionHealAmount = 45f;

        private PlayerInventory playerInventory;
        private PlayerHealth playerHealth;
        private PlayerInteractor playerInteractor;
        private SimpleFirstPersonController playerController;

        private GameObject menuRoot;
        private Text hpChipText;
        private Text footerHintText;

        private AudioSource uiAudioSource;
        private AudioClip healChimeClip;
        private Font uiFont;

        private readonly List<Texture2D> generatedIcons = new List<Texture2D>();
        private readonly List<SlotView> slots = new List<SlotView>();

        private enum IconKind { None, Potion, Key, WestCrest, EastCrest, VaultCrest, Journal }

        private sealed class SlotView
        {
            public string ItemId;
            public string ItemName;
            public string PendingHint;
            public bool IsPotion;
            public Image BgImage;
            public Outline BorderOutline;
            public RawImage IconImage;
            public Text CountText;
            public Text NameTagText;
            public Button Button;
        }

        private static readonly Vector3[] MansionPotionSpawns = new Vector3[]
        {
            new Vector3(-9.2f, 3.85f, 1.8f),   // Upper Bedroom
            new Vector3(-4.2f, 0.45f, 4.5f),   // Central Foyer
            new Vector3(11.5f, 0.45f, 10.5f),  // Dining Room
            new Vector3(13.2f, 0.45f, 21.8f),  // Kitchen Pantry
            new Vector3(10.5f, -3.35f, 18.5f)  // Basement Boiler Room
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            IsOpen = false;
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            IsOpen = false;

            EnsureEventSystem();
            BuildGridInventoryUI();
            InitHealAudio();
        }

        private void Start()
        {
            playerInventory = FindFirstObjectByType<PlayerInventory>();
            playerHealth = FindFirstObjectByType<PlayerHealth>();
            playerInteractor = FindFirstObjectByType<PlayerInteractor>();
            playerController = FindFirstObjectByType<SimpleFirstPersonController>();

            if (playerInventory != null)
            {
                playerInventory.OnItemAdded += HandleInventoryUpdated;
                playerInventory.OnPotionCountChanged += HandlePotionCountChanged;
            }
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged += HandleHealthChanged;
            }

            SpawnMansionPotions();
            SetMenuOpen(false, restoreCursor: false);
            RefreshSlots();
        }

        private void OnDestroy()
        {
            IsOpen = false;
            if (Instance == this) Instance = null;

            if (playerInventory != null)
            {
                playerInventory.OnItemAdded -= HandleInventoryUpdated;
                playerInventory.OnPotionCountChanged -= HandlePotionCountChanged;
            }
            if (playerHealth != null)
            {
                playerHealth.OnHealthChanged -= HandleHealthChanged;
            }
            if (healChimeClip != null)
            {
                Destroy(healChimeClip);
                healChimeClip = null;
            }
            for (int i = 0; i < generatedIcons.Count; i++)
            {
                if (generatedIcons[i] != null) Destroy(generatedIcons[i]);
            }
            generatedIcons.Clear();
        }

        private void Update()
        {
            if (Keyboard.current == null) return;
            if (GameManager.Instance != null && GameManager.Instance.GameEnded)
            {
                if (IsOpen) CloseInventory();
                return;
            }

            if (Keyboard.current.iKey.wasPressedThisFrame && !PauseMenuController.IsPaused && !SurvivalJournalUIController.IsOpen)
            {
                if (IsOpen) CloseInventory();
                else OpenInventory();
                return;
            }

            if (!IsOpen && !PauseMenuController.IsPaused && !SurvivalJournalUIController.IsOpen && Time.timeScale > 0f && Keyboard.current.qKey.wasPressedThisFrame)
            {
                UseHealthPotion();
            }
        }

        public void OpenInventory()
        {
            if (IsOpen || PauseMenuController.IsPaused) return;
            SetMenuOpen(true, restoreCursor: true);
            RefreshSlots();
        }

        public void CloseInventory()
        {
            if (!IsOpen) return;
            SetMenuOpen(false, restoreCursor: true);
        }

        private void SetMenuOpen(bool open, bool restoreCursor)
        {
            IsOpen = open;
            if (menuRoot != null) menuRoot.SetActive(open);

            if (open)
            {
                Time.timeScale = 0f;
                if (playerController != null) playerController.SetCursorLock(false);
                else
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            }
            else if (restoreCursor)
            {
                Time.timeScale = 1f;
                if (playerController != null) playerController.SetCursorLock(true);
                else
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        public void UseHealthPotion()
        {
            if (playerInventory == null) playerInventory = FindFirstObjectByType<PlayerInventory>();
            if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
            if (playerInventory == null || playerHealth == null) return;

            bool used = playerInventory.TryConsumePotion(playerHealth, potionHealAmount, out string feedback);
            if (used) PlayHealChime();

            if (footerHintText != null)
            {
                footerHintText.text = feedback;
                footerHintText.color = used ? HexColor("#34D399") : HexColor("#FBBF24");
            }
            if (playerInteractor != null)
            {
                playerInteractor.ShowFeedback(feedback, 2.0f);
            }

            RefreshSlots();
        }

        private void HandleInventoryUpdated(string itemId, string displayName) => RefreshSlots();
        private void HandlePotionCountChanged(int newCount) => RefreshSlots();
        private void HandleHealthChanged(float current, float max) => RefreshSlots();

        private void RefreshSlots()
        {
            if (menuRoot == null) return;

            float hp = playerHealth != null ? playerHealth.CurrentHealth : 100f;
            float maxHp = playerHealth != null ? playerHealth.MaxHealth : 100f;
            if (hpChipText != null)
            {
                hpChipText.text = $"HP {Mathf.CeilToInt(hp)}/{Mathf.RoundToInt(maxHp)}";
                hpChipText.color = (maxHp > 0f && hp / maxHp <= 0.30f) ? HexColor("#EF4444") : HexColor("#34D399");
            }

            for (int i = 0; i < slots.Count; i++)
            {
                SlotView slot = slots[i];
                if (string.IsNullOrEmpty(slot.ItemId))
                {
                    // Empty spare slot
                    slot.BgImage.color = new Color(0.03f, 0.045f, 0.07f, 0.72f);
                    slot.BorderOutline.effectColor = new Color(0.18f, 0.25f, 0.34f, 0.38f);
                    slot.IconImage.enabled = false;
                    slot.CountText.text = string.Empty;
                    slot.NameTagText.text = string.Empty;
                    continue;
                }

                int count = 0;
                if (playerInventory != null)
                {
                    count = slot.IsPotion
                        ? playerInventory.HealthPotionCount
                        : (playerInventory.HasItem(slot.ItemId) ? 1 : 0);
                }

                bool hasItem = count > 0;
                slot.IconImage.enabled = true;
                slot.CountText.text = $"x{count}";
                slot.NameTagText.text = slot.ItemName;

                if (hasItem)
                {
                    Color accent = slot.IsPotion ? HexColor("#34D399") : HexColor("#38BDF8");
                    slot.BgImage.color = slot.IsPotion
                        ? new Color(0.04f, 0.14f, 0.11f, 0.96f)
                        : new Color(0.04f, 0.11f, 0.17f, 0.96f);
                    slot.BorderOutline.effectColor = new Color(accent.r, accent.g, accent.b, 0.92f);
                    slot.IconImage.color = Color.white;
                    slot.CountText.color = Color.white;
                    slot.NameTagText.color = HexColor("#E2E8F0");
                }
                else
                {
                    // Pending / empty stack — dimmed silhouette with x0
                    slot.BgImage.color = new Color(0.035f, 0.048f, 0.072f, 0.86f);
                    slot.BorderOutline.effectColor = new Color(0.28f, 0.36f, 0.48f, 0.42f);
                    slot.IconImage.color = new Color(0.35f, 0.42f, 0.52f, 0.36f);
                    slot.CountText.color = new Color(0.55f, 0.62f, 0.72f, 0.55f);
                    slot.NameTagText.color = new Color(0.55f, 0.62f, 0.72f, 0.65f);
                }
            }
        }

        private void OnSlotClicked(SlotView slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.ItemId)) return;

            if (slot.IsPotion)
            {
                UseHealthPotion();
                return;
            }

            if (slot.ItemId == PlayerInventory.ItemSurvivalJournal)
            {
                bool hasJournal = playerInventory != null && playerInventory.HasItem(PlayerInventory.ItemSurvivalJournal);
                if (hasJournal && SurvivalJournalUIController.Instance != null)
                {
                    CloseInventory();
                    SurvivalJournalUIController.Instance.OpenJournal();
                    return;
                }
            }

            bool collected = playerInventory != null && playerInventory.HasItem(slot.ItemId);
            if (footerHintText != null)
            {
                footerHintText.text = collected
                    ? $"{slot.ItemName} — Collected"
                    : $"{slot.ItemName} — Pending ({slot.PendingHint})";
                footerHintText.color = collected ? HexColor("#34D399") : HexColor("#38BDF8");
            }
        }

        private void BuildGridInventoryUI()
        {
            uiFont = GetValidFont();

            GameObject canvasGo = new GameObject("Inventory_Canvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 240;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Subtle dark backdrop
            menuRoot = CreatePanel("Inventory_Root", canvasGo.transform, new Color(0.015f, 0.022f, 0.035f, 0.76f));
            StretchFull(menuRoot.GetComponent<RectTransform>());

            // Compact centered inventory frame
            GameObject frame = CreatePanel("Inventory_Frame", menuRoot.transform, new Color(0.03f, 0.045f, 0.072f, 0.96f));
            RectTransform frameRt = frame.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.anchoredPosition = Vector2.zero;
            frameRt.sizeDelta = new Vector2(790f, 490f);
            AddOutline(frame, new Color(0.22f, 0.74f, 0.97f, 0.72f), 2f);

            // Minimal top bar: INVENTORY + HP chip + [X]
            CreateText("Title", frame.transform, "INVENTORY", 26, FontStyle.Bold, HexColor("#F8FAFC"),
                TextAnchor.MiddleLeft, new Vector2(-215f, 200f), new Vector2(280f, 38f));

            hpChipText = CreateText("HPChip", frame.transform, "HP 100/100", 18, FontStyle.Bold, HexColor("#34D399"),
                TextAnchor.MiddleRight, new Vector2(180f, 200f), new Vector2(180f, 34f));

            GameObject closeGo = CreatePanel("CloseBtn", frame.transform, HexColor("#0E1724"));
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0.5f);
            closeRt.anchorMax = new Vector2(0.5f, 0.5f);
            closeRt.anchoredPosition = new Vector2(335f, 200f);
            closeRt.sizeDelta = new Vector2(42f, 36f);
            AddOutline(closeGo, new Color(0.22f, 0.74f, 0.97f, 0.6f), 1.5f);
            Button closeBtn = closeGo.AddComponent<Button>();
            closeBtn.onClick.AddListener(CloseInventory);
            Text closeTxt = CreateText("X", closeGo.transform, "X", 18, FontStyle.Bold, HexColor("#E2E8F0"), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(42f, 36f));
            StretchFull(closeTxt.GetComponent<RectTransform>());

            // 2 rows x 4 columns = 8 square item boxes (156x156 each)
            var defs = new (string id, string label, string hint, IconKind icon, bool isPotion)[]
            {
                (PlayerInventory.ItemHealthPotion, "POTION", "Click to heal +45 HP", IconKind.Potion, true),
                (GameManager.ItemBedroomKey, "KEY", "Upper Bedroom", IconKind.Key, false),
                (GameManager.ItemWestCrest, "WEST CREST", "Foyer Clock / Safe", IconKind.WestCrest, false),
                (GameManager.ItemEastCrest, "EAST CREST", "Lounge Piano", IconKind.EastCrest, false),
                (GameManager.ItemFinalRelic, "VAULT CREST", "Boiler → Vault", IconKind.VaultCrest, false),
                (PlayerInventory.ItemSurvivalJournal, "JOURNAL", "Read note near Bedroom Key", IconKind.Journal, false),
                (null, "", "", IconKind.None, false),
                (null, "", "", IconKind.None, false),
            };

            const float cellSize = 156f;
            const float spacing = 20f;
            float startX = -((4 * cellSize + 3 * spacing) * 0.5f) + (cellSize * 0.5f);
            float rowTopY = 82f;
            float rowBotY = rowTopY - cellSize - spacing;

            for (int i = 0; i < defs.Length; i++)
            {
                int col = i % 4;
                int row = i / 4;
                Vector2 pos = new Vector2(startX + col * (cellSize + spacing), row == 0 ? rowTopY : rowBotY);

                SlotView slot = CreateSlotBox(frame.transform, pos, cellSize, defs[i].id, defs[i].label, defs[i].hint, defs[i].icon, defs[i].isPotion);
                slots.Add(slot);
            }

            // Minimal 1-line footer hint (no bulky text box)
            footerHintText = CreateText("FooterHint", frame.transform, "Click Potion box to heal (+45 HP)  •  Dimmed slots = Pending to escape  •  [I] Close", 15, FontStyle.Normal, HexColor("#94A3B8"),
                TextAnchor.MiddleCenter, new Vector2(0f, -206f), new Vector2(730f, 30f));
        }

        private SlotView CreateSlotBox(Transform parent, Vector2 pos, float size, string itemId, string label, string hint, IconKind iconKind, bool isPotion)
        {
            GameObject box = CreatePanel($"Slot_{ (string.IsNullOrEmpty(itemId) ? "Empty" : itemId) }", parent, new Color(0.04f, 0.06f, 0.09f, 0.92f));
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);

            Outline border = AddOutline(box, new Color(0.22f, 0.74f, 0.97f, 0.5f), 2f);

            Button btn = box.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.28f, 1.35f, 1f);
            cb.pressedColor = new Color(0.84f, 0.90f, 0.95f, 1f);
            btn.colors = cb;

            // Centered item icon
            GameObject iconGo = new GameObject("Icon", typeof(RectTransform));
            iconGo.transform.SetParent(box.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 8f);
            iconRt.sizeDelta = new Vector2(88f, 88f);
            RawImage iconImg = iconGo.AddComponent<RawImage>();
            iconImg.raycastTarget = false;
            if (iconKind != IconKind.None)
            {
                Texture2D tex = BuildProceduralIcon(iconKind);
                generatedIcons.Add(tex);
                iconImg.texture = tex;
            }
            else
            {
                iconImg.enabled = false;
            }

            // Small item label at top-left
            Text nameTag = CreateText("NameTag", box.transform, label, 12, FontStyle.Bold, HexColor("#CBD5E1"),
                TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(size - 16f, size - 14f));
            RectTransform ntRt = nameTag.GetComponent<RectTransform>();
            ntRt.anchorMin = Vector2.zero;
            ntRt.anchorMax = Vector2.one;
            ntRt.offsetMin = new Vector2(10f, 8f);
            ntRt.offsetMax = new Vector2(-10f, -8f);

            // Crisp "xN" badge anchored to bottom-right of the box
            Text countTxt = CreateText("CountBadge", box.transform, "", 22, FontStyle.Bold, Color.white,
                TextAnchor.LowerRight, Vector2.zero, new Vector2(size - 16f, 34f));
            RectTransform cRt = countTxt.GetComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.one;
            cRt.offsetMin = new Vector2(8f, 8f);
            cRt.offsetMax = new Vector2(-10f, -8f);
            Shadow countShadow = countTxt.gameObject.AddComponent<Shadow>();
            countShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            countShadow.effectDistance = new Vector2(1.5f, -1.5f);

            SlotView view = new SlotView
            {
                ItemId = itemId,
                ItemName = label,
                PendingHint = hint,
                IsPotion = isPotion,
                BgImage = box.GetComponent<Image>(),
                BorderOutline = border,
                IconImage = iconImg,
                CountText = countTxt,
                NameTagText = nameTag,
                Button = btn
            };

            btn.onClick.AddListener(() => OnSlotClicked(view));
            return view;
        }

        private static Texture2D BuildProceduralIcon(IconKind kind)
        {
            const int S = 64;
            Texture2D tex = new Texture2D(S, S, TextureFormat.RGBA32, false)
            {
                name = $"InvIcon_{kind}",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            Color32[] px = new Color32[S * S];
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < px.Length; i++) px[i] = clear;

            void SetPx(int x, int y, Color32 c)
            {
                if (x >= 0 && x < S && y >= 0 && y < S) px[y * S + x] = c;
            }
            void FillCircle(float cx, float cy, float r, Color32 c)
            {
                float r2 = r * r;
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r2) SetPx(x, y, c);
            }
            void FillRect(int x0, int y0, int x1, int y1, Color32 c)
            {
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++) SetPx(x, y, c);
            }

            if (kind == IconKind.Potion)
            {
                Color32 glass = new Color32(160, 235, 225, 220);
                Color32 liquid = new Color32(34, 211, 138, 255);
                Color32 highlight = new Color32(210, 255, 240, 230);
                Color32 cork = new Color32(190, 140, 88, 255);
                FillCircle(32, 24, 18, glass);
                FillCircle(32, 22, 15, liquid);
                FillRect(26, 38, 38, 50, glass);
                FillRect(24, 49, 40, 53, glass);
                FillRect(27, 53, 37, 58, cork);
                FillCircle(25, 26, 4, highlight);
            }
            else if (kind == IconKind.Key)
            {
                Color32 gold = new Color32(250, 204, 85, 255);
                Color32 dark = new Color32(20, 28, 40, 0);
                FillCircle(20, 42, 12, gold);
                FillCircle(20, 42, 6, dark);
                FillRect(28, 39, 54, 45, gold);
                FillRect(42, 30, 46, 39, gold);
                FillRect(50, 28, 54, 39, gold);
            }
            else if (kind == IconKind.WestCrest || kind == IconKind.EastCrest || kind == IconKind.VaultCrest)
            {
                Color32 rim = kind == IconKind.VaultCrest ? new Color32(250, 204, 85, 255) : new Color32(56, 189, 248, 255);
                Color32 core = kind == IconKind.EastCrest ? new Color32(34, 211, 238, 255) : new Color32(20, 55, 86, 255);
                Color32 inner = kind == IconKind.VaultCrest ? new Color32(254, 240, 138, 255) : new Color32(186, 230, 253, 255);

                // Shield / diamond crest silhouette
                for (int y = 8; y <= 54; y++)
                {
                    float halfW = y < 28 ? (y - 6) * 0.95f : 21f;
                    int x0 = Mathf.RoundToInt(32 - halfW);
                    int x1 = Mathf.RoundToInt(32 + halfW);
                    for (int x = x0; x <= x1; x++)
                    {
                        bool isBorder = (x <= x0 + 2 || x >= x1 - 2 || y >= 52 || y <= 11);
                        SetPx(x, y, isBorder ? rim : core);
                    }
                }
                // Center emblem shape
                if (kind == IconKind.WestCrest)
                {
                    FillCircle(32, 34, 9, inner);
                    FillCircle(32, 34, 4, core);
                }
                else if (kind == IconKind.EastCrest)
                {
                    FillRect(22, 24, 26, 44, inner);
                    FillRect(30, 20, 34, 44, inner);
                    FillRect(38, 24, 42, 44, inner);
                }
                else
                {
                    // Master star/crown emblem
                    FillCircle(32, 34, 10, inner);
                    FillRect(20, 32, 44, 36, inner);
                    FillRect(30, 22, 34, 46, inner);
                }
            }
            else if (kind == IconKind.Journal)
            {
                // Dark leather cover + open parchment pages + cyan bookmark ribbon
                Color32 cover = new Color32(46, 36, 32, 255);
                Color32 page = new Color32(218, 206, 184, 255);
                Color32 spine = new Color32(22, 18, 16, 255);
                Color32 ink = new Color32(72, 64, 56, 220);
                Color32 ribbon = new Color32(56, 189, 248, 255);
                FillRect(8, 14, 56, 52, cover);
                FillRect(11, 17, 30, 49, page);
                FillRect(34, 17, 53, 49, page);
                FillRect(31, 15, 33, 51, spine);
                FillRect(15, 42, 26, 44, ink);
                FillRect(15, 35, 26, 37, ink);
                FillRect(15, 28, 24, 30, ink);
                FillRect(38, 42, 49, 44, ink);
                FillRect(38, 35, 49, 37, ink);
                FillRect(38, 28, 47, 30, ink);
                FillRect(31, 8, 34, 22, ribbon);
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        private void SpawnMansionPotions()
        {
            if (GameObject.Find("--- HEALTH POTIONS ---") != null) return;

            GameObject root = new GameObject("--- HEALTH POTIONS ---");
            Material bottleMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            bottleMat.color = new Color(0.06f, 0.32f, 0.22f, 1f);
            bottleMat.SetColor("_EmissionColor", new Color(0.05f, 0.55f, 0.35f, 1f));
            bottleMat.EnableKeyword("_EMISSION");

            for (int i = 0; i < MansionPotionSpawns.Length; i++)
            {
                GameObject potionGo = new GameObject($"HealthPotion_{i + 1}");
                potionGo.transform.SetParent(root.transform, false);
                potionGo.transform.position = MansionPotionSpawns[i];

                GameObject flask = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                flask.name = "FlaskBody";
                flask.transform.SetParent(potionGo.transform, false);
                flask.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
                flask.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                Collider flaskCol = flask.GetComponent<Collider>();
                if (flaskCol != null) Destroy(flaskCol);
                Renderer r = flask.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = bottleMat;

                GameObject neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                neck.name = "FlaskNeck";
                neck.transform.SetParent(potionGo.transform, false);
                neck.transform.localScale = new Vector3(0.09f, 0.08f, 0.09f);
                neck.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                Collider neckCol = neck.GetComponent<Collider>();
                if (neckCol != null) Destroy(neckCol);
                Renderer nr = neck.GetComponent<Renderer>();
                if (nr != null) nr.sharedMaterial = bottleMat;

                SphereCollider col = potionGo.AddComponent<SphereCollider>();
                col.radius = 0.42f;
                col.center = new Vector3(0f, 0.2f, 0f);
                col.isTrigger = true;

                SonarTarget st = potionGo.AddComponent<SonarTarget>();
                st.SetCategory(SonarCategory.ImportantItem, true);
                potionGo.AddComponent<SonarVisualEffect>();

                PickupItem pickup = potionGo.AddComponent<PickupItem>();
                pickup.Configure(
                    PlayerInventory.ItemHealthPotion,
                    "Health Potion (+45 HP)",
                    "Picked up Health Potion — Press [I] or [Q] to heal!",
                    SonarCategory.ImportantItem);
            }
        }

        private void EnsureEventSystem()
        {
            EventSystem es = EventSystem.current ?? FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem");
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void InitHealAudio()
        {
            uiAudioSource = gameObject.AddComponent<AudioSource>();
            uiAudioSource.spatialBlend = 0f;
            uiAudioSource.playOnAwake = false;
            uiAudioSource.ignoreListenerPause = true;

            const int sampleRate = 22050;
            const float dur = 0.75f;
            int total = Mathf.RoundToInt(sampleRate * dur);
            float[] data = new float[total];
            float[] freqs = { 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < total; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-t * 4.2f);
                float s = 0f;
                for (int n = 0; n < freqs.Length; n++)
                {
                    s += Mathf.Sin(2f * Mathf.PI * freqs[n] * t) * (0.28f / (n + 1));
                }
                data[i] = Mathf.Clamp(s * env, -0.9f, 0.9f);
            }
            healChimeClip = AudioClip.Create("SFX_PotionHeal", total, 1, sampleRate, false);
            healChimeClip.SetData(data, 0);
        }

        private void PlayHealChime()
        {
            if (uiAudioSource != null && healChimeClip != null)
            {
                uiAudioSource.PlayOneShot(healChimeClip, 0.75f);
            }
        }

        private GameObject CreatePanel(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, TextAnchor align, Vector2 pos, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Text t = go.AddComponent<Text>();
            t.font = uiFont;
            t.text = content;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Outline AddOutline(GameObject go, Color color, float thickness)
        {
            Outline o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(thickness, -thickness);
            return o;
        }

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.black;
        }

        private static Font GetValidFont()
        {
            Font font = null;
            try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (font == null)
            {
                Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
                if (fonts != null && fonts.Length > 0) font = fonts[0];
            }
            return font;
        }
    }
}
