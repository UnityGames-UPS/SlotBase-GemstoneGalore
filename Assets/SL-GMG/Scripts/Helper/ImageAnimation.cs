using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ImageAnimation : MonoBehaviour
{
    public enum ImageState
    {
        NONE,
        PLAYING,
        PAUSED
    }

    public static ImageAnimation Instance;

    public List<Sprite> textureArray;
    public Image rendererDelegate;
    public bool useSharedMaterial = true;
    public bool doLoopAnimation = true;
    
    public System.Action<int> onLoopComplete;
    private int currentLoopCount = 0;

    public int CompletedLoopCount => currentLoopCount;
    
    [SerializeField] private bool StartOnAwake;
    [SerializeField] private bool StartonEnable;

    [HideInInspector]
    public ImageState currentAnimationState;

    private int indexOfTexture;
    private float idealFrameRate = 0.0416666679f; // ~24 fps
    private float delayBetweenAnimation;
    private float synchronizedLoopDuration = -1f;

    public float AnimationSpeed = 5f;
    public float delayBetweenLoop;

    [Header("Triggered Animation")]
    public List<Sprite> triggeredTextureArray = new List<Sprite>();
    public float triggeredAnimationSpeed = 5f;
    public bool loopTriggeredAnimation = false;

    private bool isTriggeredAnimation;
    private int playbackVersion;
    private int playbackLoopLimit;

    private List<Sprite> ActiveFrames =>
        isTriggeredAnimation ? triggeredTextureArray : textureArray;

    /// <summary>
    /// Makes one full pass through textureArray take the supplied duration,
    /// regardless of how many frames that animation contains.
    /// </summary>
    public void SetLoopDuration(float duration)
    {
        synchronizedLoopDuration = Mathf.Max(0.01f, duration);
        delayBetweenLoop = 0f;
    }

    public void ClearLoopDuration()
    {
        synchronizedLoopDuration = -1f;
    }

    public bool HasAnimationFrames()
    {
        EnsureRenderer();
        return rendererDelegate != null && textureArray != null && textureArray.Count > 0;
    }

    public void BeginSynchronizedPlayback()
    {
        if (!HasAnimationFrames()) return;

        CancelAnimationProcess();
        isTriggeredAnimation = false;
        playbackLoopLimit = 0;
        currentLoopCount = 0;
        currentAnimationState = ImageState.PLAYING;
        SetSynchronizedTime(0f, 1f);
    }

    public void SetSynchronizedTime(float elapsedTime, float loopDuration)
    {
        if (isTriggeredAnimation || !HasAnimationFrames()) return;

        float safeLoopDuration = Mathf.Max(0.01f, loopDuration);
        float normalizedTime = Mathf.Repeat(Mathf.Max(0f, elapsedTime), safeLoopDuration) / safeLoopDuration;
        int frameIndex = Mathf.Min(textureArray.Count - 1, Mathf.FloorToInt(normalizedTime * textureArray.Count));

        indexOfTexture = frameIndex;
        rendererDelegate.sprite = textureArray[frameIndex];
    }

    public void EndSynchronizedPlayback()
    {
        CancelAnimationProcess();
        currentAnimationState = ImageState.NONE;
        currentLoopCount = 0;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        EnsureRenderer();
        if (StartOnAwake)
        {
            StartAnimation();
        }
    }

    private void EnsureRenderer()
    {
        if (rendererDelegate == null)
        {
            rendererDelegate = GetComponent<Image>();
        }
    }

    void Start()
    {
        EnsureRenderer();
    }

    private void OnEnable()
    {
        EnsureRenderer();
        if (StartonEnable)
        {
            StartAnimation();
        }
    }

    private void OnDisable()
    {
        StopAnimation();
    }

    private void AnimationProcess()
    {
        List<Sprite> frames = ActiveFrames;

        if (currentAnimationState != ImageState.PLAYING ||
            frames == null || frames.Count == 0)
            return;

        SetTextureOfIndex();
        indexOfTexture++;

        if (indexOfTexture >= frames.Count)
        {
            indexOfTexture = 0;
            currentLoopCount++;

            int version = playbackVersion;
            onLoopComplete?.Invoke(currentLoopCount);

            if (version != playbackVersion) return;

            bool shouldLoop = playbackLoopLimit > 0
                ? currentLoopCount < playbackLoopLimit
                : isTriggeredAnimation
                    ? loopTriggeredAnimation
                    : doLoopAnimation;

            if (shouldLoop)
            {
                Invoke(nameof(AnimationProcess), delayBetweenAnimation + delayBetweenLoop);
            }
            else
            {
                currentAnimationState = ImageState.NONE;
            }
        }
        else
        {
            Invoke(nameof(AnimationProcess), delayBetweenAnimation);
        }
    }

    public void StartAnimation()
    {
        StartPlayback(false);
    }

    public void PlayTriggeredAnimation()
    {
        if (isActiveAndEnabled)
            StartPlayback(true);
    }

    public void PlayAnimationLoops(int loopCount)
    {
        if (isActiveAndEnabled)
            StartPlayback(false, Mathf.Max(1, loopCount));
    }

    private void StartPlayback(bool triggered, int loopLimit = 0)
    {
        List<Sprite> frames = triggered ? triggeredTextureArray : textureArray;
        if (frames == null || frames.Count == 0) return;

        EnsureRenderer();
        if (rendererDelegate == null) return;

        CancelAnimationProcess();
        isTriggeredAnimation = triggered;
        playbackLoopLimit = loopLimit;
        currentLoopCount = 0;
        currentAnimationState = ImageState.PLAYING;

        RevertToInitialState();

        float speed = triggered
            ? Mathf.Max(0.01f, triggeredAnimationSpeed)
            : AnimationSpeed;

        delayBetweenAnimation = !triggered && synchronizedLoopDuration > 0f
            ? synchronizedLoopDuration / frames.Count
            : idealFrameRate * frames.Count / speed;
        if (delayBetweenAnimation <= 0) delayBetweenAnimation = 0.05f;

        Invoke(nameof(AnimationProcess), delayBetweenAnimation);
    }

    private void CancelAnimationProcess()
    {
        CancelInvoke(nameof(AnimationProcess));
        playbackVersion++;
    }

    public void PlayAnimation()
    {
        StartAnimation();
    }

    public void Play()
    {
        StartAnimation();
    }

    public void PauseAnimation()
    {
        if (currentAnimationState == ImageState.PLAYING)
        {
            CancelAnimationProcess();
            currentAnimationState = ImageState.PAUSED;
        }
    }

    public void ResumeAnimation()
    {
        if (currentAnimationState == ImageState.PAUSED && !IsInvoking(nameof(AnimationProcess)))
        {
            Invoke(nameof(AnimationProcess), delayBetweenAnimation);
            currentAnimationState = ImageState.PLAYING;
        }
    }

    public void StopAnimation()
    {
        if (currentAnimationState != ImageState.NONE || isTriggeredAnimation)
        {
            CancelAnimationProcess();
            isTriggeredAnimation = false;
            RevertToInitialState();
            currentAnimationState = ImageState.NONE;
            currentLoopCount = 0;
        }
    }

    public void RevertToInitialState()
    {
        indexOfTexture = 0;
        SetTextureOfIndex();
    }

    private void SetTextureOfIndex()
    {
        List<Sprite> frames = ActiveFrames;
        if (frames == null || frames.Count == 0 || indexOfTexture < 0 || indexOfTexture >= frames.Count) return;

        EnsureRenderer();
        if (rendererDelegate != null)
        {
            rendererDelegate.sprite = frames[indexOfTexture];
        }
    }
}
