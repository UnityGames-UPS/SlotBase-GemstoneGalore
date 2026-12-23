using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gemstone Galore free games presentation:
// Bonus Game board -> pick 1 of 6 gemstones (free games) -> pick 1 of 6 TNT (multiplier)
// -> free games mode (violet background, FREE GAME x OF y banner, multiplier badges)
// -> Congratulations / You Won board.
// The server decides the number of games and the multiplier; the picks only reveal them.
// UIManager drives this component. The hierarchy is built by Gemstone > Build Free Games UI.
public class GemstoneBonusUI : MonoBehaviour
{
    [Header("Shared")]
    [SerializeField] private Image dim;

    [Header("Bonus Game / Congratulations board")]
    [SerializeField] private RectTransform bonusStartPanel;
    [SerializeField] private RectTransform bonusMidPanel;
    [SerializeField] private TMP_Text midFreeSpinAmount;
    [SerializeField] private TMP_Text midMultiplier;
    [SerializeField] private RectTransform boardGroup;
    [SerializeField] private RectTransform rays;
    [SerializeField] private GameObject ribbon;
    [SerializeField] private TMP_Text boardTitle;
    [SerializeField] private TMP_Text boardValue;
    [SerializeField] private Button boardButton;

    [Header("Gem Pick Screen")]
    [SerializeField] private RectTransform pickPanel;
    [SerializeField] private List<Button> pickItems = new List<Button>();

    [Header("TNT Pick Screen")]
    [SerializeField] private RectTransform tntPickPanel;
    [SerializeField] private List<Button> tntPickItems = new List<Button>();
    [SerializeField] private TMP_Text tableSpins;
    [SerializeField] private TMP_Text tableMultiplier;
    [SerializeField] private int[] freeGameOptions = { 4, 5, 6, 7 };
    [SerializeField] private int[] multiplierOptions = { 3, 4, 5, 6 };
    [SerializeField, Min(1f)] private float autoPickSeconds = 8f;
    [Tooltip("Free spins / multiplier table. Hidden while the gemstones are picked, shown for the TNT pick.")]
    [SerializeField] private GameObject pickTable;

    [Header("Effects")]
    [Tooltip("Black film used to fade between the reels, the pick screen and the free games.")]
    [SerializeField] private Image fade;
    [Tooltip("Glitter animation shared by the start, mid and end panels.")]
    [SerializeField] private ImageAnimation glitter;

    [Header("Free games mode")]
    [SerializeField] private GameObject freeGamesBackground;
    [SerializeField] private GameObject freeGamesHud;
    [SerializeField] private TMP_Text remainingFreeGamesText;
    [SerializeField] private TMP_Text totalFreeGamesText;
    [SerializeField] private List<TMP_Text> badgeTexts = new List<TMP_Text>();
    [Tooltip("Badge positions in mobile portrait (left, right). Landscape positions are taken from the scene.")]
    [SerializeField] private Vector2[] portraitBadgePositions = { new Vector2(-330f, 700f), new Vector2(330f, 700f) };
    private readonly List<Vector2> landscapeBadgePositions = new List<Vector2>();
    [Tooltip("Hidden while free games are shown (logo, logo gems, jackpot bar).")]
    [SerializeField] private List<GameObject> hideDuringFreeGames = new List<GameObject>();

    private readonly Dictionary<GameObject, bool> savedStates = new Dictionary<GameObject, bool>();
    private bool modeOn;
    private bool introActive;
    private bool congratsActive;
    private bool hiddenApplied;
    private int currentMultiplier = 1;
    private int pickedIndex = -1;
    private Coroutine flow;
    private Coroutine glitterFlow;
    private Tween raysTween;
    private Tween countTween;
    private Action boardClick;
    private Vector3 startPanelScale = Vector3.one;
    private Vector3 midPanelScale = Vector3.one;
    private Vector3 boardScale = Vector3.one;

    private void Awake()
    {
        if (bonusStartPanel) startPanelScale = bonusStartPanel.localScale;
        if (bonusMidPanel) midPanelScale = bonusMidPanel.localScale;
        if (boardGroup) boardScale = boardGroup.localScale;
        BindPickButtons(pickItems, true);
        BindPickButtons(tntPickItems, false);
        if (boardButton) boardButton.onClick.AddListener(() => boardClick?.Invoke());
        foreach (TMP_Text badge in badgeTexts)
            landscapeBadgePositions.Add(badge && badge.transform.parent is RectTransform r ? r.anchoredPosition : Vector2.zero);
        HideAllPanels();
    }

    private void BindPickButtons(List<Button> items, bool isGemRound)
    {
        for (int i = 0; i < items.Count; i++)
        {
            int index = i;
            Button item = items[i];
            if (item) item.onClick.AddListener(() => OnPick(item, index, isGemRound));
        }
    }

    private void OnEnable()
    {
        OrientationChange.OnOrientationChanged += OnOrientationChanged;
        var oc = FindFirstObjectByType<OrientationChange>();
        if (oc) OnOrientationChanged(oc.CurrentMode, 0, 0);
    }

    // Badges sit beside the frame in landscape; in mobile portrait there is no room, so they go above it.
    private void OnOrientationChanged(OrientationChange.OrientationMode mode, int width, int height)
    {
        bool portrait = mode == OrientationChange.OrientationMode.MobilePortrait;
        for (int i = 0; i < badgeTexts.Count; i++)
        {
            if (!badgeTexts[i] || !(badgeTexts[i].transform.parent is RectTransform badge)) continue;
            Vector2 target = portrait && i < portraitBadgePositions.Length
                ? portraitBadgePositions[i]
                : (i < landscapeBadgePositions.Count ? landscapeBadgePositions[i] : badge.anchoredPosition);
            badge.anchoredPosition = target;
        }
    }

    private void OnDisable()
    {
        OrientationChange.OnOrientationChanged -= OnOrientationChanged;
        HidePanel(bonusStartPanel, startPanelScale);
        HidePanel(bonusMidPanel, midPanelScale);
        HidePanel(boardGroup, boardScale);
        StopGlitter();
        SetRaysVisible(false);
        countTween?.Kill();
    }

    // ---------- trigger ----------

    internal void Configure(GemstoneFreeSpinFeature feature)
    {
        if (feature?.freeGameCountOptions?.Length > 0)
            freeGameOptions = feature.freeGameCountOptions;
        if (feature?.freeGameMultiplierOptions?.Length > 0)
            multiplierOptions = feature.freeGameMultiplierOptions;
    }

    internal void PlayIntro(int spins, int multiplier, Action onDone, GameManager liveGame = null)
    {
        currentMultiplier = Mathf.Max(1, multiplier);
        if (flow != null) StopCoroutine(flow);
        flow = StartCoroutine(IntroFlow(spins, currentMultiplier, onDone, liveGame));
    }

    internal void PlayRetrigger(int addedSpins, Action onDone)
    {
        if (flow != null) StopCoroutine(flow);
        flow = StartCoroutine(RetriggerFlow(addedSpins, onDone));
    }

    private IEnumerator IntroFlow(int spins, int multiplier, Action onDone, GameManager liveGame)
    {
        gameObject.SetActive(true);
        introActive = true;
        UpdateHidden();
        SetDim(true);

        // 1. Bonus Game start panel over the reels, then fade to black.
        HidePick();
        yield return ShowBonusStartPanel();
        yield return Fade(true);

        // 2. Gemstone pick: number of free games. The table only appears for the TNT pick.
        SetTable(spins: "?", multiplier: "?");
        if (pickTable) pickTable.SetActive(false);
        PreparePickScreen(pickPanel, pickItems);
        yield return Fade(false);
        int awarded = liveGame == null ? spins : 0;
        spins = 0;
        yield return AnimatedPickRound(true, awarded,
            v => { spins = v; SetTable(v.ToString(), "?"); }, liveGame);
        if (spins <= 0) { flow = null; yield break; }
        yield return ExitItems(pickItems, playGemFade: true);
        yield return Fade(true);

        // 3. TNT pick: multiplier.
        SetTable(spins.ToString(), "?");
        if (pickTable) pickTable.SetActive(true);
        PreparePickScreen(tntPickPanel, tntPickItems);
        yield return Fade(false);
        int awardedMultiplier = liveGame == null ? multiplier : 0;
        multiplier = 0;
        yield return AnimatedPickRound(false, awardedMultiplier,
            v => { multiplier = v; SetTable(spins.ToString(), "X" + v); }, liveGame);
        if (multiplier <= 0) { flow = null; yield break; }
        currentMultiplier = multiplier;

        // 4. Show the confirmed free-game count and multiplier over the reels.
        yield return ExitItems(tntPickItems);
        HidePick();
        yield return ShowBonusMidPanel(spins, multiplier);
        yield return Fade(true);

        HidePick();
        SetDim(false);
        flow = null;
        introActive = false;
        UpdateHidden();
        onDone?.Invoke();
        yield return Fade(false);
    }

    private IEnumerator Fade(bool toBlack, float seconds = 0.35f)
    {
        if (!fade) yield break;
        fade.DOKill();
        fade.raycastTarget = false;
        if (toBlack)
        {
            Color c = fade.color; c.a = 0f; fade.color = c;
            fade.gameObject.SetActive(true);
        }
        yield return fade.DOFade(toBlack ? 1f : 0f, seconds).WaitForCompletion();
        if (!toBlack) fade.gameObject.SetActive(false);
    }

    private IEnumerator RetriggerFlow(int addedSpins, Action onDone)
    {
        gameObject.SetActive(true);
        introActive = true;
        UpdateHidden();
        SetDim(true);
        yield return ShowBoard("BONUS GAME", "+" + Mathf.Max(0, addedSpins) + " FREE GAMES", false, 2.2f);
        SetDim(false);
        flow = null;
        introActive = false;
        UpdateHidden();
        onDone?.Invoke();
    }

    private IEnumerator ShowBoard(string title, string value, bool withRays, float seconds)
    {
        if (boardValue) { boardValue.richText = true; boardValue.text = value; }
        Tween opening = OpenBoard(title, withRays);
        if (opening != null && withRays) yield return opening.WaitForCompletion();
        yield return new WaitForSeconds(seconds);
        yield return ClosePanel(boardGroup, boardScale);
    }

    private IEnumerator ShowBonusStartPanel()
    {
        HidePanel(bonusMidPanel, midPanelScale);
        AudioManager.Instance?.PlayBonusCongratulations();
        if (!bonusStartPanel)
        {
            yield return ShowBoard("BONUS GAME", "", true, 1.9f);
            yield break;
        }

        HidePanel(boardGroup, boardScale);
        yield return OpenPanel(bonusStartPanel, startPanelScale, true).WaitForCompletion();
        yield return new WaitForSeconds(1.9f);
        yield return ClosePanel(bonusStartPanel, startPanelScale);
    }

    private IEnumerator ShowBonusMidPanel(int spins, int multiplier)
    {
        if (!bonusMidPanel || !midFreeSpinAmount || !midMultiplier)
        {
            Debug.LogError("[FreeGames] BonusGameMidPanel and its award text references must be assigned.", this);
            yield break;
        }

        midFreeSpinAmount.text = spins.ToString();
        midMultiplier.richText = true;
        midMultiplier.text = FormatMultiplier(multiplier);

        AudioManager.Instance?.PlayFreeGamesAwarded();
        yield return OpenPanel(bonusMidPanel, midPanelScale, true).WaitForCompletion();
        yield return new WaitForSeconds(2.4f);
        yield return ClosePanel(bonusMidPanel, midPanelScale);
    }

    // ---------- picks ----------

    private void PreparePickScreen(RectTransform panel, List<Button> items)
    {
        HidePick();
        if (!panel) return;

        foreach (Button item in items)
        {
            if (!item) continue;

            item.gameObject.SetActive(false);
            item.interactable = false;

            Transform itemTransform = item.transform;
            itemTransform.DOKill();
            itemTransform.localScale = Vector3.zero;

            Image image = item.GetComponent<Image>();
            if (image)
            {
                image.DOKill();
                image.color = Color.white;
            }

            if (item.TryGetComponent(out ImageAnimation animation))
                animation.enabled = true;

            TMP_Text value = ValueText(item);
            if (value)
            {
                value.transform.DOKill();
                value.gameObject.SetActive(false);
            }

            Transform label = itemTransform.Find("FreeSpinsText");
            if (label) label.gameObject.SetActive(false);
        }

        panel.gameObject.SetActive(true);
    }

    private IEnumerator AnimatedPickRound(bool isGemRound, int awarded, Action<int> onRevealed, GameManager liveGame)
    {
        RectTransform panel = isGemRound ? pickPanel : tntPickPanel;
        List<Button> items = isGemRound ? pickItems : tntPickItems;
        int[] options = isGemRound ? freeGameOptions : multiplierOptions;
        string pickEvent = isGemRound ? "gemPick" : "tntPick";

        int slotCount = liveGame != null
            ? liveGame.CurrentFreeGamesState?.pickSlotCount ?? 0
            : items.Count;

        if (!panel || slotCount <= 0 || slotCount > items.Count)
        {
            liveGame?.ReportBonusSelectionError();
            yield break;
        }

        List<ImageAnimation> animations = new List<ImageAnimation>();
        for (int i = 0; i < slotCount; i++)
        {
            Button item = items[i];
            if (!item || !item.TryGetComponent(out ImageAnimation animation) ||
                !animation.HasAnimationFrames() || animation.rendererDelegate != item.GetComponent<Image>() ||
                animation.triggeredTextureArray == null || animation.triggeredTextureArray.Count == 0 ||
                animation.loopTriggeredAnimation)
            {
                Debug.LogError($"[FreeGames] {pickEvent} item {i + 1} requires its own normal and non-looping triggered animation.", this);
                liveGame?.ReportBonusSelectionError();
                yield break;
            }

            animations.Add(animation);
        }

        pickedIndex = -1;

        for (int i = 0; i < slotCount; i++)
        {
            Button item = items[i];
            item.gameObject.SetActive(true);

            if (isGemRound)
                AudioManager.Instance?.PlayGemstonePopup();

            yield return item.transform
                .DOScale(Vector3.one, 0.4f)
                .SetEase(Ease.OutCubic)
                .WaitForCompletion();
        }

        for (int i = 0; i < slotCount; i++) items[i].interactable = true;

        float waited = 0f;
        while (pickedIndex < 0 && waited < autoPickSeconds)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        if (pickedIndex < 0) pickedIndex = UnityEngine.Random.Range(0, slotCount);

        foreach (Button item in items) if (item) item.interactable = false;

        ImageAnimation selected = animations[pickedIndex];
        selected.PlayTriggeredAnimation();
        if (!isGemRound)
            AudioManager.Instance?.PlayTntExplosion();

        int[] reveals = null;
        if (liveGame != null)
        {
            ServerBonusPickPayload response = null;
            yield return liveGame.RequestGemstonePick(pickEvent, pickedIndex, result => response = result);
            if (response == null) yield break;
            reveals = response.reveals;
            awarded = reveals[pickedIndex];
        }

        yield return new WaitWhile(() => selected.currentAnimationState == ImageAnimation.ImageState.PLAYING);

        Button chosen = items[pickedIndex];
        RevealValue(chosen, isGemRound ? awarded.ToString() : FormatMultiplier(awarded), true);

        if (isGemRound)
        {
            Transform label = chosen.transform.Find("FreeSpinsText");
            if (label) label.gameObject.SetActive(true);
        }

        onRevealed?.Invoke(awarded);
        yield return new WaitForSeconds(1.1f);

        for (int i = 0; i < slotCount; i++)
        {
            if (i == pickedIndex) continue;

            animations[i].PlayTriggeredAnimation();

            if (!isGemRound)
            {
                AudioManager.Instance?.PlayTntExplosion();
                yield return new WaitForSeconds(0.12f);
            }
        }

        yield return new WaitWhile(() => animations.Exists(animation =>
            animation.currentAnimationState == ImageAnimation.ImageState.PLAYING));

        for (int i = 0; i < slotCount; i++)
        {
            if (i == pickedIndex) continue;

            int value = reveals != null ? reveals[i]
                : options != null && options.Length > 0
                    ? options[UnityEngine.Random.Range(0, options.Length)]
                    : awarded;
            RevealValue(items[i], isGemRound ? value.ToString() : FormatMultiplier(value), false);
        }

        yield return new WaitForSeconds(1.5f);
    }

    private static string FormatMultiplier(int multiplier)
    {
        var text = new System.Text.StringBuilder("<sprite=10>");
        foreach (char digit in multiplier.ToString(System.Globalization.CultureInfo.InvariantCulture))
            text.Append("<sprite=").Append(digit - '0').Append('>');
        return text.ToString();
    }

    // Items shrink away one after another.
    private IEnumerator ExitItems(List<Button> items, bool playGemFade = false)
    {
        foreach (Button item in items)
        {
            if (!item || !item.gameObject.activeSelf) continue;

            if (playGemFade)
                AudioManager.Instance?.PlayGemstoneFading();

            item.transform.DOKill();
            item.transform.DOScale(0f, 0.22f).SetEase(Ease.InBack);
            yield return new WaitForSeconds(0.12f);
        }
        yield return new WaitForSeconds(0.25f);
    }

    private void OnPick(Button item, int index, bool isGemRound)
    {
        if (pickedIndex >= 0 || !item ||
            !item.gameObject.activeInHierarchy || !item.interactable)
            return;

        pickedIndex = index;

        if (isGemRound)
            AudioManager.Instance?.PlayPickGemstone();
        else
            AudioManager.Instance?.PlayPickTnt();
    }

    private static TMP_Text ValueText(Button item) => item ? item.GetComponentInChildren<TMP_Text>(true) : null;

    private static void RevealValue(Button item, string value, bool highlight)
    {
        TMP_Text text = ValueText(item);
        if (!text) return;
        text.richText = true;
        text.text = value;
        text.color = highlight ? Color.white : new Color(0.85f, 0.85f, 0.85f, 1f);
        text.gameObject.SetActive(true);
        text.transform.DOKill();
        text.transform.localScale = Vector3.zero;
        text.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
    }

    private void SetTable(string spins, string multiplier)
    {
        if (tableSpins) tableSpins.text = spins;
        if (tableMultiplier) tableMultiplier.text = multiplier;
    }

    private void HidePick()
    {
        if (pickPanel) pickPanel.gameObject.SetActive(false);
        if (tntPickPanel) tntPickPanel.gameObject.SetActive(false);
    }

    // ---------- free games mode ----------

    internal void SetFreeGamesMode(bool on, int multiplier)
    {
        if (multiplier > 1) currentMultiplier = multiplier;
        foreach (TMP_Text badge in badgeTexts)
            if (badge) badge.text = currentMultiplier.ToString();

        if (on == modeOn) { UpdateHidden(); return; }
        modeOn = on;
        UpdateHidden();

        if (freeGamesBackground) freeGamesBackground.SetActive(on);
        if (freeGamesHud) freeGamesHud.SetActive(on);
        if (on) gameObject.SetActive(true);
    }

    internal void SetCounter(int remaining, int total)
    {
        if (remainingFreeGamesText)
            remainingFreeGamesText.text = Mathf.Max(0, remaining).ToString();
        if (totalFreeGamesText)
            totalFreeGamesText.text = Mathf.Max(0, total).ToString();
    }

    // ---------- congratulations ----------

    internal void ShowCongrats(double amount, float countSeconds, TMP_SpriteAsset digits,
        Action onClick, Action onCountComplete)
    {
        if (flow != null) { StopCoroutine(flow); flow = null; }
        HidePick();
        HidePanel(bonusStartPanel, startPanelScale);
        HidePanel(bonusMidPanel, midPanelScale);
        gameObject.SetActive(true);
        congratsActive = true;
        UpdateHidden();
        SetDim(true);
        boardClick = onClick;
        countTween?.Kill();
        countTween = null;

        if (boardValue)
        {
            boardValue.richText = true;
            if (digits) boardValue.spriteAsset = digits;
            boardValue.text = Digits(0, digits != null);
        }

        OpenBoard("YOU WON", true, () =>
        {
            if (!boardValue)
            {
                onCountComplete?.Invoke();
                return;
            }

            double target = Math.Max(0, amount);
            countTween = DOVirtual.Float(0f, 1f, Mathf.Max(0.1f, countSeconds),
                    p => boardValue.text = Digits(target * p, digits != null))
                .SetEase(Ease.OutQuad)
                .OnComplete(() =>
                {
                    boardValue.text = Digits(target, digits != null);
                    countTween = null;
                    onCountComplete?.Invoke();
                });
        });
    }

    internal IEnumerator CloseCongrats()
    {
        if (!congratsActive) yield break;

        boardClick = null;
        yield return ClosePanel(boardGroup, boardScale);
        HideCongrats();
    }

    internal void HideCongrats()
    {
        if (flow != null) return; // an intro/retrigger owns the board
        if (!congratsActive) return;
        congratsActive = false;
        UpdateHidden();
        boardClick = null;
        countTween?.Kill();
        countTween = null;
        HidePanel(boardGroup, boardScale);
        StopGlitter();
        SetRaysVisible(false);
        SetDim(false);
    }

    private static string Digits(double value, bool sprites)
    {
        string text = value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        if (!sprites) return text;
        var sb = new System.Text.StringBuilder(text.Length * 11);
        foreach (char c in text)
        {
            if (c >= '0' && c <= '9') sb.Append("<sprite=").Append(c - '0').Append('>');
            else if (c == '.') sb.Append("<sprite=10>");
        }
        return sb.ToString();
    }

    // ---------- helpers ----------

    private Tween OpenBoard(string title, bool withRays, Action onOpened = null)
    {
        if (boardTitle) boardTitle.text = title;
        if (ribbon) ribbon.SetActive(withRays);
        return OpenPanel(boardGroup, boardScale, withRays, onOpened);
    }

    private Tween OpenPanel(RectTransform panel, Vector3 originalScale, bool withRays,
        Action onOpened = null)
    {
        StopGlitter();
        SetRaysVisible(withRays);
        if (!panel)
        {
            onOpened?.Invoke();
            return null;
        }

        panel.DOKill();
        panel.localScale = Vector3.zero;
        panel.gameObject.SetActive(true);
        return panel.DOScale(originalScale, 0.45f)
            .SetEase(Ease.OutQuad)
            .OnComplete(() =>
            {
                if (withRays) StartGlitter();
                onOpened?.Invoke();
            });
    }

    private IEnumerator ClosePanel(RectTransform panel, Vector3 originalScale)
    {
        if (panel)
        {
            panel.DOKill();
            yield return panel.DOScale(Vector3.zero, 0.25f)
                .SetEase(Ease.InQuad).WaitForCompletion();
            HidePanel(panel, originalScale);
        }
        StopGlitter();
        SetRaysVisible(false);
    }

    private void HidePanel(RectTransform panel, Vector3 originalScale)
    {
        if (!panel) return;
        panel.DOKill();
        panel.gameObject.SetActive(false);
        panel.localScale = originalScale;
    }

    private void StartGlitter()
    {
        if (!glitter) return;
        StopGlitter();
        glitterFlow = StartCoroutine(PlayGlitter());
    }

    private IEnumerator PlayGlitter()
    {
        glitter.gameObject.SetActive(true);
        glitter.PlayTriggeredAnimation();
        yield return new WaitWhile(() => glitter &&
            glitter.currentAnimationState == ImageAnimation.ImageState.PLAYING);
        yield return null;

        if (glitter) glitter.StartAnimation();
        glitterFlow = null;
    }

    private void StopGlitter()
    {
        if (glitterFlow != null)
        {
            StopCoroutine(glitterFlow);
            glitterFlow = null;
        }

        if (!glitter) return;
        glitter.StopAnimation();
        glitter.gameObject.SetActive(false);
    }

    private void SetRaysVisible(bool visible)
    {
        raysTween?.Kill();
        raysTween = null;
        if (!rays) return;

        rays.gameObject.SetActive(visible);
        if (visible)
        {
            rays.localRotation = Quaternion.identity;
            raysTween = rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 24f, RotateMode.FastBeyond360)
                .SetEase(Ease.Linear)
                .SetLoops(-1, LoopType.Restart);
        }
    }

    // Logo, logo gems and jackpot bar sit above the reels, so hide them while the bonus is on screen.
    private void UpdateHidden()
    {
        bool want = modeOn || introActive || congratsActive;
        if (want && hiddenApplied)
        {
            // Other code may have switched one back on (e.g. the logo); keep them hidden.
            foreach (GameObject go in hideDuringFreeGames) if (go) go.SetActive(false);
            return;
        }
        if (want == hiddenApplied) return;
        hiddenApplied = want;
        if (want)
        {
            savedStates.Clear();
            foreach (GameObject go in hideDuringFreeGames)
            {
                if (!go) continue;
                savedStates[go] = go.activeSelf;
                go.SetActive(false);
            }
        }
        else
        {
            foreach (var pair in savedStates)
                if (pair.Key) pair.Key.SetActive(pair.Value);
            savedStates.Clear();
        }
    }

    private void SetDim(bool on)
    {
        if (!dim) return;
        dim.DOKill();
        if (on)
        {
            dim.gameObject.SetActive(true);
            dim.DOFade(0.65f, 0.3f);
        }
        else
        {
            dim.DOFade(0f, 0.3f).OnComplete(() => dim.gameObject.SetActive(false));
        }
    }

    private void HideAllPanels()
    {
        HidePanel(bonusStartPanel, startPanelScale);
        HidePanel(bonusMidPanel, midPanelScale);
        HidePanel(boardGroup, boardScale);
        StopGlitter();
        SetRaysVisible(false);
        HidePick();
        if (freeGamesBackground) freeGamesBackground.SetActive(false);
        if (freeGamesHud) freeGamesHud.SetActive(false);
        if (dim) { var c = dim.color; c.a = 0f; dim.color = c; dim.gameObject.SetActive(false); }
        if (fade) fade.gameObject.SetActive(false);
    }
}
