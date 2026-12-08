using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(TextMeshProUGUI))]
public sealed class CoinRewardAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Image targetIcon;
    [SerializeField] private RectTransform effectsLayer;
    [SerializeField] private Sprite starSprite;

    [Header("Flight")]
    [SerializeField, Min(1)] private int starCount = 6;
    [SerializeField, Min(1f)] private float starSize = 56f;
    [SerializeField, Min(0.01f)] private float flightDuration = 0.48f;
    [SerializeField, Min(0f)] private float spawnInterval = 0.055f;
    [SerializeField, Min(0f)] private float arcHeight = 140f;
    [SerializeField, Min(0f)] private float spread = 40f;
    [SerializeField, Min(0.1f)] private float arrivalScale = 0.55f;

    [Header("Counter Feedback")]
    [SerializeField, Min(0.01f)] private float pulseDuration = 0.18f;
    [SerializeField, Min(1f)] private float pulseScale = 1.16f;
    [SerializeField] private bool playRewardSound = true;

    private struct Reward
    {
        public Vector2 SourceScreen;
        public int From;
        public int To;
    }

    private sealed class FlyingStar
    {
        public RectTransform Rect;
        public Vector2 Start;
        public Vector2 Control;
        public bool Arrived;
    }

    private readonly Queue<Reward> pending = new Queue<Reward>();
    private readonly List<FlyingStar> activeStars = new List<FlyingStar>();
    private TMP_Text counter;
    private Canvas rootCanvas;
    private RectTransform ownedLayer;
    private Coroutine routine;
    private int expectedBalance;
    private int displayedBalance;
    private Vector3 iconBaseScale;
    private bool iconPulsing;

    public bool IsPlaying => routine != null;

    private void Awake()
    {
        counter = GetComponent<TMP_Text>();
        Canvas canvas = GetComponentInParent<Canvas>();
        rootCanvas = canvas != null ? canvas.rootCanvas : null;
    }

    private void OnEnable()
    {
        SyncBalance();
    }

    private void OnDisable()
    {
        CancelAndSync();
    }

    private void OnDestroy()
    {
        if (ownedLayer != null)
            Destroy(ownedLayer.gameObject);
    }

    // All HUD writers can call this instead of writing text directly.
    public static void RefreshCounter(TMP_Text text)
    {
        if (text == null) return;
        CoinRewardAnimator animator = text.GetComponent<CoinRewardAnimator>();
        if (animator != null && animator.isActiveAndEnabled)
            animator.SyncBalance();
        else
            text.text = FormatCoins(PlayerResources.GetCoins());
    }

    // Call immediately AFTER granting and BEFORE rebuilding the source UI.
    // This method never grants any currency itself.
    public static void Play(TMP_Text text, RectTransform source, int previousBalance)
    {
        if (text == null) return;
        CoinRewardAnimator animator = text.GetComponent<CoinRewardAnimator>();
        if (animator != null && animator.isActiveAndEnabled)
            animator.Enqueue(source, previousBalance);
        else
            RefreshCounter(text);
    }

    private Camera EventCamera(Canvas canvas)
    {
        if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            return null;
        return canvas.worldCamera;
    }

    private static string FormatCoins(int value)
{
    return value.ToString(
        "N0",
        System.Globalization.CultureInfo.InvariantCulture
    ).Replace(",", "\u00A0");
}

    private bool EnsureLayer()
    {
        if (rootCanvas == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            rootCanvas = canvas != null ? canvas.rootCanvas : null;
        }
        if (rootCanvas == null) return false;
        if (effectsLayer == null)
        {
            GameObject layer = new GameObject("RewardFXLayer", typeof(RectTransform));
            ownedLayer = layer.GetComponent<RectTransform>();
            effectsLayer = ownedLayer;
            effectsLayer.SetParent(rootCanvas.transform, false);
            effectsLayer.anchorMin = Vector2.zero;
            effectsLayer.anchorMax = Vector2.one;
            effectsLayer.offsetMin = Vector2.zero;
            effectsLayer.offsetMax = Vector2.zero;
            effectsLayer.pivot = new Vector2(0.5f, 0.5f);
        }
        if (!effectsLayer.gameObject.activeInHierarchy) return false;
        effectsLayer.SetAsLastSibling();
        return true;
    }

    private bool TryLocal(Vector2 screen, out Vector2 local)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(
            effectsLayer, screen, EventCamera(rootCanvas), out local);
    }

    private Vector2 ScreenCenter(RectTransform rect)
    {
        Canvas canvas = rect.GetComponentInParent<Canvas>();
        return RectTransformUtility.WorldToScreenPoint(
            EventCamera(canvas != null ? canvas.rootCanvas : rootCanvas),
            rect.TransformPoint(rect.rect.center));
    }

    private Vector2 TargetScreen()
    {
        return ScreenCenter(targetIcon != null ? targetIcon.rectTransform : counter.rectTransform);
    }

    private void Enqueue(RectTransform source, int previousBalance)
    {
        int actual = PlayerResources.GetCoins();
        if (actual <= previousBalance)
        {
            SyncBalance();
            return;
        }
        if (source == null || targetIcon == null ||
            (starSprite == null && targetIcon.sprite == null) || !EnsureLayer())
        {
            CancelAndSync();
            return;
        }

        // If an unrelated balance change occurred, do not animate stale values.
        if (IsPlaying && previousBalance != expectedBalance)
            CancelAndSync();

        if (!IsPlaying)
            WriteCounter(previousBalance);

        pending.Enqueue(new Reward
        {
            SourceScreen = ScreenCenter(source),
            From = previousBalance,
            To = actual
        });
        expectedBalance = actual;
        if (!IsPlaying)
            routine = StartCoroutine(PlayQueue());
    }

    private void SyncBalance()
    {
        if (counter == null) counter = GetComponent<TMP_Text>();
        int actual = PlayerResources.GetCoins();
        if (IsPlaying && actual == expectedBalance) return;
        if (IsPlaying) CancelAndSync();
        else
        {
            expectedBalance = actual;
            WriteCounter(actual);
        }
    }

    private void LateUpdate()
    {
        if (!IsPlaying) return;
        if (PlayerResources.GetCoins() != expectedBalance)
        {
            CancelAndSync();
            return;
        }
        // Also protects the animated display from legacy direct HUD refreshes.
        string wanted = FormatCoins(displayedBalance);
        if (counter != null && counter.text != wanted)
            counter.text = wanted;
    }

    private IEnumerator PlayQueue()
    {
        // Ensure StartCoroutine returns before the routine can finish.
        yield return null;
        while (pending.Count > 0)
        {
            Reward reward = pending.Dequeue();
            yield return Fly(reward);
        }
        WriteCounter(PlayerResources.GetCoins());
        expectedBalance = displayedBalance;
        routine = null;
    }

    private IEnumerator Fly(Reward reward)
    {
        if (!EnsureLayer() || !TryLocal(reward.SourceScreen, out Vector2 start))
        {
            WriteCounter(reward.To);
            yield break;
        }
        int count = Mathf.Clamp(starCount, 1, Mathf.Max(1, reward.To - reward.From));
        float duration = Mathf.Max(0.01f, flightDuration);
        float interval = Mathf.Max(0f, spawnInterval);
        Sprite sprite = starSprite != null ? starSprite : targetIcon.sprite;
        int spawned = 0;
        int arrived = 0;
        float elapsed = 0f;
        WriteCounter(reward.From);

        while (arrived < count)
        {
            if (effectsLayer == null || targetIcon == null ||
                !TryLocal(TargetScreen(), out Vector2 target))
            {
                ClearStars();
                WriteCounter(reward.To);
                yield break;
            }
            while (spawned < count && elapsed >= spawned * interval)
            {
                float offset = count == 1 ? 0f : (2f * spawned / (count - 1) - 1f) * spread;
                Vector2 control = (start + target) * 0.5f + new Vector2(offset, arcHeight);
                activeStars.Add(new FlyingStar { Rect = CreateStar(sprite, start), Start = start, Control = control });
                spawned++;
            }

            for (int i = 0; i < activeStars.Count; i++)
            {
                FlyingStar star = activeStars[i];
                if (star.Arrived) continue;
                float t = Mathf.Clamp01((elapsed - i * interval) / duration);
                float u = 1f - (1f - t) * (1f - t);
                Vector2 pos = (1f - u) * (1f - u) * star.Start +
                    2f * (1f - u) * u * star.Control + u * u * target;
                if (star.Rect != null)
                {
                    star.Rect.localPosition = new Vector3(pos.x, pos.y, 0f);
                    star.Rect.localScale = Vector3.one * Mathf.Lerp(1f, arrivalScale, u);
                    star.Rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI) * 35f);
                }
                if (t < 1f) continue;
                star.Arrived = true;
                if (star.Rect != null)
                {
                    star.Rect.gameObject.SetActive(false);
                    Destroy(star.Rect.gameObject);
                    star.Rect = null;
                }
                arrived++;
                long delta = (long)reward.To - reward.From;
                WriteCounter(reward.From + (int)(delta * arrived / count));
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        activeStars.Clear();
        WriteCounter(reward.To);
        if (playRewardSound && AudioManager.Instance != null)
            AudioManager.Instance.PlaySfx(GameSfx.Reward);
        yield return PulseIcon();
    }

    private RectTransform CreateStar(Sprite sprite, Vector2 start)
    {
        GameObject go = new GameObject("RewardStar", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(effectsLayer, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.one * starSize;
        rect.localPosition = new Vector3(start.x, start.y, 0f);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return rect;
    }

    private IEnumerator PulseIcon()
    {
        if (targetIcon == null) yield break;
        RectTransform rect = targetIcon.rectTransform;
        iconBaseScale = rect.localScale;
        iconPulsing = true;
        float duration = Mathf.Max(0.01f, pulseDuration);
        float elapsed = 0f;
        while (elapsed < duration && rect != null)
        {
            float t = Mathf.Clamp01(elapsed / duration);
            rect.localScale = iconBaseScale * Mathf.Lerp(1f, pulseScale, Mathf.Sin(t * Mathf.PI));
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        RestoreIcon();
    }

    private void RestoreIcon()
    {
        if (iconPulsing && targetIcon != null)
            targetIcon.rectTransform.localScale = iconBaseScale;
        iconPulsing = false;
    }

    private void ClearStars()
    {
        foreach (FlyingStar star in activeStars)
        {
            if (star.Rect == null) continue;
            star.Rect.gameObject.SetActive(false);
            Destroy(star.Rect.gameObject);
        }
        activeStars.Clear();
    }

    private void CancelAndSync()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        pending.Clear();
        ClearStars();
        RestoreIcon();
        expectedBalance = PlayerResources.GetCoins();
        WriteCounter(expectedBalance);
    }

    private void WriteCounter(int value)
    {
        displayedBalance = value;
        if (counter != null) counter.text = FormatCoins(value);
    }
}
