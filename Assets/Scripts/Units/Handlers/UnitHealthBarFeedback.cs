using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 유닛 HP 바의 Smooth Drain, Damage Trail, Shake &amp; Flash, Color by Health 연출을 통합 관리한다.
/// 기존 프리팹을 수정하지 않고 런타임에 Slider의 Fill Area 내부에 잔상 바를 자동 구성한다.
/// </summary>
public sealed class UnitHealthBarFeedback
{
    private const float SmoothDrainDuration = 0.22f;
    private const float SmoothHealDuration = 0.25f;
    private const float TrailHoldDuration = 0.28f;
    private const float TrailDrainDuration = 0.45f;
    private const float BarFlashDuration = 0.09f;
    private const float SpriteFlashDuration = 0.11f;
    private const float ShakeDuration = 0.18f;
    private const float BodyShakeAmplitude = 0.10f;
    private const float BarShakeAmplitude = 6f;

    // 플레이어 로봇: 시안 그린 -> 과부하 앰버 -> 긴급 크림슨
    private static readonly Color PlayerHighColor = new Color(0.18f, 0.90f, 0.58f, 1f);
    private static readonly Color PlayerMidColor = new Color(0.95f, 0.78f, 0.18f, 1f);
    private static readonly Color PlayerLowColor = new Color(0.96f, 0.16f, 0.18f, 1f);

    // 적 유닛: 선명한 크림슨/오렌지 -> 앰버 -> 빈사 다크 레드
    private static readonly Color EnemyHighColor = new Color(0.92f, 0.28f, 0.20f, 1f);
    private static readonly Color EnemyMidColor = new Color(0.95f, 0.52f, 0.14f, 1f);
    private static readonly Color EnemyLowColor = new Color(0.58f, 0.07f, 0.09f, 1f);

    // 잔상 바 색상 (과부하/열기 계열 앰버 오렌지)
    private static readonly Color TrailColor = new Color(1f, 0.58f, 0.16f, 0.92f);

    private readonly Unit owner;
    private Slider slider;
    private RectTransform sliderRect;
    private RectTransform fillRect;
    private Image fillImage;
    private RectTransform trailRect;
    private Image trailImage;

    private bool initialized;
    private float maxHp = 100f;
    private float targetHp = 100f;
    private float displayedHp = 100f;
    private float trailHp = 100f;

    private float drainSpeed;
    private float trailHoldTimer;
    private float trailDrainSpeed;

    private float barFlashTimer;
    private float spriteFlashTimer;
    private bool isFlashingSprite;
    private Color preFlashSpriteColor = Color.white;
    private Color currentFlashTint = new Color(1f, 0.30f, 0.30f, 1f);

    private float shakeTimer;
    private Vector3 appliedBodyOffset;
    private Vector2 appliedBarOffset;
    private float lastAppliedMaxHp = -1f;
    private bool needsVisualCommit;

    public UnitHealthBarFeedback(Unit owner)
    {
        this.owner = owner;
    }

    public void BindSlider(Slider healthSlider)
    {
        if (slider == healthSlider)
            return;

        ResetVisualOffsets();

        slider = healthSlider;
        sliderRect = slider != null ? slider.GetComponent<RectTransform>() : null;
        fillRect = slider != null ? slider.fillRect : null;
        fillImage = fillRect != null ? fillRect.GetComponent<Image>() : null;
        trailRect = null;
        trailImage = null;

        lastAppliedMaxHp = -1f;
        EnsureTrailImage();
        needsVisualCommit = true;
    }

    /// <summary>
    /// 초기 동기화나 비활성 상태 복원 시 애니메이션 없이 즉시 목표 체력으로 맞춘다.
    /// </summary>
    public void SyncImmediate(float currentHp, float currentMaxHp)
    {
        float safeMax = Mathf.Max(1f, currentMaxHp);
        float safeHp = Mathf.Clamp(currentHp, 0f, safeMax);

        initialized = true;
        maxHp = safeMax;
        targetHp = safeHp;
        displayedHp = safeHp;
        trailHp = safeHp;
        trailHoldTimer = 0f;
        drainSpeed = 0f;
        trailDrainSpeed = 0f;
        needsVisualCommit = true;

        ApplySliderAndTrailVisuals();
        ApplyFillColor(0f);
    }

    /// <summary>
    /// 체력 값 변화를 감지해 Smooth Drain / Damage Trail을 갱신한다.
    /// </summary>
    public void UpdateTarget(float currentHp, float currentMaxHp)
    {
        float safeMax = Mathf.Max(1f, currentMaxHp);
        float safeHp = Mathf.Clamp(currentHp, 0f, safeMax);

        if (!initialized || !owner.gameObject.activeInHierarchy)
        {
            SyncImmediate(safeHp, safeMax);
            return;
        }

        bool maxChanged = !Mathf.Approximately(maxHp, safeMax);
        maxHp = safeMax;

        if (maxChanged)
        {
            displayedHp = Mathf.Clamp(displayedHp, 0f, safeMax);
            trailHp = Mathf.Clamp(trailHp, 0f, safeMax);
        }

        if (Mathf.Approximately(targetHp, safeHp))
        {
            if (maxChanged)
            {
                ApplySliderAndTrailVisuals();
                ApplyFillColor(0f);
            }
            return;
        }

        float previousTarget = targetHp;
        targetHp = safeHp;
        needsVisualCommit = true;

        if (safeHp < previousTarget)
        {
            StartDrainAnimation(previousTarget, safeHp);
        }
        else
        {
            StartHealAnimation(safeHp);
        }
    }

    /// <summary>
    /// 피격 시 Smooth Drain, Damage Trail, Shake &amp; Flash 연출을 함께 시작한다.
    /// </summary>
    public void PlayDamageFeedback(float previousHp, float newHp, float currentMaxHp, Unit.DamageType damageType)
    {
        float safeMax = Mathf.Max(1f, currentMaxHp);
        float safePrev = Mathf.Clamp(previousHp, 0f, safeMax);
        float safeNew = Mathf.Clamp(newHp, 0f, safeMax);

        if (!initialized)
        {
            initialized = true;
            maxHp = safeMax;
            displayedHp = safePrev;
            trailHp = safePrev;
        }
        else
        {
            maxHp = safeMax;
            displayedHp = Mathf.Max(displayedHp, safePrev);
        }

        targetHp = safeNew;
        needsVisualCommit = true;
        StartDrainAnimation(Mathf.Max(trailHp, safePrev), safeNew);

        if (owner != null && owner.gameObject.activeInHierarchy)
        {
            TriggerFlash(damageType);
            TriggerShake();
        }
    }

    public void Tick(float deltaTime)
    {
        if (!initialized || deltaTime <= 0f)
            return;

        float ratio = Mathf.Clamp01(displayedHp / Mathf.Max(1f, maxHp));
        bool isLowHpPulsing = targetHp > 0f && ratio <= 0.25f;
        bool hasActiveAnimation =
            !Mathf.Approximately(displayedHp, targetHp) ||
            trailHp > targetHp ||
            trailHoldTimer > 0f ||
            shakeTimer > 0f ||
            appliedBodyOffset != Vector3.zero ||
            appliedBarOffset != Vector2.zero ||
            barFlashTimer > 0f ||
            isFlashingSprite;

        if (!hasActiveAnimation && !isLowHpPulsing && !needsVisualCommit)
            return;

        if (hasActiveAnimation)
        {
            UpdateSmoothDrain(deltaTime);
            UpdateDamageTrail(deltaTime);
            UpdateShake(deltaTime);
            UpdateFlash(deltaTime);
            needsVisualCommit = true;
        }

        if (needsVisualCommit)
        {
            ApplySliderAndTrailVisuals();
            needsVisualCommit = false;
        }

        ApplyFillColor(deltaTime);
    }

    public void ResetVisualOffsets()
    {
        if (owner != null && appliedBodyOffset != Vector3.zero)
        {
            owner.transform.localPosition -= appliedBodyOffset;
            appliedBodyOffset = Vector3.zero;
        }

        if (sliderRect != null && appliedBarOffset != Vector2.zero)
        {
            sliderRect.anchoredPosition -= appliedBarOffset;
            appliedBarOffset = Vector2.zero;
        }

        shakeTimer = 0f;
        barFlashTimer = 0f;
        spriteFlashTimer = 0f;

        if (isFlashingSprite)
        {
            isFlashingSprite = false;
            if (owner != null && owner.sp != null && !owner.IsDying)
            {
                owner.sp.color = preFlashSpriteColor;
            }
        }
    }

    private void StartDrainAnimation(float trailStartHp, float newTargetHp)
    {
        float drainDelta = Mathf.Abs(displayedHp - newTargetHp);
        drainSpeed = drainDelta > 0f
            ? Mathf.Max(drainDelta / SmoothDrainDuration, maxHp * 0.35f)
            : 0f;

        if (trailStartHp > newTargetHp)
        {
            trailHp = Mathf.Max(trailHp, trailStartHp);
            trailHoldTimer = TrailHoldDuration;
            float trailDelta = trailHp - newTargetHp;
            trailDrainSpeed = Mathf.Max(trailDelta / TrailDrainDuration, maxHp * 0.2f);
        }
    }

    private void StartHealAnimation(float newTargetHp)
    {
        float healDelta = Mathf.Abs(newTargetHp - displayedHp);
        drainSpeed = healDelta > 0f
            ? Mathf.Max(healDelta / SmoothHealDuration, maxHp * 0.35f)
            : 0f;

        if (trailHp < newTargetHp)
        {
            trailHp = newTargetHp;
            trailHoldTimer = 0f;
        }
    }

    private void UpdateSmoothDrain(float deltaTime)
    {
        if (Mathf.Approximately(displayedHp, targetHp))
        {
            displayedHp = targetHp;
            return;
        }

        float step = drainSpeed > 0f ? drainSpeed * deltaTime : maxHp * deltaTime;
        displayedHp = Mathf.MoveTowards(displayedHp, targetHp, step);
    }

    private void UpdateDamageTrail(float deltaTime)
    {
        if (trailHp <= targetHp)
        {
            trailHp = targetHp;
            trailHoldTimer = 0f;
            return;
        }

        if (trailHoldTimer > 0f)
        {
            trailHoldTimer -= deltaTime;
            return;
        }

        float step = trailDrainSpeed > 0f ? trailDrainSpeed * deltaTime : (maxHp / TrailDrainDuration) * deltaTime;
        trailHp = Mathf.MoveTowards(trailHp, targetHp, step);
    }

    private void TriggerFlash(Unit.DamageType damageType)
    {
        barFlashTimer = BarFlashDuration;

        if (owner == null || owner.sp == null || owner.IsDying)
            return;

        if (!isFlashingSprite)
        {
            preFlashSpriteColor = owner.sp.color;
        }

        currentFlashTint = GetFlashTint(damageType);
        isFlashingSprite = true;
        spriteFlashTimer = SpriteFlashDuration;
        owner.sp.color = currentFlashTint;
    }

    private void TriggerShake()
    {
        shakeTimer = ShakeDuration;
    }

    private void UpdateFlash(float deltaTime)
    {
        if (barFlashTimer > 0f)
        {
            barFlashTimer = Mathf.Max(0f, barFlashTimer - deltaTime);
        }

        if (!isFlashingSprite)
            return;

        if (owner == null || owner.sp == null || owner.IsDying)
        {
            isFlashingSprite = false;
            spriteFlashTimer = 0f;
            return;
        }

        spriteFlashTimer -= deltaTime;
        if (spriteFlashTimer <= 0f)
        {
            spriteFlashTimer = 0f;
            isFlashingSprite = false;
            owner.sp.color = preFlashSpriteColor;
        }
        else
        {
            float t = 1f - (spriteFlashTimer / SpriteFlashDuration);
            owner.sp.color = Color.Lerp(currentFlashTint, preFlashSpriteColor, t);
        }
    }

    private void UpdateShake(float deltaTime)
    {
        // 이전 프레임 흔들림 오프셋을 먼저 되돌려 다른 시스템의 위치 이동과 충돌하지 않게 한다.
        if (owner != null && appliedBodyOffset != Vector3.zero)
        {
            owner.transform.localPosition -= appliedBodyOffset;
            appliedBodyOffset = Vector3.zero;
        }

        if (sliderRect != null && appliedBarOffset != Vector2.zero)
        {
            sliderRect.anchoredPosition -= appliedBarOffset;
            appliedBarOffset = Vector2.zero;
        }

        if (shakeTimer <= 0f)
            return;

        shakeTimer = Mathf.Max(0f, shakeTimer - deltaTime);
        if (shakeTimer <= 0f)
            return;

        float damper = shakeTimer / ShakeDuration;
        Vector2 unitCircle = Random.insideUnitCircle;

        if (owner != null && !owner.IsDying)
        {
            appliedBodyOffset = new Vector3(
                unitCircle.x * BodyShakeAmplitude * damper,
                unitCircle.y * (BodyShakeAmplitude * 0.55f) * damper,
                0f
            );
            owner.transform.localPosition += appliedBodyOffset;
        }

        if (sliderRect != null)
        {
            appliedBarOffset = new Vector2(
                unitCircle.x * BarShakeAmplitude * damper,
                unitCircle.y * (BarShakeAmplitude * 0.6f) * damper
            );
            sliderRect.anchoredPosition += appliedBarOffset;
        }
    }

    private void ApplySliderAndTrailVisuals()
    {
        if (slider != null)
        {
            if (!Mathf.Approximately(lastAppliedMaxHp, maxHp))
            {
                slider.minValue = 0f;
                slider.maxValue = maxHp;
                lastAppliedMaxHp = maxHp;
            }
            slider.SetValueWithoutNotify(Mathf.Clamp(displayedHp, 0f, maxHp));
        }

        if (trailRect == null || fillRect == null)
            return;

        float trailRatio = Mathf.Clamp01(trailHp / Mathf.Max(1f, maxHp));
        bool hasVisibleTrail = trailHp > displayedHp + 0.01f && trailRatio > 0f;
        if (trailImage != null && trailImage.gameObject.activeSelf != hasVisibleTrail)
        {
            trailImage.gameObject.SetActive(hasVisibleTrail);
        }

        if (!hasVisibleTrail)
            return;

        Vector2 min = fillRect.anchorMin;
        Vector2 max = fillRect.anchorMax;

        if (slider != null)
        {
            switch (slider.direction)
            {
                case Slider.Direction.RightToLeft:
                    min.x = 1f - trailRatio;
                    max.x = 1f;
                    break;
                case Slider.Direction.BottomToTop:
                    min.y = 0f;
                    max.y = trailRatio;
                    break;
                case Slider.Direction.TopToBottom:
                    min.y = 1f - trailRatio;
                    max.y = 1f;
                    break;
                default:
                    min.x = 0f;
                    max.x = trailRatio;
                    break;
            }
        }
        else
        {
            min.x = 0f;
            max.x = trailRatio;
        }

        trailRect.anchorMin = min;
        trailRect.anchorMax = max;
        trailRect.offsetMin = fillRect.offsetMin;
        trailRect.offsetMax = fillRect.offsetMax;
    }

    private void ApplyFillColor(float deltaTime)
    {
        if (fillImage == null)
            return;

        float ratio = Mathf.Clamp01(displayedHp / Mathf.Max(1f, maxHp));
        Color healthColor = EvaluateHealthColor(ratio);

        // 빈사 구간(25% 이하)에서 긴박감을 주는 미세 맥동
        if (targetHp > 0f && ratio <= 0.25f)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 8f);
            healthColor *= new Color(1f, pulse, pulse, 1f);
            healthColor.a = 1f;
        }

        if (barFlashTimer > 0f)
        {
            float flashWeight = barFlashTimer / BarFlashDuration;
            fillImage.color = Color.Lerp(healthColor, Color.white, flashWeight);
        }
        else
        {
            fillImage.color = healthColor;
        }
    }

    private Color EvaluateHealthColor(float ratio)
    {
        bool isPlayer = owner != null && (owner is PlayerUnit || owner.CompareTag("Player"));
        Color high = isPlayer ? PlayerHighColor : EnemyHighColor;
        Color mid = isPlayer ? PlayerMidColor : EnemyMidColor;
        Color low = isPlayer ? PlayerLowColor : EnemyLowColor;

        if (ratio >= 0.6f)
        {
            float t = Mathf.InverseLerp(0.6f, 1f, ratio);
            return Color.Lerp(mid, high, t);
        }

        if (ratio >= 0.3f)
        {
            float t = Mathf.InverseLerp(0.3f, 0.6f, ratio);
            return Color.Lerp(low, mid, t);
        }

        return low;
    }

    private static Color GetFlashTint(Unit.DamageType damageType) => damageType switch
    {
        Unit.DamageType.Electric => new Color(0.45f, 0.95f, 1f, 1f),
        Unit.DamageType.Fire => new Color(1f, 0.55f, 0.18f, 1f),
        Unit.DamageType.Corrosion => new Color(0.75f, 0.95f, 0.30f, 1f),
        Unit.DamageType.Status => new Color(0.85f, 0.45f, 1f, 1f),
        _ => new Color(1f, 0.30f, 0.30f, 1f)
    };

    private void EnsureTrailImage()
    {
        if (fillRect == null || fillImage == null || fillRect.parent == null)
            return;

        Transform existing = fillRect.parent.Find("DamageTrail");
        if (existing != null)
        {
            trailRect = existing.GetComponent<RectTransform>();
            trailImage = existing.GetComponent<Image>();
            return;
        }

        GameObject trailObj = new GameObject("DamageTrail", typeof(RectTransform), typeof(Image));
        trailObj.layer = fillRect.gameObject.layer;

        trailRect = trailObj.GetComponent<RectTransform>();
        trailRect.SetParent(fillRect.parent, false);
        trailRect.SetSiblingIndex(fillRect.GetSiblingIndex());
        trailRect.pivot = fillRect.pivot;
        trailRect.anchorMin = fillRect.anchorMin;
        trailRect.anchorMax = fillRect.anchorMax;
        trailRect.offsetMin = fillRect.offsetMin;
        trailRect.offsetMax = fillRect.offsetMax;

        trailImage = trailObj.GetComponent<Image>();
        trailImage.sprite = fillImage.sprite;
        trailImage.type = fillImage.type;
        trailImage.preserveAspect = fillImage.preserveAspect;
        trailImage.pixelsPerUnitMultiplier = fillImage.pixelsPerUnitMultiplier;
        trailImage.color = TrailColor;
        trailImage.raycastTarget = false;

        trailObj.SetActive(false);
    }
}
