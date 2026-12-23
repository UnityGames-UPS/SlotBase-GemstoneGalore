using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
using DG.Tweening;

public class SlotView : MonoBehaviour
{
    // Gemstone Galore: 5x3 grid. Reel positions match Gemstone > Convert To 3 Rows
    // (rows of 231 to match the Gemstone frame; strip images 9..11 are the visible rows).
    private const int VisibleRowCount = 3;
    private const float ReelStartY = 877.5f;    // Gemstone > Match Live Layout: rows of 195 (x1.0853 on screen)
    private const float ReelResetY = 877.5f;
    private const float ReelEndY = -877.5f;
    private const float LandingStartOffset = 350f;
    private const float LandingDuration = 0.25f;
    private const float NormalStopSpacing = 0.2f;
    private const float ResultAssignmentProgress = 0.95f;

    [Header("References")]
    [SerializeField] private GameManager gameManager;

    [Header("Win Line Presentation")]
    [Tooltip("Line1 through Line20, in server lineIndex order (0 through 19).")]
    [SerializeField] private List<GameObject> winLineObjects = new List<GameObject>(20);
    [SerializeField] private GameObject winAmountGroup;
    [SerializeField] private TMPro.TMP_Text winAmountTopText;
    [SerializeField] private TMPro.TMP_Text winAmountMidText;
    [SerializeField] private TMPro.TMP_Text winAmountLowerMidText;
    [SerializeField] private TMPro.TMP_Text winAmountBottomText;

    [Header("Winboxes - Five Reels, Three Rows Each")]
    [Tooltip("Winbox/Slot through Slot (4), with each reel's Images 1 through 3 in top-to-bottom order.")]
    [SerializeField] private List<ReelImages> winBoxImages = new List<ReelImages>(5);

    [Header("Win presentation")]
    [Tooltip("Dark cells over the reel window (5 reels x 3 rows, reel by reel). Cells that are not part of the win are shown.")]
    [SerializeField] private RectTransform winDimCells;
    [Tooltip("Glowing payline drawn through the cell centres of the winning line.")]
    [SerializeField] private PaylineGraphic paylineGraphic;

    [Header("Bonus trigger")]
    [Tooltip("ScatterGemStars hierarchy, with five reels and three row animations per reel.")]
    [SerializeField] private RectTransform scatterGemStars;

    [Header("Symbol Sprites - Assign by Name")]
    // Gemstone Galore: box N = server symbol id N (checked against the server init data).
    [SerializeField] private Sprite symbol00JackSprite;
    [SerializeField] private Sprite symbol01QueenSprite;
    [SerializeField] private Sprite symbol02KingSprite;
    [SerializeField] private Sprite symbol03AceSprite;
    [SerializeField] private Sprite symbol04PickaxeSprite;
    [SerializeField] private Sprite symbol05BlueGemSprite;
    [SerializeField] private Sprite symbol06GreenGemSprite;
    [SerializeField] private Sprite symbol07OrangeGemSprite;
    [SerializeField] private Sprite symbol08RedGemSprite;
    [SerializeField] private Sprite symbol09WildSprite;
    [SerializeField] private Sprite symbol10ScatterSprite;
    [SerializeField] private Sprite symbol11BonusSprite;

    // Internal array built from named sprites
    private Sprite[] symbolSprites;

    [Header("Reel Containers")]
    [SerializeField] private Transform[] reelTransforms;

    [Header("Spin Strip Images (fixed symbols; never changed while spinning)")]
    [SerializeField] private List<ReelImages> reelImagesList;

    [System.Serializable]
    private sealed class ResultReelImages
    {
        public Image top;
        public Image upperMiddle;
        public Image lowerMiddle;
        public Image bottom;
    }

    [Header("Result Cells - Five Reels, Four Rows Each")]
    [Tooltip("Assign the four visible Images on reel 1, in top-to-bottom server row order.")]
    [SerializeField] private ResultReelImages reel1ResultImages = new ResultReelImages();
    [SerializeField] private ResultReelImages reel2ResultImages = new ResultReelImages();
    [SerializeField] private ResultReelImages reel3ResultImages = new ResultReelImages();
    [SerializeField] private ResultReelImages reel4ResultImages = new ResultReelImages();
    [SerializeField] private ResultReelImages reel5ResultImages = new ResultReelImages();


    [System.Serializable]
    private sealed class SpinModeSettings
    {
        [Tooltip("Minimum full passes per reel. Server latency can add passes.")]
        [Min(1)] public int resetsBeforeStopping;
        [Tooltip("Average UI units per second over a full pass. Flash easing varies the speed within each pass.")]
        [Min(1f)] public float movementSpeed;

        public SpinModeSettings(int resets, float speed)
        {
            resetsBeforeStopping = resets;
            movementSpeed = speed;
        }
    }

    [Header("Spin Modes")]
    [SerializeField] private SpinModeSettings normal = new SpinModeSettings(2, 1800f);
    [InspectorName("Fast (Turbo)"), SerializeField] private SpinModeSettings turbo = new SpinModeSettings(2, 2600f);
    [InspectorName("Skip (Quick)"), SerializeField] private SpinModeSettings quick = new SpinModeSettings(1, 5200f);

    [Header("Win Animation Settings")]
    [SerializeField] private float winPopDuration = 0.4f;
    [SerializeField] private int winPopRepeat = 3;


    [Header("Gemstone Win Presentation")]
    [Tooltip("Show the scene's winning paylines alongside the winboxes.")]
    [SerializeField] private bool showWinLineArt = true;
    [Tooltip("Colour multiplied onto symbols that are not part of the current win.")]
    [SerializeField] private Color nonWinningSymbolTint = new Color(0.35f, 0.35f, 0.35f, 1f);
    [Tooltip("Seconds for the line win amount to count up from 0.")]
    [SerializeField, Min(0f)] private float winAmountCountDuration = 0.6f;
    private bool symbolsDimmed;

    [Header("Symbol Info Card")]
    [SerializeField] private SymbolInfoCard symbolInfoCard;


    private List<Tween> spinTweens = new List<Tween>();
    private List<Tween> winTweens = new List<Tween>();
    private List<int> reelCycleCount = new List<int>();
    private readonly float[] reelCycleBaseDurations = new float[5];
    private readonly bool[] reelHasStopped = new bool[5];
    private List<List<int>> pendingResultMatrix;
    private readonly bool[] reelResultPrepared = new bool[5];
    private bool manualStopRequested;
    private Coroutine stopSpinCoroutine;
    private Coroutine winAnimationCoroutine;


    internal List<List<int>> currentDisplayMatrix;

    private bool isSpinning;

    #region Initialization

    private void Awake()
    {
        BuildSymbolSpriteArray();
        BindSpinStripImages();
        HasValidResultCells(true);
        HasValidWinBoxes(true);
        HideAllWinBoxes();
        InitializeReels();
    }

    private void Start()
    {
        if (symbolSprites == null || symbolSprites.Length == 0)
        {
            BuildSymbolSpriteArray();
        }
        DisableAllOverlays();
        HideWinLinePresentation();
        SetupSymbolButtons();
    }

    private void DisableAllOverlays()
    {
        StopAnimationOverlays();
        if (symbolInfoCard) symbolInfoCard.HideCard();
    }

    private void SetupSymbolButtons()
    {
        if (reelImagesList == null) return;
        for (int col = 0; col < reelImagesList.Count; col++)
        {
            for (int row = 0; row < VisibleRowCount; row++)
            {
                Image img = GetNormalResultImage(col, row);
                if (img != null)
                {
                    SymbolButtonHandler btnHandler = img.GetComponent<SymbolButtonHandler>();
                    if (btnHandler == null)
                    {
                        btnHandler = img.gameObject.AddComponent<SymbolButtonHandler>();
                    }
                    btnHandler.Init(col, row, this);
                }
            }
        }
    }

    private void BindSpinStripImages()
    {
        if (HasCompleteSpinStrips()) return;

        reelImagesList = new List<ReelImages>(5);
        int columnCount = reelTransforms == null ? 0 : Mathf.Min(5, reelTransforms.Length);

        for (int col = 0; col < columnCount; col++)
        {
            ReelImages strip = new ReelImages();
            strip.images.Clear();
            Transform reelTransform = reelTransforms[col];

            if (reelTransform != null)
            {
                for (int childIndex = 0; childIndex < reelTransform.childCount; childIndex++)
                {
                    Image image = reelTransform.GetChild(childIndex).GetComponent<Image>();
                    if (image != null) strip.images.Add(image);
                }
            }

            reelImagesList.Add(strip);
        }

        if (!HasCompleteSpinStrips())
            Debug.LogError("[SlotView] Each regular reel must contain at least 4 Image children.");
    }

    private bool HasCompleteSpinStrips()
    {
        if (reelImagesList == null || reelImagesList.Count < 5) return false;

        for (int col = 0; col < 5; col++)
        {
            ReelImages strip = reelImagesList[col];
            if (strip == null || strip.images == null || strip.images.Count < VisibleRowCount) return false;
            for (int index = 0; index < strip.images.Count; index++)
                if (strip.images[index] == null) return false;
        }

        return true;
    }

    private bool HasValidResultCells(bool logErrors)
    {
        if (reelTransforms == null || reelTransforms.Length != 5 || !HasCompleteSpinStrips())
        {
            if (logErrors)
                Debug.LogError("[SlotView] Assign five reel containers and their spin-strip Images before spinning.", this);
            return false;
        }

        HashSet<Image> assignedImages = new HashSet<Image>();
        for (int column = 0; column < 5; column++)
        {
            for (int row = 0; row < VisibleRowCount; row++)
            {
                Image image = GetNormalResultImage(column, row);
                if (image == null || reelTransforms[column] == null ||
                    !image.transform.IsChildOf(reelTransforms[column]) ||
                    !reelImagesList[column].images.Contains(image) || !assignedImages.Add(image))
                {
                    if (logErrors)
                        Debug.LogError($"[SlotView] Result cell on reel {column + 1}, row {row + 1} is missing, duplicated, or belongs to another reel. Assign Top through Bottom under Result Cells.", this);
                    return false;
                }
            }
        }

        return true;
    }



    internal void HideSymbolInfoCard()
    {
        if (symbolInfoCard != null) symbolInfoCard.HideCard();
    }

    internal void OnBetChanged()
    {
        if (symbolInfoCard != null && symbolInfoCard.gameObject.activeSelf)
        {
            symbolInfoCard.RefreshCard(gameManager);
        }
    }

    internal void OnSymbolClicked(int col, int row, RectTransform symbolRect)
    {
        if (isSpinning)
        {
            if (symbolInfoCard != null) symbolInfoCard.HideCard();
            return;
        }

        if (currentDisplayMatrix == null || col >= currentDisplayMatrix.Count || row >= currentDisplayMatrix[col].Count)
        {
            return;
        }

        int symbolId = currentDisplayMatrix[col][row];
        if (symbolInfoCard != null)
        {
            symbolInfoCard.ShowCard(symbolId, col, row, symbolRect, gameManager);
        }
    }




    // Wins keep the normal symbol visible while the scene winbox animates.
    private bool TryPrepareWinSymbol(int column, int row)
    {
        return GetNormalResultImage(column, row) != null && currentDisplayMatrix != null &&
               column < currentDisplayMatrix.Count && currentDisplayMatrix[column] != null &&
               row < currentDisplayMatrix[column].Count;
    }

    private bool HasValidWinBoxes(bool logErrors)
    {
        if (winBoxImages == null || winBoxImages.Count != 5)
        {
            if (logErrors)
                Debug.LogError("[SlotView] Assign the five existing Winbox reels, with three row Images per reel.", this);
            return false;
        }

        HashSet<Image> assignedImages = new HashSet<Image>();
        for (int column = 0; column < 5; column++)
        {
            List<Image> images = winBoxImages[column]?.images;
            if (images == null || images.Count != VisibleRowCount)
            {
                if (logErrors)
                    Debug.LogError($"[SlotView] Winbox reel {column + 1} must contain Images 1 through 3 in row order.", this);
                return false;
            }

            for (int row = 0; row < VisibleRowCount; row++)
            {
                if (images[row] == null || !assignedImages.Add(images[row]))
                {
                    if (logErrors)
                        Debug.LogError($"[SlotView] Winbox on reel {column + 1}, row {row + 1} is missing or duplicated.", this);
                    return false;
                }
            }
        }

        return true;
    }

    private Image SetWinBoxVisible(int column, int row, bool visible)
    {
        if (winBoxImages == null ||
            column < 0 || column >= winBoxImages.Count)
            return null;

        List<Image> images = winBoxImages[column]?.images;
        if (images == null || row < 0 || row >= images.Count)
            return null;

        Image box = images[row];
        if (box == null) return null;

        box.raycastTarget = false;

        if (visible)
        {
            Transform reel = box.transform.parent;
            if (reel != null)
            {
                if (reel.parent != null)
                    reel.parent.gameObject.SetActive(true);

                reel.gameObject.SetActive(true);
            }
        }

        box.gameObject.SetActive(visible);
        return box;
    }

    private void HideAllWinBoxes()
    {
        if (winBoxImages == null) return;

        foreach (ReelImages reel in winBoxImages)
        {
            if (reel?.images == null) continue;

            foreach (Image box in reel.images)
            {
                if (box == null) continue;
                box.raycastTarget = false;
                box.gameObject.SetActive(false);
            }
        }
    }

    private void BuildSymbolSpriteArray()
    {
        // Build the symbol sprite array from named sprite fields
        symbolSprites = new Sprite[12];
        symbolSprites[0] = symbol00JackSprite;
        symbolSprites[1] = symbol01QueenSprite;
        symbolSprites[2] = symbol02KingSprite;
        symbolSprites[3] = symbol03AceSprite;
        symbolSprites[4] = symbol04PickaxeSprite;
        symbolSprites[5] = symbol05BlueGemSprite;
        symbolSprites[6] = symbol06GreenGemSprite;
        symbolSprites[7] = symbol07OrangeGemSprite;
        symbolSprites[8] = symbol08RedGemSprite;
        symbolSprites[9] = symbol09WildSprite;
        symbolSprites[10] = symbol10ScatterSprite;
        symbolSprites[11] = symbol11BonusSprite;

        // Validate
        for (int i = 0; i < symbolSprites.Length; i++)
        {
            if (symbolSprites[i] == null)
            {
                Debug.LogError($"[SlotView] Symbol sprite at index {i} is not assigned in inspector!");
            }
        }

    }

    private void InitializeReels()
    {
        int rowCount = VisibleRowCount;
        reelCycleCount.Clear();

        currentDisplayMatrix = new List<List<int>>();
        for (int col = 0; col < 5; col++)
        {
            SetReelY(col, ReelStartY);
            var defaultCol = new List<int>();
            for (int r = 0; r < rowCount; r++)
            {
                Image sceneImage = GetNormalResultImage(col, r);
                defaultCol.Add(GetSymbolId(sceneImage != null ? sceneImage.sprite : null));
            }
            currentDisplayMatrix.Add(defaultCol);
            reelCycleCount.Add(0);
        }
    }

    #endregion

    #region Symbol Display

    private void SetResultSymbols(int columnIndex, List<int> visibleSymbolIds)
    {
        if (reelImagesList == null || columnIndex < 0 || columnIndex >= reelImagesList.Count)
        {
            Debug.LogError($"SetResultSymbols: Invalid column index {columnIndex}");
            return;
        }

        int rowCount = VisibleRowCount;

        if (visibleSymbolIds == null || visibleSymbolIds.Count != rowCount)
        {
            Debug.LogError($"SetResultSymbols: Invalid visibleSymbolIds count {visibleSymbolIds?.Count}, expected {rowCount}");
            return;
        }

        for (int row = 0; row < rowCount; row++)
        {
            Image resultImage = GetNormalResultImage(columnIndex, row);
            if (resultImage != null)
            {
                int symbolId = visibleSymbolIds[row];
                resultImage.gameObject.SetActive(true);
                resultImage.enabled = true;
                resultImage.sprite = GetSymbolSprite(symbolId);
                resultImage.preserveAspect = true;
                resultImage.transform.localScale = Vector3.one;
                Color color = resultImage.color;
                resultImage.color = new Color(color.r, color.g, color.b, 1f);
            }
        }
    }

    private Image GetNormalResultImage(int column, int row)
    {
        ResultReelImages reel = column switch
        {
            0 => reel1ResultImages,
            1 => reel2ResultImages,
            2 => reel3ResultImages,
            3 => reel4ResultImages,
            4 => reel5ResultImages,
            _ => null
        };

        if (reel == null) return null;

        return row switch
        {
            0 => reel.top,
            1 => reel.upperMiddle,
            2 => reel.lowerMiddle,
            3 => reel.bottom,
            _ => null
        };
    }

    private void HideAnimationColumn(int column)
    {
        if (column < 0 || column >= 5) return;

        for (int row = 0; row < VisibleRowCount; row++)
        {
            ResetSymbolScale(column, row);
        }
    }

    private void SetNormalResultVisible(int column, int row, bool visible)
    {
        Image image = GetNormalResultImage(column, row);
        if (image == null) return;

        image.DOKill();
        Color color = image.color;
        image.color = new Color(color.r, color.g, color.b, 1f);
        // Keep the cell in the VerticalLayoutGroup when its overlay is shown.
        image.enabled = visible;
    }

    private void StopAnimationOverlays()
    {
        HideAllWinBoxes();
        if (scatterGemStars) scatterGemStars.gameObject.SetActive(false);
        for (int col = 0; col < 5; col++)
            HideAnimationColumn(col);
    }

    private Sprite GetSymbolSprite(int symbolId)
    {
        if (symbolSprites == null || symbolSprites.Length == 0)
        {
            BuildSymbolSpriteArray();
        }

        if (symbolSprites == null || symbolSprites.Length == 0)
        {
            Debug.LogError("[SlotView] symbolSprites array is null or empty after BuildSymbolSpriteArray!");
            return null;
        }

        // Validate symbolId range (0-11)
        if (symbolId < 0 || symbolId >= symbolSprites.Length)
        {
            Debug.LogWarning($"[SlotView] Invalid symbolId {symbolId}, using default sprite 0. Total sprites: {symbolSprites.Length}");
            return symbolSprites[0];
        }

        if (symbolSprites[symbolId] == null)
        {
            Debug.LogError($"[SlotView] Symbol sprite for ID {symbolId} is null!");
            return symbolSprites[0];
        }

        return symbolSprites[symbolId];
    }

    private int GetSymbolId(Sprite sprite)
    {
        if (sprite != null && symbolSprites != null)
        {
            for (int symbolId = 0; symbolId < symbolSprites.Length; symbolId++)
            {
                if (symbolSprites[symbolId] == sprite) return symbolId;
            }
        }

        return 0;
    }

    #endregion

    #region Spin Animation

    internal void StartSpin()
    {
        if (isSpinning || !HasValidResultCells(true)) return;
        if (symbolInfoCard != null) symbolInfoCard.HideCard();

        KillAllTweens();
        pendingResultMatrix = null;
        isSpinning = true;
        manualStopRequested = false;
        AudioManager.Instance?.PlaySpinningReel();
        DisableAllOverlays();

        for (int column = 0; column < 5; column++)
        {
            reelCycleCount[column] = 0;
            reelHasStopped[column] = false;
            reelResultPrepared[column] = false;
            StartReelCycle(column);
        }
    }


    private void StartReelCycle(int columnIndex)
    {
        if (!isSpinning || columnIndex >= reelTransforms.Length) return;

        RectTransform reel = reelTransforms[columnIndex] as RectTransform;
        if (reel == null)
        {
            Debug.LogError($"[SlotView] Reel {columnIndex + 1} needs a RectTransform.");
            return;
        }

        // A one-second base tween lets timeScale express the configured speed.
        const float baseCycleDuration = 1f;
        reelCycleBaseDurations[columnIndex] = baseCycleDuration;
        SetReelY(columnIndex, ReelResetY);
        Tween cycleTween = reel
            .DOAnchorPosY(ReelEndY, baseCycleDuration)
            .SetLoops(-1, LoopType.Restart)
            .SetEase(Ease.Flash)
            .OnUpdate(() => TryApplyPendingReelResult(columnIndex))
            .OnStepComplete(() =>
            {
                if (!isSpinning) return;

                // Handles a frame that skips over the 95% trigger.
                TryApplyPendingReelResult(columnIndex, force: true);
                reelCycleCount[columnIndex]++;
            });

        if (spinTweens.Count <= columnIndex)
            spinTweens.Add(cycleTween);
        else
            spinTweens[columnIndex] = cycleTween;

        ApplyCurrentSpinSpeedToReel(columnIndex);
    }

    private void TryApplyPendingReelResult(int columnIndex, bool force = false)
    {
        if (!isSpinning ||
            columnIndex < 0 ||
            columnIndex >= reelResultPrepared.Length ||
            reelResultPrepared[columnIndex] ||
            pendingResultMatrix == null ||
            columnIndex >= pendingResultMatrix.Count)
            return;

        List<int> symbols = pendingResultMatrix[columnIndex];
        if (symbols == null || symbols.Count != VisibleRowCount)
            return;

        if (!force)
        {
            RectTransform reel = reelTransforms[columnIndex] as RectTransform;
            if (reel == null) return;

            float progress = Mathf.InverseLerp(
                ReelStartY, ReelEndY, reel.anchoredPosition.y);

            if (progress < ResultAssignmentProgress)
                return;
        }

        SetResultSymbols(columnIndex, symbols);
        reelResultPrepared[columnIndex] = true;
    }

    private void SetReelY(int columnIndex, float y)
    {
        if (reelTransforms == null || columnIndex >= reelTransforms.Length) return;
        RectTransform reel = reelTransforms[columnIndex] as RectTransform;
        if (reel == null) return;
        Vector2 position = reel.anchoredPosition;
        position.y = y;
        reel.anchoredPosition = position;
    }

    private bool SkipStopWaits()
    {
        return manualStopRequested ||
            (gameManager != null && gameManager.currentSpinSpeed == SpinSpeed.QuickSpin);
    }

    private float GetStopTimeScale()
    {
        if (gameManager == null || gameManager.currentSpinSpeed != SpinSpeed.Turbo)
            return 1f;

        return Mathf.Max(1f, turbo.movementSpeed / Mathf.Max(1f, normal.movementSpeed));
    }

    internal void RequestManualStop()
    {
        if (!isSpinning) return;
        manualStopRequested = true;
    }

    private void OnValidate()
    {
        normal ??= new SpinModeSettings(2, 1800f);
        turbo ??= new SpinModeSettings(2, 2600f);
        quick ??= new SpinModeSettings(1, 5200f);
        foreach (SpinModeSettings settings in new[] { normal, turbo, quick })
        {
            settings.resetsBeforeStopping = Mathf.Max(1, settings.resetsBeforeStopping);
            settings.movementSpeed = Mathf.Max(1f, settings.movementSpeed);
        }
    }

    private void Update()
    {
        if (!isSpinning) return;
        // Inspector edits also take effect during an active spin.
        for (int column = 0; column < 5; column++)
            ApplyCurrentSpinSpeedToReel(column);
    }

    internal void OnSpinSpeedChanged()
    {
        if (!isSpinning) return;

        for (int reelIndex = 0; reelIndex < reelCycleBaseDurations.Length; reelIndex++)
        {
            ApplyCurrentSpinSpeedToReel(reelIndex);
        }
    }

    private void ApplyCurrentSpinSpeedToReel(int reelIndex)
    {
        if (reelIndex < 0 || reelIndex >= reelCycleBaseDurations.Length ||
            reelIndex >= spinTweens.Count)
            return;

        Tween reelTween = spinTweens[reelIndex];
        float baseCycleDuration = reelCycleBaseDurations[reelIndex];
        if (baseCycleDuration <= 0f || reelTween == null || !reelTween.IsActive())
            return;

        SpinSpeed speed = gameManager != null
            ? gameManager.currentSpinSpeed
            : SpinSpeed.Normal;
        float targetCycleDuration = GetCycleDurationForSpeed(speed);
        float targetTimeScale = baseCycleDuration / targetCycleDuration;

        reelTween.timeScale = targetTimeScale;
    }

    private SpinModeSettings GetSpinSettings(SpinSpeed speed)
    {
        return speed switch
        {
            SpinSpeed.Turbo => turbo,
            SpinSpeed.QuickSpin => quick,
            _ => normal
        };
    }

    private float GetCycleDurationForSpeed(SpinSpeed speed)
    {
        return (ReelStartY - ReelEndY) /
            Mathf.Max(1f, GetSpinSettings(speed).movementSpeed);
    }

    #endregion

    #region Stop Spin

    internal void StopSpin(List<List<int>> resultMatrix, System.Action onComplete)
    {
        if (!isSpinning)
        {
            currentDisplayMatrix = resultMatrix;
            for (int col = 0; col < 5; col++)
            {
                SetResultSymbols(col, resultMatrix[col]);
                HideAnimationColumn(col);
                SetReelY(col, ReelStartY);
            }
            onComplete?.Invoke();
            return;
        }

        if (stopSpinCoroutine == null)
            stopSpinCoroutine = StartCoroutine(StopSpinSequence(resultMatrix, onComplete, false));
    }

    internal void StopSpinTogether(List<List<int>> resultMatrix, System.Action onComplete)
    {
        if (!isSpinning)
        {
            currentDisplayMatrix = resultMatrix;
            for (int col = 0; col < 5; col++)
            {
                SetResultSymbols(col, resultMatrix[col]);
                HideAnimationColumn(col);
                SetReelY(col, ReelStartY);
            }
            onComplete?.Invoke();
            return;
        }

        RequestManualStop();
        if (stopSpinCoroutine == null)
            stopSpinCoroutine = StartCoroutine(StopSpinSequence(resultMatrix, onComplete, true));
    }

    private IEnumerator StopSpinSequence(
        List<List<int>> resultMatrix,
        System.Action onComplete,
        bool stopTogether)
    {
        currentDisplayMatrix = resultMatrix;
        pendingResultMatrix = resultMatrix;
        if (stopTogether) RequestManualStop();

        for (int column = 0; column < 5; column++)
        {
            // Normal requests each reel's next boundary after a pause.
            // Fast uses timed spacing after the first reel's boundary.
            // Skip and manual Stop advance to the next reel after one frame.
            yield return StopSingleReel(column, resultMatrix[column]);
        }

        // Landings can overlap because launch spacing can be less than 0.25 seconds.
        // Keep game completion tied to the last actual tween completion.
        yield return new WaitUntil(() => System.Array.TrueForAll(reelHasStopped, stopped => stopped));
        isSpinning = false;
        stopSpinCoroutine = null;
        AudioManager.Instance?.StopSpinningReel();
        onComplete?.Invoke();
    }

    private IEnumerator StopSingleReel(
        int columnIndex,
        List<int> targetSymbols)
    {
        int cycleWhenRequested = reelCycleCount[columnIndex];
        while (true)
        {
            SpinSpeed speed = gameManager != null
                ? gameManager.currentSpinSpeed
                : SpinSpeed.Normal;
            int requiredResets = Mathf.Max(1, GetSpinSettings(speed).resetsBeforeStopping);
            bool minimumMet = manualStopRequested ||
                reelCycleCount[columnIndex] >= requiredResets;
            bool boundaryReady = SkipStopWaits() ||
                (speed == SpinSpeed.Turbo && columnIndex > 0) ||
                reelCycleCount[columnIndex] > cycleWhenRequested;
            if (minimumMet && boundaryReady) break;

            yield return null;
        }

        spinTweens[columnIndex]?.Kill();
        // Prevent live movement-speed changes from scaling the landing tween.
        reelCycleBaseDurations[columnIndex] = 0f;
        SetReelY(columnIndex, ReelStartY + LandingStartOffset);
        TryApplyPendingReelResult(columnIndex, force: true);
        HideAnimationColumn(columnIndex);

        RectTransform reel = (RectTransform)reelTransforms[columnIndex];
        spinTweens[columnIndex] = reel
            .DOAnchorPosY(ReelStartY, LandingDuration / GetStopTimeScale())
            .SetEase(Ease.OutBack)
            .SetSpeedBased(false)
            .OnComplete(() =>
            {
                reelHasStopped[columnIndex] = true;
                AudioManager.Instance?.PlayReelStop();
                PlayLandingSymbolSounds(targetSymbols);
            });

        float elapsed = 0f;
        while (true)
        {
            yield return null;
            elapsed += Time.deltaTime;

            float stopInterval = gameManager != null &&
                gameManager.currentSpinSpeed == SpinSpeed.Turbo &&
                columnIndex < reelHasStopped.Length - 1
                ? GetCycleDurationForSpeed(SpinSpeed.Normal) * 0.5f
                : NormalStopSpacing / GetStopTimeScale();
            if (elapsed >= stopInterval || SkipStopWaits()) break;
        }
    }

    private void PlayLandingSymbolSounds(IReadOnlyList<int> symbols)
    {
        var config = gameManager?.gameConfig;
        if (config == null || symbols == null) return;

        int rowCount = Mathf.Min(VisibleRowCount, symbols.Count);
        for (int row = 0; row < rowCount; row++)
        {
            if (symbols[row] == config.scatterSymbolId)
                AudioManager.Instance?.PlayScatterInReel();

            if (symbols[row] == config.bonusSymbolId)
                AudioManager.Instance?.PlayBonusInReel();
        }
    }

    #endregion

    #region Quick Spin

    internal void QuickStop(List<List<int>> resultMatrix, System.Action onComplete = null)
    {
        StopSpin(resultMatrix, onComplete);
    }

    #endregion

    #region Stop Symbol Animations

    internal IEnumerator AnimateAllScatters(int loopCount, int? symbolId = null)
    {
        KillWinTweens();

        int triggerId = symbolId ?? gameManager?.gameConfig?.FreeGameTriggerSymbolId ?? -1;
        if (scatterGemStars == null || currentDisplayMatrix == null || triggerId < 0)
            yield break;

        List<ImageAnimation> animations = new List<ImageAnimation>();
        List<Vector2Int> triggerPositions = new List<Vector2Int>();

        for (int col = 0; col < scatterGemStars.childCount; col++)
        {
            Transform reel = scatterGemStars.GetChild(col);
            bool reelHasTrigger = false;

            for (int row = 0; row < reel.childCount; row++)
            {
                Transform cell = reel.GetChild(row);
                bool isTrigger = col < currentDisplayMatrix.Count &&
                    currentDisplayMatrix[col] != null &&
                    row < currentDisplayMatrix[col].Count &&
                    currentDisplayMatrix[col][row] == triggerId;

                cell.gameObject.SetActive(isTrigger);

                if (isTrigger)
                    triggerPositions.Add(new Vector2Int(col, row));

                if (isTrigger && cell.TryGetComponent(out ImageAnimation animation))
                {
                    animations.Add(animation);
                    reelHasTrigger = true;
                }
            }

            reel.gameObject.SetActive(reelHasTrigger);
        }

        if (triggerPositions.Count == 0) yield break;

        DimSymbolsExcept(triggerPositions);
        foreach (Vector2Int position in triggerPositions)
        {
            SetWinBoxVisible(position.x, position.y, true);
        }

        scatterGemStars.gameObject.SetActive(animations.Count > 0);

        foreach (ImageAnimation animation in animations)
            animation.PlayAnimationLoops(loopCount);

        yield return new WaitWhile(() => animations.Exists(animation =>
            animation != null && animation.isActiveAndEnabled &&
            animation.currentAnimationState == ImageAnimation.ImageState.PLAYING));

        yield return null;
        scatterGemStars.gameObject.SetActive(false);
        HideAllWinBoxes();
        UndimAllSymbols();
    }

    #endregion

    #region Win Line Animation

    internal void ShowWinLineAnimation(List<WinLine> winLines, System.Action onComplete)
    {
        // Clear the previous win before presenting the new winning lines.
        HideWinLinePresentation();

        if (winLines == null || winLines.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        KillWinTweens();
        winAnimationCoroutine = StartCoroutine(PlayTwoPhaseWinLines(winLines, onComplete));
    }

    private IEnumerator PlayTwoPhaseWinLines(List<WinLine> winLines, System.Action onComplete)
    {
        const int multipleWinLineLoopCount = 2;
        const int winLinePresentationPassCount = 2;

        // ==========================================
        // PHASE 1: Show all winning icons at once without paylines.
        // ==========================================
        HashSet<int> allWinPositions = new HashSet<int>();
        foreach (var winLine in winLines)
        {
            if (winLine.positions != null)
            {
                foreach (int flatIndex in winLine.positions)
                {
                    allWinPositions.Add(flatIndex);
                }
            }
        }

        Debug.Log($"[PlayTwoPhaseWinLines] Phase 1: Showing all {allWinPositions.Count} winning icons at once for {winLines.Count} win lines");

        List<WinLine> displayWinLines = new List<WinLine>();
        foreach (WinLine winLine in winLines)
        {
            if (winLine.positions != null && winLine.positions.Count > 0)
                displayWinLines.Add(winLine);
        }

        // Display the server's total win in the middle amount text.
        double totalWin = 0;
        foreach (WinLine winLine in winLines) totalWin += winLine.winAmount;
        totalWin = gameManager?.lastResult?.winAmount ?? totalWin;
        if (totalWin > 0) ShowWinAmountAt(1, totalWin);

        // Preserve the initial all-wins presentation for two complete symbol
        // loops before moving into the individual winning-line sequence.
        yield return AnimateWinPositions(allWinPositions, multipleWinLineLoopCount);

        HideAllWinLineTexts();
        HideWinLinePresentation();

        // Invoke onComplete immediately after Phase 1 so game logic (Free Spins / Autoplay / Win complete) can proceed
        onComplete?.Invoke();

        // Skip Phase 2 while the server-authoritative free-spin trigger is being processed.
        bool hasSpecialFeature = gameManager != null && gameManager.lastResult != null &&
            gameManager.lastResult.freeSpinData != null &&
            gameManager.lastResult.freeSpinData.isTriggered;

        bool skipPhase2 = (gameManager != null && (gameManager.isInFreeSpins || gameManager.isAutoPlaying)) || hasSpecialFeature;
        if (skipPhase2)
        {
            KillWinTweens(false);
            yield break;
        }

        if (displayWinLines.Count == 0)
        {
            KillWinTweens(false);
            yield break;
        }

        // ==========================================
        // PHASE 2: Show two complete passes through the individual win lines.
        // ==========================================
        for (int pass = 0; pass < winLinePresentationPassCount; pass++)
        {
            foreach (WinLine winLine in displayWinLines)
            {
                HideAllWinLineTexts();
                HideWinLinePresentation();

                ShowWinLinePresentation(winLine);

                yield return AnimateWinPositions(
                    winLine.positions,
                    multipleWinLineLoopCount);
            }
        }

        // PHASE 3: Animate all winning symbols together without paylines until the next spin.
        HideAllWinLineTexts();
        HideWinLinePresentation();
        if (totalWin > 0) ShowWinAmountAt(1, totalWin, animate: false);

        yield return AnimateWinPositions(
            allWinPositions,
            multipleWinLineLoopCount,
            continueUntilNextSpin: true);
    }

    private IEnumerator AnimateWinPositions(
        IEnumerable<int> flatPositions,
        int loopCountTarget,
        bool continueUntilNextSpin = false,
        bool dimSymbols = true)
    {
        if (flatPositions == null) yield break;

        loopCountTarget = Mathf.Max(1, loopCountTarget);

        List<Vector2Int> activePositions = new List<Vector2Int>();
        List<ImageAnimation> animations = new List<ImageAnimation>();
        HashSet<int> preparedPositions = new HashSet<int>();

        Canvas.ForceUpdateCanvases();

        foreach (int flatIndex in flatPositions)
        {
            if (flatIndex < 0 ||
                flatIndex >= 5 * VisibleRowCount ||
                !preparedPositions.Add(flatIndex))
                continue;

            int column = flatIndex % 5;
            int row = flatIndex / 5;

            if (!TryPrepareWinSymbol(column, row)) continue;

            activePositions.Add(new Vector2Int(column, row));
        }

        if (dimSymbols)
            DimSymbolsExcept(activePositions);

        foreach (Vector2Int position in activePositions)
        {
            Image box = SetWinBoxVisible(position.x, position.y, true);

            if (box != null &&
                box.TryGetComponent(out ImageAnimation animation))
            {
                animations.Add(animation);
            }
        }

        yield return new WaitWhile(() => animations.Exists(animation =>
            animation != null &&
            animation.isActiveAndEnabled &&
            animation.currentAnimationState == ImageAnimation.ImageState.PLAYING &&
            animation.CompletedLoopCount < loopCountTarget));

        while (continueUntilNextSpin && activePositions.Count > 0)
            yield return null;

        foreach (Vector2Int position in activePositions)
        {
            ResetSymbolScale(position.x, position.y);
        }
    }

    private void ShowWinLineTextOnIcon(int col, int row, double winAmount)
    {
        Image symbolImage = GetNormalResultImage(col, row);
        if (symbolImage == null) return;

        Transform textTransform = symbolImage.transform.Find("WinLineText");
        if (textTransform != null)
        {
            var tmpText = textTransform.GetComponent<TMPro.TMP_Text>();
            if (tmpText != null)
            {
                tmpText.text = winAmount.ToString("0.###");
            }
            AnimateTextScaleAppear(textTransform);
        }
    }

    private void HideAllWinLineTexts()
    {
        for (int col = 0; col < 5; col++)
        {
            for (int row = 0; row < VisibleRowCount; row++)
            {
                Image image = GetNormalResultImage(col, row);
                if (image != null)
                {
                    Transform textTransform = image.transform.Find("WinLineText");
                    if (textTransform != null)
                    {
                        textTransform.DOKill();
                        textTransform.localScale = Vector3.one;
                        textTransform.gameObject.SetActive(false);
                    }
                }
            }
        }
    }

    private void ShowWinLinePresentation(WinLine winLine)
    {
        HideWinLinePresentation();
        if (winLine == null || winLine.positions == null || winLine.positions.Count == 0) return;

        ActivateWinLine(winLine);

        // Select the existing amount text on the row where the line crosses the middle reel.
        ShowWinAmountAt(GetWinAmountRow(winLine), winLine.winAmount);
    }

    private void ActivateWinLine(WinLine winLine)
    {
        if (!showWinLineArt || winLine == null ||
            winLine.lineId < 0 || winLine.positions == null ||
            winLine.positions.Count == 0)
            return;

        // Server lineIndex is zero-based, matching Line1 through Line20.
        int lineIndex = winLine.lineId;
        if (winLineObjects != null && lineIndex < winLineObjects.Count &&
            winLineObjects[lineIndex] != null)
        {
            winLineObjects[lineIndex].SetActive(true);
        }
        else if (paylineGraphic != null)
        {
            ShowPayline(winLine);
        }
    }

    private RectTransform WinCell(int column, int row)
    {
        if (winBoxImages == null || column < 0 || column >= winBoxImages.Count) return null;
        List<Image> images = winBoxImages[column]?.images;
        if (images == null || row < 0 || row >= images.Count || images[row] == null) return null;
        return images[row].rectTransform;
    }

    private static readonly Vector3[] cellCorners = new Vector3[4];

    // The whole payline (all five reels) through the cell centres; winning cells are passed so the
    // line is drawn faint inside them.
    private void ShowPayline(WinLine winLine)
    {
        RectTransform space = paylineGraphic.rectTransform;
        List<List<int>> paylines = gameManager?.gameConfig?.paylines;
        List<int> pattern = paylines != null && winLine.lineId >= 0 && winLine.lineId < paylines.Count
            ? paylines[winLine.lineId] : null;

        var linePoints = new List<Vector2>();
        if (pattern != null)
        {
            for (int column = 0; column < 5 && column < pattern.Count; column++)
            {
                RectTransform cell = WinCell(column, Mathf.Clamp(pattern[column], 0, VisibleRowCount - 1));
                if (cell != null) linePoints.Add(space.InverseTransformPoint(cell.TransformPoint(cell.rect.center)));
            }
        }

        var winningCells = new List<Rect>();
        var sorted = new List<int>(winLine.positions);
        sorted.Sort((a, b) => (a % 5).CompareTo(b % 5));
        foreach (int flat in sorted)
        {
            RectTransform cell = WinCell(flat % 5, flat / 5);
            if (cell == null) continue;
            cell.GetWorldCorners(cellCorners);
            Vector2 min = space.InverseTransformPoint(cellCorners[0]);
            Vector2 max = space.InverseTransformPoint(cellCorners[2]);
            winningCells.Add(Rect.MinMaxRect(min.x, min.y, max.x, max.y));
            if (pattern == null) linePoints.Add((min + max) * 0.5f);
        }

        paylineGraphic.Show(linePoints, winningCells);
    }

    // Present the amount using the scene's configured text for the row.
    private void ShowWinAmountAt(int row, double target, bool animate = true)
    {
        int amountRow = Mathf.Clamp(row, 0, VisibleRowCount - 1);
        TMPro.TMP_Text amountText = amountRow switch
        {
            0 => winAmountTopText,
            1 => winAmountMidText,
            2 => winAmountLowerMidText,
            _ => winAmountBottomText
        };

        if (amountText != null)
        {
            if (amountText.spriteAsset == null && winAmountTopText != null)
                amountText.spriteAsset = winAmountTopText.spriteAsset;

            amountText.richText = true;
            int decimals = 2; // always two decimals, as in the live game (0.10, 1.20)
            amountText.text = ToSpriteDigits(animate ? 0 : target, decimals);
            amountText.transform.localScale = Vector3.one;
            amountText.gameObject.SetActive(true);
            if (winAmountGroup) winAmountGroup.SetActive(true);

            if (!animate) return;

            // Gemstone: count up from 0 with a pop, like the reference.
            TMPro.TMP_Text textRef = amountText;
            Tween count = DOTween.To(() => 0d, v => textRef.text = ToSpriteDigits(v, decimals), target, winAmountCountDuration)
                .SetEase(Ease.OutQuad)
                .OnComplete(() => textRef.text = ToSpriteDigits(target, decimals));
            winTweens.Add(count);
            AnimateTextScaleAppear(amountText.transform, 1.25f, 0.18f, 0.12f);
        }
    }


    private static int CountDecimals(double value)
    {
        string text = value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        int dot = text.IndexOf('.');
        return dot < 0 ? 0 : text.Length - dot - 1;
    }

    private static string ToSpriteDigits(double value, int decimals)
    {
        string amount = value.ToString("F" + decimals, System.Globalization.CultureInfo.InvariantCulture);
        var builder = new System.Text.StringBuilder(amount.Length * 11);
        foreach (char character in amount)
        {
            if (character >= '0' && character <= '9')
                builder.Append("<sprite=").Append(character - '0').Append('>');
            else if (character == '.')
                builder.Append("<sprite=10>");
        }
        return builder.ToString();
    }

    // Gemstone: grey out every visible symbol that is not part of the current win.
    private void DimSymbolsExcept(List<Vector2Int> winningPositions)
    {
        var keep = new HashSet<Vector2Int>(winningPositions ?? new List<Vector2Int>());
        // With the dark cells in place the whole cell is darkened (symbol and background), like the
        // live game; the symbol tint is only the fallback.
        bool useCells = winDimCells != null;
        if (useCells)
        {
            winDimCells.gameObject.SetActive(true);
            for (int i = 0; i < winDimCells.childCount; i++)
                winDimCells.GetChild(i).gameObject.SetActive(!keep.Contains(new Vector2Int(i / 3, i % 3)));
        }
        for (int col = 0; col < 5; col++)
        {
            for (int row = 0; row < VisibleRowCount; row++)
            {
                Image image = GetNormalResultImage(col, row);
                if (image == null) continue;
                Color tint = useCells || keep.Contains(new Vector2Int(col, row)) ? Color.white : nonWinningSymbolTint;
                image.color = new Color(tint.r, tint.g, tint.b, image.color.a);
            }
        }
        symbolsDimmed = true;
    }

    private void UndimAllSymbols()
    {
        if (winDimCells != null) winDimCells.gameObject.SetActive(false);
        if (!symbolsDimmed) return;
        for (int col = 0; col < 5; col++)
        {
            for (int row = 0; row < VisibleRowCount; row++)
            {
                Image image = GetNormalResultImage(col, row);
                if (image != null) image.color = new Color(1f, 1f, 1f, image.color.a);
            }
        }
        symbolsDimmed = false;
    }

    private int GetWinAmountRow(WinLine winLine)
    {
        int centerReelIndex = gameManager != null && gameManager.gameConfig != null
            ? gameManager.gameConfig.reelCount / 2
            : 2;

        // Use the complete configured payline rather than only the winning
        // symbols. A partial win can stop before the centre reel, while its
        // line still crosses Top, Mid, or Bottom there.
        List<List<int>> paylines = gameManager?.gameConfig?.paylines;
        if (paylines != null &&
            winLine.lineId >= 0 && winLine.lineId < paylines.Count &&
            paylines[winLine.lineId] != null &&
            centerReelIndex >= 0 && centerReelIndex < paylines[winLine.lineId].Count)
        {
            return Mathf.Clamp(paylines[winLine.lineId][centerReelIndex], 0, VisibleRowCount - 1);
        }

        // Safe fallback for incomplete configuration data.
        foreach (int flatIndex in winLine.positions)
        {
            if (flatIndex % 5 == centerReelIndex)
            {
                return Mathf.Clamp(flatIndex / 5, 0, VisibleRowCount - 1);
            }
        }

        return Mathf.Clamp(winLine.positions[0] / 5, 0, VisibleRowCount - 1);
    }

    private void HideWinLinePresentation()
    {
        foreach (Tween tween in winTweens)
        {
            tween?.Kill();
        }
        winTweens.Clear();

        if (paylineGraphic != null) paylineGraphic.Hide();
        if (winLineObjects != null)
        {
            foreach (GameObject lineObject in winLineObjects)
            {
                if (lineObject != null) lineObject.SetActive(false);
            }
        }

        if (winAmountTopText) winAmountTopText.gameObject.SetActive(false);
        if (winAmountMidText) winAmountMidText.gameObject.SetActive(false);
        if (winAmountLowerMidText) winAmountLowerMidText.gameObject.SetActive(false);
        if (winAmountBottomText) winAmountBottomText.gameObject.SetActive(false);
        if (winAmountGroup) winAmountGroup.SetActive(false);
    }

    private void AnimateTextScaleAppear(Transform textTransform, float popScale = 1.2f, float durationUp = 0.15f, float durationDown = 0.10f)
    {
        if (textTransform == null) return;
        textTransform.DOKill();
        textTransform.localScale = Vector3.zero;
        textTransform.gameObject.SetActive(true);

        Sequence seq = DOTween.Sequence();
        seq.Append(textTransform.DOScale(popScale, durationUp).SetEase(Ease.OutQuad));
        seq.Append(textTransform.DOScale(1.0f, durationDown).SetEase(Ease.InQuad));
        winTweens.Add(seq);
    }
    private void ResetSymbolScale(int col, int row)
    {
        SetWinBoxVisible(col, row, false);
        Image resultImage = GetNormalResultImage(col, row);
        if (resultImage != null)
        {
            resultImage.DOKill();
            resultImage.gameObject.SetActive(true);
            resultImage.transform.localScale = Vector3.one;
            // Restore alpha to full opacity
            Color c = resultImage.color;
            resultImage.color = new Color(c.r, c.g, c.b, 1f);
        }

        if (resultImage != null && currentDisplayMatrix != null && col < currentDisplayMatrix.Count &&
            currentDisplayMatrix[col] != null && row < currentDisplayMatrix[col].Count)
            resultImage.sprite = GetSymbolSprite(currentDisplayMatrix[col][row]);
        SetNormalResultVisible(col, row, true);
    }


    // Stops the win presentation at once (used when the player spins during it).
    internal void SkipWinPresentation()
    {
        KillWinTweens(true);
    }

    private void KillWinTweens(bool stopCoroutine = true)
    {
        HideAllWinBoxes();

        if (stopCoroutine && winAnimationCoroutine != null)
        {
            StopCoroutine(winAnimationCoroutine);
            winAnimationCoroutine = null;
        }

        StopAnimationOverlays();
        UndimAllSymbols();

        HideAllWinLineTexts();
        HideWinLinePresentation();
    }

    #endregion


    internal List<List<int>> GetCurrentDisplayMatrix()
    {
        return currentDisplayMatrix;
    }

    internal bool IsSpinning()
    {
        return isSpinning;
    }


    private void KillAllTweens()
    {
        if (stopSpinCoroutine != null)
        {
            StopCoroutine(stopSpinCoroutine);
            stopSpinCoroutine = null;
        }

        foreach (var tween in spinTweens)
        {
            tween?.Kill();
        }
        spinTweens.Clear();

        for (int reelIndex = 0; reelIndex < reelCycleBaseDurations.Length; reelIndex++)
        {
            reelCycleBaseDurations[reelIndex] = 0f;
        }

        KillWinTweens();
    }

    #region Cleanup

    private void OnDestroy()
    {
        if (isSpinning)
            AudioManager.Instance?.StopSpinningReel();

        KillAllTweens();
    }

    #endregion
}

[System.Serializable]
public class ReelImages
{
    public List<Image> images = new List<Image>(16);
}
