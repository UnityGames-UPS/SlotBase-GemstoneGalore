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
    [SerializeField] private RectTransform boardGroup;
    [SerializeField] private RectTransform rays;
    [SerializeField] private GameObject ribbon;
    [SerializeField] private TMP_Text boardTitle;
    [SerializeField] private TMP_Text boardValue;
    [SerializeField] private Button boardButton;

    [Header("Pick screen")]
    [SerializeField] private RectTransform pickPanel;
    [SerializeField] private TMP_Text pickTitle;
    [SerializeField] private List<Button> pickItems = new List<Button>();
    [SerializeField] private Sprite gemSprite;
    [SerializeField] private Sprite tntSprite;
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
    [Tooltip("Glitter for the board opening and for picked gemstones / TNT.")]
    [SerializeField] private SparkleBurst sparkles;

    [Header("Free games mode")]
    [SerializeField] private GameObject freeGamesBackground;
    [SerializeField] private GameObject freeGamesHud;
    [SerializeField] private TMP_Text bannerText;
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
    private Tween raysTween;
    private Tween countTween;
    private Action boardClick;
    private readonly List<Vector3> itemBasePositions = new List<Vector3>();
    private float baseBoardScale = 1f;

    private void Awake()
    {
        foreach (Button item in pickItems) itemBasePositions.Add(item ? item.transform.localPosition : Vector3.zero);
        if (boardGroup) baseBoardScale = boardGroup.localScale.x;
        for (int i = 0; i < pickItems.Count; i++)
        {
            int index = i;
            if (pickItems[i]) pickItems[i].onClick.AddListener(() => OnPick(index));
        }
        if (boardButton) boardButton.onClick.AddListener(() => boardClick?.Invoke());
        foreach (TMP_Text badge in badgeTexts)
            landscapeBadgePositions.Add(badge && badge.transform.parent is RectTransform r ? r.anchoredPosition : Vector2.zero);
        HideAllPanels();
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
        raysTween?.Kill();
        countTween?.Kill();
    }

    // ---------- trigger ----------

    internal void PlayIntro(int spins, int multiplier, Action onDone)
    {
        currentMultiplier = Mathf.Max(1, multiplier);
        if (flow != null) StopCoroutine(flow);
        flow = StartCoroutine(IntroFlow(spins, currentMultiplier, onDone));
    }

    internal void PlayRetrigger(int addedSpins, Action onDone)
    {
        if (flow != null) StopCoroutine(flow);
        flow = StartCoroutine(RetriggerFlow(addedSpins, onDone));
    }

    private IEnumerator IntroFlow(int spins, int multiplier, Action onDone)
    {
        gameObject.SetActive(true);
        introActive = true;
        UpdateHidden();
        SetDim(true);

        // 1. Congratulations / Bonus Game board over the reels, then fade to black.
        yield return ShowBoard("BONUS GAME", "", true, 1.9f);
        yield return Fade(true);

        // 2. Gemstone pick: number of free games. The table only appears for the TNT pick.
        SetTable(spins: "?", multiplier: "?");
        if (pickTable) pickTable.SetActive(false);
        PreparePick(gemSprite, "PICK A GEMSTONE TO REVEAL\nNUMBER OF FREE SPINS");
        yield return Fade(false);
        yield return PickRound(spins, freeGameOptions, v => v.ToString(), "FREE SPINS",
            v => SetTable(v.ToString(), "?"));
        yield return ExitItems();

        // 3. TNT pick: multiplier.
        SetTable(spins.ToString(), "?");
        if (pickTable) pickTable.SetActive(true);
        PreparePick(tntSprite, "PICK A TNT\nTO REVEAL MULTIPLIER");
        yield return PickRound(multiplier, multiplierOptions, v => "X" + v, null,
            v => SetTable(spins.ToString(), "X" + v));

        // 4. You Won board over the pick screen, then the TNT leaves and the screen fades to the free games.
        yield return ShowBoard("YOU WON",
            $"<color=#FFD800>{spins}</color>  <color=#3BFF4A>FREE SPINS</color>\n<size=72%>WITH <color=#FF9A1E>X{multiplier}</color> MULTIPLIER</size>",
            true, 2.4f);
        yield return ExitItems();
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
        OpenBoard(title, withRays);
        if (boardValue) { boardValue.richText = true; boardValue.text = value; }
        yield return new WaitForSeconds(seconds);
        yield return CloseBoard();
    }

    // ---------- picks ----------

    // Shows the empty pick screen with its title; the items stay hidden until PickRound.
    private void PreparePick(Sprite sprite, string title)
    {
        if (pickPanel == null) return;
        pickPanel.gameObject.SetActive(true);
        if (pickTitle) pickTitle.text = title;
        for (int i = 0; i < pickItems.Count; i++)
        {
            Button item = pickItems[i];
            if (!item) continue;
            Image img = item.GetComponent<Image>();
            img.sprite = sprite;
            img.color = Color.white;
            TMP_Text text = ValueText(item);
            if (text) text.gameObject.SetActive(false);
            item.interactable = false;
            Transform t = item.transform;
            t.DOKill();
            if (i < itemBasePositions.Count) t.localPosition = itemBasePositions[i];
            t.localScale = Vector3.zero;
        }
    }

    private IEnumerator PickRound(int awarded, int[] options, Func<int, string> format, string pickedLabel,
        Action<int> onRevealed)
    {
        if (pickPanel == null) { onRevealed?.Invoke(awarded); yield break; }
        pickedIndex = -1;

        // Items pop in one after another.
        for (int i = 0; i < pickItems.Count; i++)
        {
            Button item = pickItems[i];
            if (!item) continue;
            Transform t = item.transform;
            t.DOScale(1f, 0.4f).SetEase(Ease.OutBack);
            t.DOLocalMoveY(t.localPosition.y + 8f, 0.9f).SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo).SetDelay(0.5f + 0.1f * i);
            yield return new WaitForSeconds(0.28f);
        }
        foreach (Button item in pickItems) if (item) item.interactable = true;

        float waited = 0f;
        while (pickedIndex < 0 && waited < autoPickSeconds)
        {
            waited += Time.deltaTime;
            yield return null;
        }
        if (pickedIndex < 0) pickedIndex = UnityEngine.Random.Range(0, pickItems.Count);

        foreach (Button item in pickItems) if (item) item.interactable = false;
        AudioManager.Instance?.PlayButton();

        // Picked item shows the server's value with a glitter burst.
        Button chosen = pickItems[pickedIndex];
        chosen.transform.DOKill();
        chosen.transform.DOPunchScale(Vector3.one * 0.25f, 0.4f, 6, 0.6f);
        if (sparkles) sparkles.Burst(chosen.transform.position, 16, 170f);
        string chosenText = "<color=#FFE23A>" + format(awarded) + "</color>";
        if (!string.IsNullOrEmpty(pickedLabel))
            chosenText += "\n<size=34%><color=#FF9A1E>" + pickedLabel + "</color></size>";
        RevealValue(chosen, chosenText, true);
        onRevealed?.Invoke(awarded);
        yield return new WaitForSeconds(1.1f);

        // The others burst open together and show what they would have given, a little smaller.
        for (int i = 0; i < pickItems.Count; i++)
        {
            if (i == pickedIndex || !pickItems[i]) continue;
            Transform t = pickItems[i].transform;
            t.DOKill();
            int other = options != null && options.Length > 0
                ? options[UnityEngine.Random.Range(0, options.Length)]
                : awarded;
            if (sparkles) sparkles.Burst(t.position, 8, 120f);
            t.DOScale(0.82f, 0.3f).SetEase(Ease.OutQuad);
            pickItems[i].GetComponent<Image>().DOColor(new Color(0.8f, 0.8f, 0.8f, 1f), 0.25f);
            RevealValue(pickItems[i], "<color=#FFE23A>" + format(other) + "</color>", false);
        }

        yield return new WaitForSeconds(1.5f);
    }

    // Items shrink away one after another.
    private IEnumerator ExitItems()
    {
        foreach (Button item in pickItems)
        {
            if (!item) continue;
            item.transform.DOKill();
            item.transform.DOScale(0f, 0.22f).SetEase(Ease.InBack);
            yield return new WaitForSeconds(0.12f);
        }
        yield return new WaitForSeconds(0.25f);
    }

    private void OnPick(int index)
    {
        if (pickedIndex < 0) pickedIndex = index;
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

    internal void SetCounter(int played, int total)
    {
        if (bannerText)
            bannerText.text = $"FREE GAME  {Mathf.Max(0, played)}  OF  {Mathf.Max(0, total)}";
    }

    // ---------- congratulations ----------

    internal void ShowCongrats(double amount, float countSeconds, TMP_SpriteAsset digits, Action onClick)
    {
        if (flow != null) { StopCoroutine(flow); flow = null; }
        HidePick();
        gameObject.SetActive(true);
        congratsActive = true;
        UpdateHidden();
        SetDim(true);
        OpenBoard("YOU WON", true);
        boardClick = onClick;

        if (boardValue)
        {
            boardValue.richText = true;
            if (digits) boardValue.spriteAsset = digits;
            countTween?.Kill();
            double target = Math.Max(0, amount);
            boardValue.text = Digits(0, digits != null);
            countTween = DOVirtual.Float(0f, 1f, Mathf.Max(0.1f, countSeconds),
                p => boardValue.text = Digits(target * p, digits != null))
                .SetEase(Ease.OutQuad)
                .OnComplete(() => boardValue.text = Digits(target, digits != null));
        }
    }

    internal void HideCongrats()
    {
        if (flow != null) return; // an intro/retrigger owns the board
        if (!congratsActive) return;
        congratsActive = false;
        UpdateHidden();
        boardClick = null;
        countTween?.Kill();
        raysTween?.Kill();
        if (boardGroup) boardGroup.gameObject.SetActive(false);
        if (rays) rays.gameObject.SetActive(false);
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

    private void OpenBoard(string title, bool withRays)
    {
        if (boardTitle) boardTitle.text = title;
        if (ribbon) ribbon.SetActive(withRays);
        if (rays)
        {
            rays.gameObject.SetActive(withRays);
            raysTween?.Kill();
            if (withRays)
                raysTween = rays.DOLocalRotate(new Vector3(0f, 0f, -360f), 24f, RotateMode.FastBeyond360)
                    .SetEase(Ease.Linear).SetLoops(-1);
        }
        if (boardGroup)
        {
            boardGroup.gameObject.SetActive(true);
            boardGroup.DOKill();
            boardGroup.localScale = Vector3.one * 0.05f;
            boardGroup.DOScale(baseBoardScale, 0.45f).SetEase(Ease.OutBack);
            if (sparkles && withRays) sparkles.Burst(boardGroup.position, 18, 260f);
        }
    }

    private IEnumerator CloseBoard()
    {
        if (boardGroup)
        {
            boardGroup.DOKill();
            yield return boardGroup.DOScale(0f, 0.25f).SetEase(Ease.InBack).WaitForCompletion();
            boardGroup.gameObject.SetActive(false);
        }
        if (rays) rays.gameObject.SetActive(false);
        raysTween?.Kill();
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
        if (boardGroup) boardGroup.gameObject.SetActive(false);
        if (rays) rays.gameObject.SetActive(false);
        if (pickPanel) pickPanel.gameObject.SetActive(false);
        if (freeGamesBackground) freeGamesBackground.SetActive(false);
        if (freeGamesHud) freeGamesHud.SetActive(false);
        if (dim) { var c = dim.color; c.a = 0f; dim.color = c; dim.gameObject.SetActive(false); }
        if (fade) fade.gameObject.SetActive(false);
    }
}
