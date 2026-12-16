using System.Collections;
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
    /// Collectible world paper note placed near the starting room Bedroom Key.
    /// Prompt: "[F] Read Survival Notes". Permanently grants the Survival Journal and opens the open-book UI.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class JournalPaperPickup : MonoBehaviour, IInteractable
    {
        private bool collected = false;

        private void Awake()
        {
            SonarTarget target = GetComponent<SonarTarget>();
            if (target != null) target.SetCategory(SonarCategory.ImportantItem, true);
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            return collected ? string.Empty : "[F] Read Survival Notes";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (collected) return;
            collected = true;

            if (interactor != null && interactor.Inventory != null)
            {
                interactor.Inventory.AddItem(PlayerInventory.ItemSurvivalJournal, "Survival Journal");
            }

            if (interactor != null)
            {
                interactor.ShowFeedback("Collected Survival Journal — Press [J] or [Tab] anytime to read.", 3.0f);
            }

            gameObject.SetActive(false);

            if (SurvivalJournalUIController.Instance != null)
            {
                SurvivalJournalUIController.Instance.OnJournalCollectedAndOpen();
            }
        }
    }

    /// <summary>
    /// Dark-atmospheric two-page open-book Survival Journal UI with animated page-flip transitions,
    /// Previous/Next arrows, procedural paper page-flip SFX, subtle "[J] Survival Journal" HUD badge,
    /// and world paper note spawning near the Bedroom Key in the starting room.
    /// Built natively for Unity 6 New Input System (activeInputHandler: 1).
    /// </summary>
    [DisallowMultipleComponent]
    public class SurvivalJournalUIController : MonoBehaviour
    {
        public static SurvivalJournalUIController Instance { get; private set; }
        public static bool IsOpen { get; private set; } = false;

        private PlayerInventory playerInventory;
        private SimpleFirstPersonController playerController;

        private GameObject bookRoot;
        private GameObject hudHintPill;

        private Text leftTitleText;
        private Text leftBodyText;
        private Text leftPageNumText;

        private Text rightTitleText;
        private Text rightBodyText;
        private Text rightPageNumText;

        private Text spreadIndicatorText;
        private Button prevButton;
        private Button nextButton;
        private RectTransform flipLeafRt;
        private Image flipLeafImage;

        private AudioSource sfxSource;
        private AudioClip pageFlipClip;
        private Font uiFont;

        private int currentSpread = 0; // 0 = Spread 1 (Cover + Page 1 Controls), 1 = Spread 2 (Page 2 Survival Rules & Objective)
        private const int TotalSpreads = 2;
        private bool isFlipping = false;
        private bool journalCollected = false;

        private const string Spread0LeftTitle = "SILENT WORLD\nSURVIVAL JOURNAL";
        private const string Spread0LeftBody =
            "Field Notes — Found in the Upper Bedroom\n\n" +
            "\"If you are reading this, stay quiet.\n" +
            "The creatures inside this house are completely blind —\n" +
            "they cannot see you in the dark, but they hear\n" +
            "every careless footstep and sonar echo.\"\n\n" +
            "Turn the page to review your controls and\n" +
            "the rules that will keep you alive.\n\n" +
            "Use  [NEXT ▶]  or  [→]  to flip pages.";

        private const string Spread0RightTitle = "PAGE 1 — CONTROLS";
        private const string Spread0RightBody =
            "•  Move:  W  A  S  D  (slow & silent walk)\n\n" +
            "•  Look:  Mouse\n\n" +
            "•  Sprint:  Left Shift  (fast — emits loud footsteps!)\n\n" +
            "•  Pulse Sonar:  E  (reveals walls, doors, and dangers briefly)\n\n" +
            "•  Interact / Hide / Collect:  F\n\n" +
            "•  Toggle 1st / 3rd Person View:  C\n\n" +
            "•  Inventory / Heal Potion:  I  /  Q\n\n" +
            "•  Open / Close Journal:  J  (or Tab)";

        private const string Spread1LeftTitle = "PAGE 2 — SURVIVAL RULES & OBJECTIVE";
        private const string Spread1LeftBody =
            "1. Escape Objective:\n" +
            "Search the house, unlock and collect all 3 Chests, and find the code/items needed to unlock the Basement Door.\n\n" +
            "2. Use Sonar Wisely:\n" +
            "Sonar pulses reveal the layout in the dark, but the sound attracts nearby creatures — only pulse when necessary.\n\n" +
            "3. Watch Your Footsteps:\n" +
            "Normal walking (WASD) is slow and completely silent. Holding Left Shift to sprint emits loud footsteps that monsters hear!";

        private const string Spread1RightTitle = "SURVIVAL RULES (CONTINUED)";
        private const string Spread1RightBody =
            "4. Hide to Survive:\n" +
            "If you hear heavy footsteps or see red sonar silhouettes nearby, hide inside closets or under tables ([F]) and stay quiet until they pass.\n\n" +
            "5. Listen Carefully:\n" +
            "Rely on 3D spatial audio — footsteps, breathing, and door creaks tell you where threats are before you even see them.\n\n" +
            "────────────────────────────────\n" +
            "Tip: Check your Inventory ([I]) anytime to track collected items, pending crests, and Health Potions.";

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
            BuildJournalUI();
            InitPageFlipAudio();
        }

        private void Start()
        {
            playerInventory = FindFirstObjectByType<PlayerInventory>();
            playerController = FindFirstObjectByType<SimpleFirstPersonController>();

            if (playerInventory != null && playerInventory.HasItem(PlayerInventory.ItemSurvivalJournal))
            {
                journalCollected = true;
            }

            SpawnPaperNoteNearKey();
            ApplySpreadContent(0);
            SetJournalOpen(false, restoreCursor: false);
            UpdateHudHintVisibility();
        }

        private void OnDestroy()
        {
            IsOpen = false;
            if (Instance == this) Instance = null;
            if (pageFlipClip != null)
            {
                Destroy(pageFlipClip);
                pageFlipClip = null;
            }
        }

        private void Update()
        {
            if (Keyboard.current == null) return;
            if (GameManager.Instance != null && GameManager.Instance.GameEnded)
            {
                if (IsOpen) CloseJournal();
                if (hudHintPill != null) hudHintPill.SetActive(false);
                return;
            }

            UpdateHudHintVisibility();

            // [J] or [Tab] toggles Survival Journal once collected
            bool togglePressed = Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame;
            if (togglePressed && journalCollected && !PauseMenuController.IsPaused)
            {
                if (InventoryMenuController.IsOpen && InventoryMenuController.Instance != null)
                {
                    InventoryMenuController.Instance.CloseInventory();
                }

                if (IsOpen) CloseJournal();
                else OpenJournal();
                return;
            }

            if (IsOpen && !isFlipping)
            {
                if (Keyboard.current.rightArrowKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame)
                {
                    NextSpread();
                }
                else if (Keyboard.current.leftArrowKey.wasPressedThisFrame || Keyboard.current.aKey.wasPressedThisFrame)
                {
                    PreviousSpread();
                }
            }
        }

        public void OnJournalCollectedAndOpen()
        {
            journalCollected = true;
            currentSpread = 0;
            ApplySpreadContent(currentSpread);
            OpenJournal();
            PlayPageFlipSound();
        }

        public void OpenJournal()
        {
            if (IsOpen || PauseMenuController.IsPaused) return;
            if (InventoryMenuController.IsOpen && InventoryMenuController.Instance != null)
            {
                InventoryMenuController.Instance.CloseInventory();
            }
            ApplySpreadContent(currentSpread);
            SetJournalOpen(true, restoreCursor: true);
            PlayPageFlipSound();
        }

        public void CloseJournal()
        {
            if (!IsOpen) return;
            StopAllCoroutines();
            isFlipping = false;
            if (flipLeafRt != null) flipLeafRt.gameObject.SetActive(false);
            SetJournalOpen(false, restoreCursor: true);
            PlayPageFlipSound();
        }

        public void NextSpread()
        {
            if (isFlipping || currentSpread >= TotalSpreads - 1) return;
            StartCoroutine(AnimatePageFlip(currentSpread + 1, forward: true));
        }

        public void PreviousSpread()
        {
            if (isFlipping || currentSpread <= 0) return;
            StartCoroutine(AnimatePageFlip(currentSpread - 1, forward: false));
        }

        private IEnumerator AnimatePageFlip(int targetSpread, bool forward)
        {
            isFlipping = true;
            PlayPageFlipSound();

            if (flipLeafRt != null && flipLeafImage != null)
            {
                flipLeafRt.gameObject.SetActive(true);
                flipLeafRt.pivot = new Vector2(forward ? 0f : 1f, 0.5f);
                flipLeafRt.anchoredPosition = Vector2.zero;

                const float halfDur = 0.14f;
                float elapsed = 0f;

                // Fold page toward center spine
                while (elapsed < halfDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / halfDur);
                    float sx = Mathf.Lerp(1f, 0.02f, t * t);
                    flipLeafRt.localScale = new Vector3(forward ? sx : -sx, 1f, 1f);
                    flipLeafImage.color = Color.Lerp(new Color(0.11f, 0.14f, 0.19f, 0.96f), new Color(0.04f, 0.05f, 0.08f, 0.98f), t);
                    yield return null;
                }

                // Swap spread content at the spine midpoint
                currentSpread = targetSpread;
                ApplySpreadContent(currentSpread);

                // Unfold onto the opposite side
                flipLeafRt.pivot = new Vector2(forward ? 1f : 0f, 0.5f);
                elapsed = 0f;
                while (elapsed < halfDur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / halfDur);
                    float sx = Mathf.Lerp(0.02f, 1f, 1f - (1f - t) * (1f - t));
                    flipLeafRt.localScale = new Vector3(forward ? sx : -sx, 1f, 1f);
                    flipLeafImage.color = Color.Lerp(new Color(0.04f, 0.05f, 0.08f, 0.98f), new Color(0.11f, 0.14f, 0.19f, 0.96f), t);
                    yield return null;
                }

                flipLeafRt.localScale = Vector3.one;
                flipLeafRt.gameObject.SetActive(false);
            }
            else
            {
                currentSpread = targetSpread;
                ApplySpreadContent(currentSpread);
            }

            isFlipping = false;
        }

        private void ApplySpreadContent(int spreadIndex)
        {
            if (spreadIndex == 0)
            {
                if (leftTitleText != null) leftTitleText.text = Spread0LeftTitle;
                if (leftBodyText != null) leftBodyText.text = Spread0LeftBody;
                if (leftPageNumText != null) leftPageNumText.text = "I";

                if (rightTitleText != null) rightTitleText.text = Spread0RightTitle;
                if (rightBodyText != null) rightBodyText.text = Spread0RightBody;
                if (rightPageNumText != null) rightPageNumText.text = "1";
            }
            else
            {
                if (leftTitleText != null) leftTitleText.text = Spread1LeftTitle;
                if (leftBodyText != null) leftBodyText.text = Spread1LeftBody;
                if (leftPageNumText != null) leftPageNumText.text = "2";

                if (rightTitleText != null) rightTitleText.text = Spread1RightTitle;
                if (rightBodyText != null) rightBodyText.text = Spread1RightBody;
                if (rightPageNumText != null) rightPageNumText.text = "3";
            }

            if (spreadIndicatorText != null)
            {
                spreadIndicatorText.text = spreadIndex == 0
                    ? "PAGE 1 OF 2  —  CONTROLS"
                    : "PAGE 2 OF 2  —  SURVIVAL RULES & OBJECTIVE";
            }

            if (prevButton != null) prevButton.interactable = spreadIndex > 0;
            if (nextButton != null) nextButton.interactable = spreadIndex < TotalSpreads - 1;
        }

        private void SetJournalOpen(bool open, bool restoreCursor)
        {
            IsOpen = open;
            if (bookRoot != null) bookRoot.SetActive(open);
            UpdateHudHintVisibility();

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

        private void UpdateHudHintVisibility()
        {
            if (hudHintPill == null) return;
            bool shouldShow = journalCollected && !IsOpen && !PauseMenuController.IsPaused && !InventoryMenuController.IsOpen;
            if (hudHintPill.activeSelf != shouldShow)
            {
                hudHintPill.SetActive(shouldShow);
            }
        }

        private void SpawnPaperNoteNearKey()
        {
            if (journalCollected) return;
            if (GameObject.Find("SurvivalNotes_PaperPickup") != null) return;

            // Find the Bedroom Key pickup in the starting room so the paper note sits right beside it
            Vector3 spawnPos = new Vector3(-8.4f, 3.88f, 2.35f);
            PickupItem[] pickups = FindObjectsByType<PickupItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < pickups.Length; i++)
            {
                PickupItem p = pickups[i];
                if (p == null) continue;
                string nm = p.gameObject.name.ToLowerInvariant();
                if (nm.Contains("bedroom") || nm.Contains("key"))
                {
                    spawnPos = p.transform.position + new Vector3(0.45f, 0.02f, 0.16f);
                    break;
                }
            }

            GameObject noteGo = new GameObject("SurvivalNotes_PaperPickup");
            noteGo.transform.position = spawnPos;
            noteGo.transform.rotation = Quaternion.Euler(0f, 16f, 0f);

            // Slightly glowing aged parchment sheet
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material paperMat = new Material(litShader);
            paperMat.color = new Color(0.84f, 0.78f, 0.66f, 1f);
            paperMat.SetColor("_EmissionColor", new Color(0.24f, 0.34f, 0.38f, 1f));
            paperMat.EnableKeyword("_EMISSION");

            GameObject sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "PaperSheet";
            sheet.transform.SetParent(noteGo.transform, false);
            sheet.transform.localScale = new Vector3(0.28f, 0.012f, 0.38f);
            Collider sheetCol = sheet.GetComponent<Collider>();
            if (sheetCol != null) Destroy(sheetCol);
            Renderer sr = sheet.GetComponent<Renderer>();
            if (sr != null) sr.sharedMaterial = paperMat;

            // Subtle ink text lines on the paper surface
            Material inkMat = new Material(litShader);
            inkMat.color = new Color(0.10f, 0.12f, 0.15f, 1f);
            for (int line = 0; line < 4; line++)
            {
                GameObject ink = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ink.name = $"InkLine_{line}";
                ink.transform.SetParent(noteGo.transform, false);
                ink.transform.localPosition = new Vector3(0f, 0.008f, 0.10f - line * 0.065f);
                ink.transform.localScale = new Vector3(line == 0 ? 0.16f : 0.21f, 0.004f, 0.014f);
                Collider ic = ink.GetComponent<Collider>();
                if (ic != null) Destroy(ic);
                Renderer ir = ink.GetComponent<Renderer>();
                if (ir != null) ir.sharedMaterial = inkMat;
            }

            // Generous interaction trigger collider
            BoxCollider col = noteGo.AddComponent<BoxCollider>();
            col.size = new Vector3(0.55f, 0.35f, 0.55f);
            col.center = new Vector3(0f, 0.12f, 0f);
            col.isTrigger = true;

            SonarTarget st = noteGo.AddComponent<SonarTarget>();
            st.SetCategory(SonarCategory.ImportantItem, true);
            noteGo.AddComponent<SonarVisualEffect>();
            noteGo.AddComponent<JournalPaperPickup>();
        }

        private void InitPageFlipAudio()
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.spatialBlend = 0f;
            sfxSource.playOnAwake = false;
            sfxSource.ignoreListenerPause = true;

            // Procedural crisp paper rustle / page-turn SFX (band-shaped filtered noise sweep)
            const int sampleRate = 22050;
            const float dur = 0.24f;
            int total = Mathf.RoundToInt(sampleRate * dur);
            float[] data = new float[total];
            uint seed = 0x51A7F3u;
            float lp = 0f;
            float hpPrev = 0f;

            for (int i = 0; i < total; i++)
            {
                float t = (float)i / sampleRate;
                float u = t / dur;
                float env = Mathf.Sin(Mathf.PI * u) * (0.65f + 0.35f * Mathf.Sin(Mathf.PI * u * 3f));

                seed = seed * 1664525u + 1013904223u;
                float white = ((seed & 0xFFFFu) / 32768f) - 1f;

                lp += 0.32f * (white - lp);
                float crisp = lp - hpPrev * 0.78f;
                hpPrev = lp;

                data[i] = Mathf.Clamp(crisp * env * 0.75f, -0.9f, 0.9f);
            }

            pageFlipClip = AudioClip.Create("SFX_JournalPageFlip", total, 1, sampleRate, false);
            pageFlipClip.SetData(data, 0);
        }

        private void PlayPageFlipSound()
        {
            if (sfxSource != null && pageFlipClip != null)
            {
                sfxSource.pitch = Random.Range(0.94f, 1.07f);
                sfxSource.PlayOneShot(pageFlipClip, 0.72f);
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

        private void BuildJournalUI()
        {
            uiFont = GetValidFont();

            GameObject canvasGo = new GameObject("SurvivalJournal_Canvas");
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 245;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // 1. Subtle persistent HUD hint pill (top-left, visible only once Journal is collected)
            hudHintPill = CreatePanel("JournalHint_Pill", canvasGo.transform, new Color(0.03f, 0.05f, 0.085f, 0.82f));
            RectTransform pillRt = hudHintPill.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0f, 1f);
            pillRt.anchorMax = new Vector2(0f, 1f);
            pillRt.pivot = new Vector2(0f, 1f);
            pillRt.anchoredPosition = new Vector2(22f, -22f);
            pillRt.sizeDelta = new Vector2(246f, 38f);
            AddOutline(hudHintPill, new Color(0.22f, 0.74f, 0.97f, 0.55f), 1.4f);
            hudHintPill.GetComponent<Image>().raycastTarget = false;

            Text pillTxt = CreateText("JournalHint_Text", hudHintPill.transform, "[J]  SURVIVAL JOURNAL", 15, FontStyle.Bold,
                HexColor("#E2E8F0"), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(236f, 32f));
            StretchFull(pillTxt.GetComponent<RectTransform>());
            hudHintPill.SetActive(false);

            // 2. Fullscreen dim backdrop for Open Book UI
            bookRoot = CreatePanel("SurvivalJournal_Root", canvasGo.transform, new Color(0.012f, 0.018f, 0.028f, 0.86f));
            StretchFull(bookRoot.GetComponent<RectTransform>());

            // Leather hardcover outer board
            GameObject cover = CreatePanel("Book_Hardcover", bookRoot.transform, HexColor("#151110"));
            RectTransform coverRt = cover.GetComponent<RectTransform>();
            coverRt.anchorMin = new Vector2(0.5f, 0.5f);
            coverRt.anchorMax = new Vector2(0.5f, 0.5f);
            coverRt.anchoredPosition = new Vector2(0f, 12f);
            coverRt.sizeDelta = new Vector2(1180f, 700f);
            AddOutline(cover, new Color(0.22f, 0.74f, 0.97f, 0.58f), 2.5f);

            // Left Page (dark atmospheric parchment)
            GameObject leftPage = CreatePanel("Book_LeftPage", cover.transform, HexColor("#0E141D"));
            RectTransform leftRt = leftPage.GetComponent<RectTransform>();
            leftRt.anchorMin = new Vector2(0.5f, 0.5f);
            leftRt.anchorMax = new Vector2(0.5f, 0.5f);
            leftRt.anchoredPosition = new Vector2(-280f, 0f);
            leftRt.sizeDelta = new Vector2(548f, 656f);
            AddOutline(leftPage, new Color(0.28f, 0.36f, 0.46f, 0.45f), 1.5f);

            leftTitleText = CreateText("LeftTitle", leftPage.transform, "", 24, FontStyle.Bold, HexColor("#38BDF8"),
                TextAnchor.UpperLeft, new Vector2(0f, 250f), new Vector2(468f, 76f));
            leftBodyText = CreateText("LeftBody", leftPage.transform, "", 19, FontStyle.Normal, HexColor("#DCE4EE"),
                TextAnchor.UpperLeft, new Vector2(0f, -24f), new Vector2(468f, 470f));
            leftBodyText.lineSpacing = 1.22f;
            leftPageNumText = CreateText("LeftPageNum", leftPage.transform, "I", 15, FontStyle.Bold, HexColor("#64748B"),
                TextAnchor.MiddleCenter, new Vector2(0f, -296f), new Vector2(100f, 26f));

            // Right Page (dark atmospheric parchment)
            GameObject rightPage = CreatePanel("Book_RightPage", cover.transform, HexColor("#101722"));
            RectTransform rightRt = rightPage.GetComponent<RectTransform>();
            rightRt.anchorMin = new Vector2(0.5f, 0.5f);
            rightRt.anchorMax = new Vector2(0.5f, 0.5f);
            rightRt.anchoredPosition = new Vector2(280f, 0f);
            rightRt.sizeDelta = new Vector2(548f, 656f);
            AddOutline(rightPage, new Color(0.28f, 0.36f, 0.46f, 0.45f), 1.5f);

            rightTitleText = CreateText("RightTitle", rightPage.transform, "", 24, FontStyle.Bold, HexColor("#38BDF8"),
                TextAnchor.UpperLeft, new Vector2(0f, 250f), new Vector2(468f, 76f));
            rightBodyText = CreateText("RightBody", rightPage.transform, "", 19, FontStyle.Normal, HexColor("#DCE4EE"),
                TextAnchor.UpperLeft, new Vector2(0f, -24f), new Vector2(468f, 470f));
            rightBodyText.lineSpacing = 1.22f;
            rightPageNumText = CreateText("RightPageNum", rightPage.transform, "1", 15, FontStyle.Bold, HexColor("#64748B"),
                TextAnchor.MiddleCenter, new Vector2(0f, -296f), new Vector2(100f, 26f));

            // Central Book Spine Crease Shadow
            GameObject spine = CreatePanel("Book_SpineCrease", cover.transform, new Color(0.02f, 0.03f, 0.05f, 0.96f));
            RectTransform spineRt = spine.GetComponent<RectTransform>();
            spineRt.anchorMin = new Vector2(0.5f, 0.5f);
            spineRt.anchorMax = new Vector2(0.5f, 0.5f);
            spineRt.anchoredPosition = Vector2.zero;
            spineRt.sizeDelta = new Vector2(18f, 660f);
            spine.GetComponent<Image>().raycastTarget = false;

            // Animated Flipping Leaf overlay
            GameObject leaf = CreatePanel("Book_FlipLeaf", cover.transform, new Color(0.11f, 0.14f, 0.19f, 0.96f));
            flipLeafRt = leaf.GetComponent<RectTransform>();
            flipLeafRt.anchorMin = new Vector2(0.5f, 0.5f);
            flipLeafRt.anchorMax = new Vector2(0.5f, 0.5f);
            flipLeafRt.anchoredPosition = Vector2.zero;
            flipLeafRt.sizeDelta = new Vector2(548f, 656f);
            flipLeafImage = leaf.GetComponent<Image>();
            flipLeafImage.raycastTarget = false;
            AddOutline(leaf, new Color(0.22f, 0.74f, 0.97f, 0.4f), 1.5f);
            leaf.SetActive(false);

            // Top-right Close button
            Button closeBtn = CreateButton("JournalClose_Button", cover.transform, "CLOSE  [ESC]",
                new Vector2(490f, 384f), new Vector2(180f, 42f),
                HexColor("#0D1522"), HexColor("#38BDF8"), HexColor("#F8FAFC"), 15);
            closeBtn.onClick.AddListener(CloseJournal);

            // Bottom Navigation Bar: Previous / Page Indicator / Next
            prevButton = CreateButton("PrevPage_Button", cover.transform, "◀  PREVIOUS",
                new Vector2(-430f, -392f), new Vector2(210f, 50f),
                HexColor("#0C1826"), HexColor("#38BDF8"), HexColor("#F8FAFC"), 17);
            prevButton.onClick.AddListener(PreviousSpread);

            spreadIndicatorText = CreateText("SpreadIndicator", cover.transform, "PAGE 1 OF 2  —  CONTROLS", 17, FontStyle.Bold,
                HexColor("#94A3B8"), TextAnchor.MiddleCenter, new Vector2(0f, -392f), new Vector2(520f, 36f));

            nextButton = CreateButton("NextPage_Button", cover.transform, "NEXT  ▶",
                new Vector2(430f, -392f), new Vector2(210f, 50f),
                HexColor("#0C1826"), HexColor("#38BDF8"), HexColor("#F8FAFC"), 17);
            nextButton.onClick.AddListener(NextSpread);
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

        private Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor, Color borderColor, Color textColor, int fontSize)
        {
            GameObject go = CreatePanel(name, parent, bgColor);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            AddOutline(go, borderColor, 1.8f);

            Button btn = go.AddComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.22f, 1.28f, 1.35f, 1f);
            cb.pressedColor = new Color(0.82f, 0.88f, 0.94f, 1f);
            cb.disabledColor = new Color(0.45f, 0.50f, 0.56f, 0.45f);
            btn.colors = cb;

            Text txt = CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, textColor, TextAnchor.MiddleCenter, Vector2.zero, size);
            StretchFull(txt.GetComponent<RectTransform>());
            return btn;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void AddOutline(GameObject go, Color color, float thickness)
        {
            Outline o = go.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(thickness, -thickness);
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
