using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// UI sparkle effects built from a small pool of Images under this RectTransform:
//  - Play: stars and glowing dots floating over the area for a while (bonus trigger)
//  - Burst: a quick glitter burst flying out from one point (picking a gem or TNT)
//  - Shockwave: a white flash with an expanding ring (bonus symbols landing)
[RequireComponent(typeof(RectTransform))]
public class SparkleBurst : MonoBehaviour
{
    [SerializeField] private Sprite starSprite;
    [SerializeField] private Sprite dotSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField, Min(1)] private int poolSize = 70;
    [SerializeField] private Vector2 starSize = new Vector2(36f, 80f);
    [SerializeField] private Vector2 dotSize = new Vector2(22f, 46f);
    [SerializeField, Range(0f, 1f)] private float starShare = 0.5f;
    [SerializeField] private float spawnInterval = 0.05f;
    [SerializeField] private Vector2 lifetime = new Vector2(0.9f, 1.8f);
    [SerializeField] private float drift = 120f;
    [SerializeField] private Color[] dotTints =
    {
        new Color(1f, 1f, 1f, 1f), new Color(1f, 0.78f, 0.62f, 1f), new Color(1f, 0.95f, 0.45f, 1f)
    };

    private readonly List<Image> pool = new List<Image>();
    private Coroutine running;

    private void Awake()
    {
        for (int i = 0; i < poolSize; i++)
        {
            var go = new GameObject("Sparkle", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            go.SetActive(false);
            pool.Add(image);
        }
    }

    public void Play(float seconds)
    {
        if (!isActiveAndEnabled) return;
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Run(seconds));
    }

    public void Stop()
    {
        if (running != null) StopCoroutine(running);
        running = null;
        foreach (Image image in pool)
        {
            if (image == null) continue;
            image.rectTransform.DOKill();
            image.DOKill();
            image.gameObject.SetActive(false);
        }
    }

    // Glitter flying out from a point (world position).
    public void Burst(Vector3 worldPosition, int count = 14, float radius = 150f)
    {
        if (!isActiveAndEnabled) return;
        Vector2 origin = transform.InverseTransformPoint(worldPosition);
        for (int i = 0; i < count; i++)
        {
            Image image = Take();
            if (image == null) return;
            bool star = Random.value < 0.6f;
            float size = star ? Random.Range(starSize.x, starSize.y) : Random.Range(dotSize.x, dotSize.y);
            Setup(image, star ? starSprite : dotSprite, origin, size, star ? Color.white : Tint());
            float life = Random.Range(0.45f, 0.85f);
            Vector2 target = origin + Random.insideUnitCircle.normalized * Random.Range(radius * 0.4f, radius);
            Animate(image, target, life, star);
        }
    }

    // White flash and an expanding ring at a point (world position).
    public void Shockwave(Vector3 worldPosition, float size = 420f)
    {
        if (!isActiveAndEnabled) return;
        Vector2 origin = transform.InverseTransformPoint(worldPosition);

        Image flash = Take();
        if (flash != null)
        {
            Setup(flash, dotSprite, origin, size * 0.55f, Color.white);
            flash.rectTransform.localScale = Vector3.one * 0.3f;
            flash.rectTransform.DOScale(1f, 0.18f).SetEase(Ease.OutQuad);
            flash.DOFade(0f, 0.3f).SetDelay(0.15f).OnComplete(() => flash.gameObject.SetActive(false));
        }

        Image ring = ringSprite != null ? Take() : null;
        if (ring != null)
        {
            Setup(ring, ringSprite, origin, size, new Color(1f, 1f, 1f, 0.55f));
            ring.rectTransform.localScale = Vector3.one * 0.25f;
            ring.rectTransform.DOScale(1f, 0.6f).SetEase(Ease.OutCubic);
            ring.DOFade(0f, 0.35f).SetDelay(0.25f).OnComplete(() => ring.gameObject.SetActive(false));
        }
    }

    private IEnumerator Run(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            Spawn();
            yield return new WaitForSeconds(spawnInterval);
        }
        running = null;
    }

    private void Spawn()
    {
        Image image = Take();
        if (image == null) return;

        Rect area = ((RectTransform)transform).rect;
        bool star = Random.value < starShare;
        float size = star ? Random.Range(starSize.x, starSize.y) : Random.Range(dotSize.x, dotSize.y);
        Vector2 origin = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
        Setup(image, star ? starSprite : dotSprite, origin, size, star ? Color.white : Tint());

        float life = Random.Range(lifetime.x, lifetime.y);
        Vector2 target = origin + new Vector2(Random.Range(-drift, drift) * 0.5f, Random.Range(drift * 0.3f, drift));
        Animate(image, target, life, star);
    }

    private Image Take() => pool.Find(i => i != null && !i.gameObject.activeSelf);

    private Color Tint() => dotTints != null && dotTints.Length > 0 ? dotTints[Random.Range(0, dotTints.Length)] : Color.white;

    private static void Setup(Image image, Sprite sprite, Vector2 position, float size, Color tint)
    {
        RectTransform rt = image.rectTransform;
        rt.DOKill();
        image.DOKill();
        image.sprite = sprite;
        image.color = tint;
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = position;
        rt.localScale = Vector3.zero;
        rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 45f));
        image.transform.SetAsLastSibling();
        image.gameObject.SetActive(true);
    }

    private static void Animate(Image image, Vector2 target, float life, bool spin)
    {
        RectTransform rt = image.rectTransform;
        rt.DOAnchorPos(target, life).SetEase(Ease.OutSine);
        rt.DOScale(1f, life * 0.35f).SetEase(Ease.OutBack);
        if (spin) rt.DOLocalRotate(new Vector3(0f, 0f, rt.localEulerAngles.z + Random.Range(-90f, 90f)), life);
        image.DOFade(0f, life * 0.45f).SetDelay(life * 0.55f)
            .OnComplete(() => image.gameObject.SetActive(false));
    }

    private void OnDisable() => Stop();
}
