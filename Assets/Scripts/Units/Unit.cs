using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum StatusType
{
    None = -1,          // 상태이상 없음

    // ── 1. 하드웨어적 마모 (물리적 손상) ──────────────────────────
    MetalFatigue,       // 금속 피로: 매 턴 물리 방어력 감소, 피격 시 파손도/피해 증폭
    LubricantLeak,      // 윤활유 유출: 회피율 대폭 하락 및 이동/속도 감소 (적 공격 회피 불가)
    CircuitryShort,     // 회로 단선: 스킬 사용 시 스택 누적, 3스택 이상 시 폭발

    // ── 2. 데이터 / 소프트웨어적 오염 (시스템적 문제) ───────────
    DataFragmentation,  // 데이터 파편화: 행동 시 무작위 오류(행동 취소/턴 낭비) 발생
    LogicLoop,          // 논리 오류: 매 턴 아군을 적으로 오인하거나 명령 반대 수행
    Ghosting,           // 잔상 현상: 적의 공격을 피할 때마다 명중률(정확도) 하락

    // ── 3. 기존 원소 및 상태이상 (하위 호환) ──────────────────────
    OxidationI,         // 산화 I (녹 1단계)
    OxidationII,        // 산화 II (녹 2단계 - 지속 데미지)
    Overheat,           // 과열 (지속 화염 피해)
    Fire,               // 화재 (강력한 화염 피해)
    ShortCircuit,       // 합선 (CircuitryShort 호환)
    OilLeak,            // 윤활유 누유 (LubricantLeak 호환)
    OilEmpty,           // 윤활유 고갈
    FuseBroken,         // 퓨즈 파손
    WeaponPollution,    // 무장 오염
    Broken,             // 파손
    Marked,             // 목표지정 (받는 피해 증가)
    Stun,               // 기절 (행동 불가)
    Bleeding            // 출혈 (지속 물리 피해)
}

public class Unit : MonoBehaviour
{
    public enum DamageType
    {
        Normal,
        Bleed,
        Fire,
        Heal,
        Corrosion,  // 산화 / 녹 데미지
        Electric,   // 전기 / 단선 폭발
        Status      // 여러 상태이상 지속 피해를 합산한 피해
    }
protected bool turnEndedBySystem = false;

    [Header("=== 0. 스탯 데이터 (ScriptableObject) ===")]
    [Tooltip("기본 스탯을 정의하는 ScriptableObject 에셋 (메모리 절약 및 공통 스탯 관리)")]
    public UnitStatData statData;
    protected bool isStatsInitialized = false;

    [Header("=== 1. 체력 & 생존 (Health & Survival) ===")]
    [Tooltip("최대 체력")]
    public float maxHealth = 100f;              // MaxHp: 최대 체력

    [Tooltip("현재 체력 (0이 되면 비상전력 가동 또는 사망)")]
    public float health = 100f;                 // Hp: 체력

    [Tooltip("비상전력: 죽음의 문턱(HP 0)에서 1HP로 살아날 확률 (0.0 ~ 1.0)")]
    [Range(0f, 1f)]
    public float emergencyPower = 0.7f;         // 비상전력: 죽음의 문턱 생존율

    [Header("=== 2. 통신 & 스트레스 (Communication) ===")]
    [Tooltip("통신도 (-100 ~ 100): 0 이하 도달 시 전력다운 발동, -100 도달 시 자폭 후 비상전력 상태 전환")]
    [Range(-100, 100)]
    public int communication = 100;             // 통신도 (-100 ~ 100)

    [Tooltip("전력다운 상태 여부 (통신도 0 이하 시 활성화)")]
    public bool isPowerDown = false;

    [Tooltip("비상전력 모드 가동 여부")]
    public bool isEmergencyMode = false;

    [Tooltip("자폭 발생 완료 여부")]
    public bool hasSelfDestructed = false;

    [Header("=== 3. 전투 기본 스탯 (Combat Stats) ===")]
    [Tooltip("데미지 (기본 공격력)")]
    public int attackPower = 10;                // 데미지: 기본 공격력

    [Tooltip("장갑 (물리 방어력)")]
    public int defensePower = 5;                // 장갑: 물리 피해 감소

    [Tooltip("특수 장갑 / 상태이상 저항 수치 (상태이상 부여 확률을 이 수치만큼 낮춤)")]
    public int specialArmor = 0;                // 특수 장갑 / 상태이상 저항 (special ammo)

    /// <summary>special ammo 별칭 (상태이상 저항 수치, specialArmor와 동일값 참조)</summary>
    public int specialAmmo
    {
        get => specialArmor;
        set => specialArmor = value;
    }

    [Tooltip("크리티컬 확률 (%): 발동 시 데미지 2배")]
    [Range(0f, 100f)]
    public float criticalChance = 5f;           // 크리티컬: 치명타 확률

    [Tooltip("정확도 (명중률 0~100%)")]
    public int accuracy = 90;                   // 정확도: 명중률

    [Tooltip("회피율 (0.0 ~ 1.0): 적의 공격을 회피할 확률")]
    [Range(0f, 1f)]
    public float dodgeChance = 0.05f;           // 회피율: 공격 회피 확률

    [Tooltip("속도 (누가 먼저 턴을 가져갈지 결정)")]
    public int speed = 10;                      // 속도: 턴 우선순위

    [Header("=== 4. 에너지 (Energy) ===")]
    [Tooltip("최대 에너지")]
    public int energyMax = 10;                 // 최대 에너지 치유 가능한 횟수
    [Tooltip("현재 에너지")]
    public int energyCurrent = 10;             // 현재 에너지 현재 치유 가능한 횟수

    [Header("=== 5. 녹 / 산화 (Rust & Oxidation) ===")]
    [Tooltip("녹 확률 (%): 공격/스킬 시 상대에게 녹(산화)을 부여할 확률")]
    [Range(0, 100)]
    public int rustChance = 20;                 // 녹 확률

    [Tooltip("녹 데미지: 녹(산화) 도트 데미지")]
    public int rustDamage = 5;                  // 녹 데미지

    [Tooltip("산화 저항력 (%)")]
    public int oxidationResist = 0;             // 녹 방어 확률

    [Tooltip("공격 시 상대에게 부여할 산화 지속 턴 수")]
    public int oxidationTurns = 3;              // 산화 부여 지속 턴 수

    [Tooltip("공격 시 상대에게 부여할 산화 턴당 고정 데미지 (체력% 대신 직접 설정)")]
    public int oxidationDamage = 5;             // 산화 턴당 고정 데미지

    [HideInInspector]
    public int oxidationDamagePercent = 3;      // (레거시 호환용)

    [Header("=== 6. 유닛 고유 상태이상 부여 설정 (Inflict Status Settings) ===")]
    [Tooltip("출혈 부여 시 지속 턴 수")]
    public int bleedInflictTurns = 3;
    [Tooltip("출혈 부여 시 턴당 방어무시 고정 피해량")]
    public int bleedInflictDamage = 5;

    [Tooltip("누유 부여 시 지속 턴 수")]
    public int oilLeakInflictTurns = 3;
    [Tooltip("누유 부여 시 턴당 방어무시 고정 피해량")]
    public int oilLeakInflictDamage = 5;

    [Tooltip("과열 부여 시 지속 턴 수")]
    public int overheatInflictTurns = 2;
    [Tooltip("과열 부여 시 턴당 피해량")]
    public int overheatInflictDamage = 4;

    [Tooltip("화재 부여 시 지속 턴 수")]
    public int fireInflictTurns = 3;
    [Tooltip("화재 부여 시 턴당 피해량")]
    public int fireInflictDamage = 8;

    [Tooltip("기절 부여 시 지속 턴 수")]
    public int stunInflictTurns = 1;

    [Tooltip("표식 부여 시 지속 턴 수")]
    public int markInflictTurns = 3;

    [Header("=== 7. 상태이상 내부 누적 스택 (Runtime Status Stacks) ===")]
    [Tooltip("회로 단선 스택 (3스택 이상 누적 시 폭발)")]
    public int circuitShortStacks = 0;

    [Tooltip("잔상 현상으로 인한 명중률(정확도) 누적 페널티")]
    public int ghostingMissPenalty = 0;

    [Header("Skill")]
    public List<SkillData> skills = new List<SkillData>();
    public SkillData selectedSkill;
    private SkillData fuseBrokenDisabledSkill;

    [Header("Buff & Debuff")]
    public List<BuffRuntime> buffs = new List<BuffRuntime>();
    public List<DebuffRuntime> debuffs = new List<DebuffRuntime>();

    [Header("무적 상태 (Invulnerability)")]
    public bool isInvulnerable = false;
    public int invulnerableTurns = 0;

    [Header("UI")]
    public GameObject myturnUI;
    public GameObject damageTextPrefab;
    public Transform damageTextSpawnPoint;
    public GameObject HPBar;
    public TextMeshProUGUI myHPtext;

    [Header("SFX")]
    [Tooltip("사망 시 재생할 SFX")]
    public AudioClip deathSFX;

    [Header("Upgrade")]
    public int attackLevel = 0;
    public int defenseLevel = 0;
    public int AccurancyLevel = 0;
    public int MaxHPLevel = 0;
    public int maxAccurancyLevel = 3;
    public int maxAttackLevel = 3;
    public int maxDefenseLevel = 3;
    public int maxMaxHPLevel = 3;
    public string Unitname = "";

    [Header("Status Icon")]
    public Transform statusIconParent;
    public StatusIconSet statusIconSet;

    // Subsystem Handlers
    private UnitBuffHandler buffHandler;
    private UnitStatusHandler statusHandler;
    private UnitUIHandler uiHandler;
    private UnitHealthBarFeedback healthBarFeedback;
    private Slider healthSlider;
    private float displayedHealth = float.NaN;
    private float displayedMaxHealth = float.NaN;

    public bool IsDying => isDying;

    public SpriteRenderer sp;


    public UnitBuffHandler BuffHandler
    {
        get
        {
            EnsureInitialized();
            return buffHandler;
        }
    }

    public UnitStatusHandler StatusHandler
    {
        get
        {
            EnsureInitialized();
            return statusHandler;
        }
    }

    public UnitUIHandler UIHandler
    {
        get
        {
            EnsureInitialized();
            return uiHandler;
        }
    }

    // ── 상태이상 프로퍼티 (Forwarding) ────────────────────────────
    public bool isMetalFatigue      => StatusHandler.HasStatus(StatusType.MetalFatigue);
    public bool isLubricantLeak     => StatusHandler.HasStatus(StatusType.LubricantLeak) || StatusHandler.HasStatus(StatusType.OilLeak);
    public bool isCircuitryShort    => StatusHandler.HasStatus(StatusType.CircuitryShort) || StatusHandler.HasStatus(StatusType.ShortCircuit);
    public bool isDataFragmentation => StatusHandler.HasStatus(StatusType.DataFragmentation);
    public bool isLogicLoop         => StatusHandler.HasStatus(StatusType.LogicLoop);
    public bool isGhosting          => StatusHandler.HasStatus(StatusType.Ghosting);

    public bool isOxidationI        => StatusHandler.HasStatus(StatusType.OxidationI);
    public bool isOxidationII       => StatusHandler.HasStatus(StatusType.OxidationII);
    public bool isOverheat          => StatusHandler.HasStatus(StatusType.Overheat);
    public bool isFire              => StatusHandler.HasStatus(StatusType.Fire);
    public bool isShortCircuit      => isCircuitryShort;
    public bool isFuseBroken        => StatusHandler.HasStatus(StatusType.FuseBroken);
    public bool isWeaponPollution   => StatusHandler.HasStatus(StatusType.WeaponPollution);
    public bool isOilLeak           => isLubricantLeak;
    public bool isOilEmpty          => StatusHandler.HasStatus(StatusType.OilEmpty);
    public bool isBroken            => StatusHandler.HasStatus(StatusType.Broken);
    public bool isMarked            => StatusHandler.HasStatus(StatusType.Marked);
    public bool isStunned           => StatusHandler.HasStatus(StatusType.Stun);
    public bool isBleeding          => StatusHandler.HasStatus(StatusType.Bleeding);
    public int markedTurn           => StatusHandler.GetRemainingTurns(StatusType.Marked);

    /// <summary>
    /// statData가 할당되어 있다면 기본 스탯을 초기화합니다.
    /// </summary>
    public virtual void InitializeStats(bool forceReset = false)
    {
        if (isStatsInitialized && !forceReset)
            return;

        if (statData != null)
        {
            statData.ApplyTo(this, resetHealthAndEnergy: forceReset);
        }

        isStatsInitialized = true;
    }

    /// <summary>
    /// 새로운 UnitStatData를 적용합니다.
    /// </summary>
    public void ApplyStatData(UnitStatData newStatData, bool resetHealthAndEnergy = true)
    {
        statData = newStatData;
        InitializeStats(forceReset: resetHealthAndEnergy);
    }

    /// <summary>
    /// statData의 기본 스탯에 현재 업그레이드 레벨(대장간 강화)을 반영하여 스탯을 재계산합니다.
    /// </summary>
    public void RecalculateStatsFromUpgrade()
    {
        if (statData != null)
        {
            attackPower = statData.attackPower + (attackLevel * 5);
            defensePower = statData.defensePower + (defenseLevel * 5);
            accuracy = statData.accuracy + (AccurancyLevel * 5);
            maxHealth = statData.maxHealth + (MaxHPLevel * 5);
        }
    }

#if UNITY_EDITOR
    protected virtual void OnValidate()
    {
        if (!Application.isPlaying && statData != null)
        {
            statData.ApplyTo(this, resetHealthAndEnergy: false);
        }
    }
#endif

    protected virtual void Awake()
    {
        sp = GetComponent<SpriteRenderer>();
        InitializeStats();
        EnsureInitialized();
        CacheHealthBar();
        healthBarFeedback?.SyncImmediate(health, maxHealth);
        UpdateHealthBar();
    }

    protected virtual void OnDisable()
    {
        healthBarFeedback?.ResetVisualOffsets();
    }

    protected virtual void LateUpdate()
    {
        // 일부 스킬이 health 값을 직접 변경하므로 동기화는 유지한다.
        // 단, 값이 달라졌을 때만 텍스트/목표치를 갱신하고 매 프레임 연출(Drain/Trail/Shake/Flash)을 진행한다.
        UpdateHealthBar();
        healthBarFeedback?.Tick(Time.deltaTime);
    }

    private bool healthBarSearched = false;

    private void CacheHealthBar()
    {
        healthBarSearched = true;

        if (HPBar != null)
        {
            healthSlider = HPBar.GetComponent<Slider>();
            if (healthSlider == null)
            {
                healthSlider = HPBar.GetComponentInChildren<Slider>(true);
            }
        }

        if (healthSlider == null)
        {
            healthSlider = GetComponentInChildren<Slider>(true);
        }

        if (HPBar == null && healthSlider != null)
        {
            HPBar = healthSlider.gameObject;
        }

        if (myHPtext == null && HPBar != null)
        {
            myHPtext = HPBar.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        EnsureHealthBarFeedback();
        healthBarFeedback.BindSlider(healthSlider);
    }

    private void EnsureHealthBarFeedback()
    {
        if (healthBarFeedback == null)
            healthBarFeedback = new UnitHealthBarFeedback(this);
    }

    public void UpdateHealthBar()
    {
        if (!healthBarSearched)
        {
            CacheHealthBar();
            displayedHealth = float.NaN;
            displayedMaxHealth = float.NaN;
            healthBarFeedback?.SyncImmediate(health, maxHealth);
        }

        float sliderMax = Mathf.Max(1f, maxHealth);
        float currentHp = Mathf.Clamp(health, 0f, sliderMax);

        // 1. HP 텍스트 즉시 갱신 (값이 바뀐 경우에만 문자열 갱신)
        if (myHPtext != null &&
            (!Mathf.Approximately(displayedHealth, currentHp) ||
             !Mathf.Approximately(displayedMaxHealth, sliderMax)))
        {
            myHPtext.text = $"{Mathf.RoundToInt(currentHp)}/{Mathf.RoundToInt(sliderMax)}";
        }

        displayedHealth = currentHp;
        displayedMaxHealth = sliderMax;

        // 2. HP 슬라이더 목표치 및 색상/잔상 동기화
        if (healthSlider != null)
        {
            EnsureHealthBarFeedback();
            healthBarFeedback.BindSlider(healthSlider);
            healthBarFeedback.UpdateTarget(currentHp, sliderMax);
        }
    }

    public void EnsureInitialized()
    {
        if (uiHandler == null)
        {
            uiHandler = new UnitUIHandler(
                this,
                damageTextPrefab,
                damageTextSpawnPoint,
                myturnUI,
                statusIconParent,
                statusIconSet
            );
        }

        if (buffHandler == null)
        {
            buffHandler = new UnitBuffHandler(this, buffs, debuffs);
        }

        if (statusHandler == null)
        {
            statusHandler = new UnitStatusHandler(this, uiHandler);
        }
    }

    // ==========================
    // Turn & Lifecycle
    // ==========================

    public virtual void MyTurn()
    {
        turnEndedBySystem = false;

        UIHandler.SetTurnUI(true);

        if (invulnerableTurns > 0)
        {
            invulnerableTurns--;
            if (invulnerableTurns <= 0)
            {
                isInvulnerable = false;
                Debug.Log($"[무적 해제] {Unitname}의 무적 상태가 종료되었습니다.");
            }
        }

        BuffHandler.BuffTurn();
        BuffHandler.DebuffTurn();
        StatusHandler.TickTurn();

        // 상태이상으로 사망
        if (health <= 0)
        {
            Die();
            turnEndedBySystem = true;
            return;
        }

        // 기절
        if (isStunned)
        {
            Debug.Log($"{Unitname} 기절로 행동 불가");

            RemoveStatus(StatusType.Stun);

            turnEndedBySystem = true;

            if (TurnManager.instance != null)
            {
                TurnManager.instance.EndTurn();
            }

            return;
        }

        // 데이터 파편화
        if (isDataFragmentation &&
            UnityEngine.Random.Range(0, 100) < 35)
        {
            Debug.LogWarning(
                $"<color=cyan>[데이터 파편화]</color> " +
                $"{Unitname} 시스템 오류로 행동 실패 (턴 스킵)!"
            );

            turnEndedBySystem = true;

            if (TurnManager.instance != null)
            {
                TurnManager.instance.EndTurn();
            }

            return;
        }

        // 혹시 TickTurn() 내부에서 사망했는데
        // health 체크를 놓치는 상황 방지
        if (health <= 0 || !gameObject.activeInHierarchy)
        {
            turnEndedBySystem = true;
            return;
        }
    }

    /// <summary>
    /// 스킬을 사용할 때 호출되어 회로 단선 등의 스택을 누적하고 폭발을 체크합니다.
    /// </summary>
    public virtual void OnSkillUsed(SkillData skill)
    {
        if (isCircuitryShort)
        {
            circuitShortStacks++;
            Debug.LogWarning($"[회로 단선] {Unitname} 스킬 사용으로 배선 과부하! (스택: {circuitShortStacks}/3)");

            if (circuitShortStacks >= 3)
            {
                ExplodeCircuitShort();
            }
        }
    }

    /// <summary>
    /// 회로 단선 3스택 도달 시 과부하 폭발 발생
    /// </summary>
    private void ExplodeCircuitShort()
    {
        Debug.LogError($"<color=red>[회로 단선 폭발]</color> {Unitname} 배선 단선 한계 초과로 내부 대폭발 발생!");
        circuitShortStacks = 0;
        RemoveStatus(StatusType.CircuitryShort);
        RemoveStatus(StatusType.ShortCircuit);

        // 최대 체력의 80%에 달하는 치명적 전기 폭발 피해
        int explosionDmg = Mathf.RoundToInt(maxHealth * 0.8f);
        TakeDamage(explosionDmg, DamageType.Electric);
    }

    public virtual void SelectTarget(Unit target)
    {
        AttackFocus(target.gameObject);
    }
    public virtual void AttackFocus(GameObject Self)
    {
        StartCoroutine(AttackFocusSequence(Self));
    }

    public static readonly WaitForSeconds WaitOneSec = new WaitForSeconds(1.0f);
    public static readonly WaitForSeconds WaitHalfSec = new WaitForSeconds(0.5f);
    private static readonly WaitForSeconds WaitDieFlash = new WaitForSeconds(0.2f);
    private static readonly WaitForSeconds WaitDiePause = new WaitForSeconds(0.1f);
    private static readonly WaitForSeconds WaitDieFallback = new WaitForSeconds(0.8f);

    private System.Collections.IEnumerator AttackFocusSequence(GameObject Self)
    {
        // 1. 포커스 인 이벤트 요청
        FocusManager.RequestFocusIn?.Invoke(Self);

        // 2. FocusManager의 연출 시간 대기
        yield return WaitOneSec;

        // 3. 공격 연출/동작 수행 시간 추가
        yield return WaitHalfSec;

        // 4. 포커스 아웃 이벤트 요청
        FocusManager.RequestFocusOut?.Invoke();

        yield return WaitHalfSec;
    }
    /// <summary>
    /// 전투 중 상태이상 및 특수 메시지를 표시합니다.
    /// </summary>
    public void ShowCombatText(string message, Color? color = null)
    {
        UIHandler.ShowCombatText(
            message,
            color ?? Color.white
        );
    }
    public virtual void TakeDamage(int damage, DamageType type = DamageType.Normal)
    {
        if (isInvulnerable)
        {
            Debug.Log($"<color=yellow>[무적]</color> {Unitname}은(는) 무적 상태여서 공격이 무효화되었습니다!");
            UIHandler?.ShowCombatText(LocalizationManager.GetLocalizedString("Invincible"), Color.yellow);
            return;
        }

        float previousHealth = health;
        UIHandler.ShowDamageText(damage, type);
        health -= damage;

        if (health <= 0)
        {
            // 플레이어 태그인 경우에만 비상전력 확률로 1HP 생존 (적은 즉시 사망)
            bool isPlayer = CompareTag("Player");

            if (isPlayer && emergencyPower > 0f && !isEmergencyMode && UnityEngine.Random.value < emergencyPower)
            {
                health = 1;
                isEmergencyMode = true;
                Debug.Log($"<color=yellow>[비상전력 가동!]</color> {Unitname} 죽음의 문턱에서 1HP로 생존!");
            }
            else
            {
                health = 0;
                Die();
            }
            if (isPlayer && isEmergencyMode)
            {
                emergencyPower -= 0.05f;

            }
        }

        if (health > maxHealth)
        {
            health = maxHealth;
        }

        if (health > 1 && isEmergencyMode)
        {
            isEmergencyMode = false;
            Debug.Log($"<color=yellow>[비상전력 해제]</color> {Unitname} 체력 회복으로 비상전력 모드 종료!");
        }

        UpdateHealthBar();

        if (damage > 0)
        {
            EnsureHealthBarFeedback();
            healthBarFeedback.PlayDamageFeedback(previousHealth, health, maxHealth, type);
        }
    }

    /// <summary>
    /// 통신도를 변경합니다 (범위: -100 ~ 100).
    /// - 0 이하 도달: 전력다운 상태 진입 및 무작위 상태이상/효과 획득
    /// - -100 도달: 기체 자폭 발생 후 비상전력 상태(1 HP)로 전환
    /// </summary>
    public void ModifyCommunication(int delta)
    {
        int prev = communication;
        communication = Mathf.Clamp(communication + delta, -100, 100);

        Debug.Log($"[통신도 변화] {Unitname}: {prev} ➔ {communication}");

        // 1. 통신도 0 이하 진입 시: 전력다운 발동
        if (prev > 0 && communication <= 0 && !isPowerDown)
        {
            isPowerDown = true;
            TriggerPowerDownEffects();
        }
        else if (communication > 0)
        {
            isPowerDown = false;
        }

        // 2. 통신도 -100 도달 시: 자폭 발생 ➔ 비상전력 상태로 강제 전환
        if (communication <= -100 && !hasSelfDestructed)
        {
            TriggerSelfDestructionEmergencyPower();
        }
    }

    /// <summary>
    /// 통신도가 0 이하에 도달했을 때 전력다운 상태가 되며 무작위 효과를 획득합니다.
    /// </summary>
    public void TriggerPowerDownEffects()
    {
        Debug.LogWarning($"<color=orange>[전력다운(Power Down) 발생!]</color> {Unitname}의 통신도가 0에 도달하여 전력다운 상태로 진입합니다!");

        int randomEffect = UnityEngine.Random.Range(0, 4);
        switch (randomEffect)
        {
            case 0:
                AddStatus(StatusType.Overheat, 3);
                AddStatus(StatusType.CircuitryShort, 3);
                Debug.Log($"[전력다운 효과] {Unitname} 시스템 과부하로 과열 및 회로 단선 발생!");
                break;
            case 1:
                AddStatus(StatusType.MetalFatigue, 4);
                Debug.Log($"[전력다운 효과] {Unitname} 충격으로 장갑 금속 피로 발생!");
                break;
            case 2:
                AddStatus(StatusType.Ghosting, 3);
                Debug.Log($"[전력다운 효과] {Unitname} 광학 센서 잔상 현상 발생!");
                break;
            case 3:
                AddStatus(StatusType.DataFragmentation, 3);
                Debug.Log($"[전력다운 효과] {Unitname} 메인 메모리 손상으로 데이터 파편화 발생!");
                break;
        }
    }

    /// <summary>
    /// 통신도가 -100에 도달했을 때 기체 자폭으로 인해 비상전력 상태(1 HP)로 전환됩니다.
    /// </summary>
    public void TriggerSelfDestructionEmergencyPower()
    {
        hasSelfDestructed = true;
        isEmergencyMode = true;
        health = 1f;

        Debug.LogError($"<color=red>[자폭 및 비상전력 가동!]</color> {Unitname} 통신도 -100 도달로 기체 자폭 발생! ➔ 비상전력 모드(1 HP)로 긴급 전환!");
    }

    /// <summary>
    /// 통신도가 0 이하(전력다운 상태)일 때 통신 마비로 인한 독자 행동 검사
    /// (100 ~ 1 구간에서는 독자 행동을 하지 않습니다)
    /// </summary>
    public virtual bool CheckCommunicationStress()
    {
        // 100 ~ 1 구간: 정상 조작 가능 (독자 행동 발생하지 않음)
        // 0 이하(전력다운 상태): 통신 마비로 인해 독자 행동 발생
        if (communication <= 0)
        {
            int stressChance = Mathf.Clamp(50 + Mathf.Abs(communication) / 2, 50, 90);
            if (UnityEngine.Random.Range(0, 100) < stressChance)
            {
                Debug.LogWarning($"<color=orange>[통신 마비 / 제어불능]</color> {Unitname} 전력다운 및 통신 마비로 독자 행동 개시! (통신도: {communication})");
                return true;
            }
        }
        return false;
    }

    public void Heal(float amount)
    {
        int finalHealAmount = Mathf.RoundToInt(amount * GetHealMultiplier());
        health += finalHealAmount;

        if (health > maxHealth)
        {
            health = maxHealth;
        }

        UIHandler.ShowDamageText(finalHealAmount, DamageType.Heal);
        Debug.Log($"{Unitname} 회복 {finalHealAmount}");
        UpdateHealthBar();
    }

    private bool isDying = false;

    public virtual void Die()
    {

        if (!gameObject.activeInHierarchy || isDying)
            return;

        isDying = true;
        healthBarFeedback?.ResetVisualOffsets();

        Debug.Log($"{Unitname} 사망");

        // 사망 SFX 재생
        if (AudioManager.instance != null)
            AudioManager.instance.PlaySfx(deathSFX);

        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.NotifyKill(gameObject);
        }

        UIHandler.SetTurnUI(false);

        StartCoroutine(DieRoutine());
    }
    private IEnumerator DieRoutine()
    {
        // 빨간 빛으로 깜빡임 후 페이드 아웃
        if (sp != null)
        {
            Color originalColor = sp.color;

            sp.color = Color.red;
            yield return WaitDieFlash;
            sp.color = originalColor;
            yield return WaitDiePause;

            // 0.5초 동안 페이드 아웃
            float elapsed = 0f;
            float fadeDuration = 0.5f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                sp.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
                yield return null;
            }
        }
        else
        {
            yield return WaitDieFallback;
        }

        gameObject.SetActive(false);

        if (PartyManager.instance != null)
        {
            PartyManager.instance.Remove(this);
        }

        if (BattleManager.instance != null)
        {
            BattleManager.instance.RearrangeEnemies();
        }

        if (TurnManager.instance != null)
        {
            TurnManager.instance.OnUnitDeath(this);
        }
    }


    // ==========================
    // Buff & Debuff Delegation
    // ==========================

    public void AddBuff(BuffData buff) => BuffHandler.AddBuff(buff);
    public void ClearBuffs() => BuffHandler.ClearBuffs();
    public void AddDebuff(DebuffData debuff) => BuffHandler.AddDebuff(debuff);
    public void ClearDebuffs() => BuffHandler.ClearDebuffs();

    // ==========================
    // Status Delegation
    // ==========================

    public void AddStatus(StatusType type, int turns = 3) => StatusHandler.AddStatus(type, turns, 0);
    public void AddStatus(StatusType type, int turns, int dotDamage) => StatusHandler.AddStatus(type, turns, dotDamage);
    public void AddOxidation(int turns, int dotDamage) => StatusHandler.AddOxidation(turns, dotDamage);
    public void AddOilLeak(int turns, int damagePerStack = 5) => StatusHandler.AddOilLeak(turns, damagePerStack);

    public Dictionary<StatusType, (int turns, int dotDamage)> GetAllActiveStatuses() =>
        StatusHandler != null ? StatusHandler.GetAllActiveStatuses() : new Dictionary<StatusType, (int, int)>();

    public void CopyStatusesFrom(Dictionary<StatusType, (int turns, int dotDamage)> statuses) =>
        StatusHandler?.CopyStatusesFrom(statuses);

    /// <summary>
    /// 공격자(시전자) 유닛의 설정값(지속 턴수, 부여 데미지)을 반영하여 대상에게 상태이상을 부여합니다.
    /// 턴수 및 데미지를 생략하거나 -1로 두면 유닛에 설정된 고유값을 사용합니다.
    /// </summary>
    public void InflictStatus(Unit target, StatusType type, int customTurns = -1, int customDamage = -1)
    {
        if (target == null) return;

        int turns = customTurns > 0 ? customTurns : GetDefaultInflictTurns(type);
        int dmg = customDamage >= 0 ? customDamage : GetDefaultInflictDamage(type);

        target.AddStatus(type, turns, dmg);
    }

    /// <summary>
    /// 대상의 special ammo (specialArmor)를 감안한 확률 판정 후 상태이상을 부여합니다.
    /// 공식: 최종 상태이상 확률 = (유닛이 상태이상을 걸 숫자 - special ammo)%
    /// </summary>
    /// <returns>상태이상 부여 성공 여부</returns>
    public bool InflictStatusWithChance(Unit target, StatusType type, int baseChance, int customTurns = -1, int customDamage = -1)
    {
        if (target == null) return false;

        // 공식: 상태이상 확률 = (유닛이 상태이상을 걸 숫자 - special ammo)%
        int finalChance = Mathf.Clamp(baseChance - target.specialArmor, 0, 100);
        if (UnityEngine.Random.Range(0, 100) < finalChance)
        {
            InflictStatus(target, type, customTurns, customDamage);
            return true;
        }

        Debug.Log($"{target.Unitname}이(가) [{type}] 저항 성공! (기본확률 {baseChance}% - special ammo {target.specialArmor}% = {finalChance}%)");
        return false;
    }

    public int GetDefaultInflictTurns(StatusType type) => type switch
    {
        StatusType.Bleeding => bleedInflictTurns,
        StatusType.OilLeak or StatusType.LubricantLeak => oilLeakInflictTurns,
        StatusType.Overheat => overheatInflictTurns,
        StatusType.Fire => fireInflictTurns,
        StatusType.OxidationI or StatusType.OxidationII => oxidationTurns,
        StatusType.Stun => stunInflictTurns,
        StatusType.Marked => markInflictTurns,
        _ => 3
    };

    public int GetDefaultInflictDamage(StatusType type) => type switch
    {
        StatusType.Bleeding => bleedInflictDamage,
        StatusType.OilLeak or StatusType.LubricantLeak => oilLeakInflictDamage,
        StatusType.Overheat => overheatInflictDamage,
        StatusType.Fire => fireInflictDamage,
        StatusType.OxidationI or StatusType.OxidationII => oxidationDamage,
        _ => 0
    };
    public void RemoveStatus(StatusType type) => StatusHandler.RemoveStatus(type);
    public void ClearStates()
    {
        circuitShortStacks = 0;
        ghostingMissPenalty = 0;
        StatusHandler.ClearStates();
    }
    public void AddMark(int turns) => StatusHandler.AddMark(turns);
    public bool HasStatus(StatusType type) => StatusHandler.HasStatus(type);
    public bool HasAnyStatus() => StatusHandler != null && StatusHandler.HasAnyStatus();
    public int GetStatusTurns(StatusType type) => StatusHandler.GetRemainingTurns(type);
    public void AddStatusIcon(StatusType type) => UIHandler.AddStatusIcon(type);
    public void RemoveStatusIcon(StatusType type) => UIHandler.RemoveStatusIcon(type);

    /// <summary>퓨즈 파손으로 이번 상태 지속 중 사용할 수 없는 스킬입니다.</summary>
    public SkillData FuseBrokenDisabledSkill => fuseBrokenDisabledSkill;

    public bool IsSkillDisabledByFuse(SkillData skill)
    {
        return isFuseBroken && skill != null && skill == fuseBrokenDisabledSkill;
    }

    /// <summary>퓨즈 파손이 새로 부여될 때 유효한 스킬 하나를 무작위 봉인합니다.</summary>
    public void LockRandomSkillForFuseBroken()
    {
        if (skills == null || skills.Count == 0)
        {
            fuseBrokenDisabledSkill = null;
            return;
        }

        List<SkillData> availableSkills = new List<SkillData>();
        foreach (SkillData skill in skills)
        {
            if (skill != null)
                availableSkills.Add(skill);
        }

        if (availableSkills.Count == 0)
            return;

        fuseBrokenDisabledSkill = availableSkills[UnityEngine.Random.Range(0, availableSkills.Count)];

        if (selectedSkill == fuseBrokenDisabledSkill)
            selectedSkill = null;

        Debug.LogWarning(
            $"<color=yellow>[퓨즈 파손]</color> {Unitname}의 " +
            $"[{fuseBrokenDisabledSkill.skillName}] 스킬이 봉인되었습니다.");

        if (BattleManager.instance != null &&
            TurnManager.instance != null &&
            TurnManager.instance.currentUnit == this &&
            this is PlayerUnit player)
        {
            BattleManager.instance.ShowPlayerUI(player);
        }
    }

    public void ClearFuseBrokenSkillLock()
    {
        if (fuseBrokenDisabledSkill == null)
            return;

        Debug.Log($"[퓨즈 파손 해제] {Unitname}의 [{fuseBrokenDisabledSkill.skillName}] 스킬 봉인이 해제되었습니다.");
        fuseBrokenDisabledSkill = null;
    }

    // ==========================
    // Stat & Combat Delegation
    // ==========================

    public int GetSpeed() => CombatCalculator.GetSpeed(this);
    public int GetAttackPower() => CombatCalculator.GetAttackPower(this);
    public int GetDefensePower() => CombatCalculator.GetDefensePower(this);
    public float GetCriticalChance() => CombatCalculator.GetCriticalChance(this);
    public float GetHealMultiplier() => CombatCalculator.GetHealMultiplier(this);
    public int GetAccuracy() => CombatCalculator.GetAccuracy(this);
    public float GetDodgeChance() => CombatCalculator.GetDodgeChance(this);

    public int CalculateDamage(Unit target, SkillData skill) => CombatCalculator.CalculateDamage(this, target, skill);
    public bool CheckHit(Unit target, SkillData skill) => CombatCalculator.CheckHit(this, target, skill);

    public IEnumerator WaitSecond(float second)
    {
        yield return new WaitForSeconds(second);
    }

    private static Camera lastRaycasterCheckedCamera;

    /// <summary>
    /// 유닛 클릭 입력용 2D 콜라이더와 메인 카메라의 Physics2DRaycaster를 중복 검사 없이 보장한다.
    /// </summary>
    protected void EnsurePointerColliderAndRaycaster()
    {
        if (GetComponent<Collider2D>() == null)
        {
            BoxCollider2D collider = gameObject.AddComponent<BoxCollider2D>();
            if (sp == null)
                sp = GetComponent<SpriteRenderer>();

            if (sp != null && sp.sprite != null)
                collider.size = sp.sprite.bounds.size;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera != null && mainCamera != lastRaycasterCheckedCamera)
        {
            lastRaycasterCheckedCamera = mainCamera;
            if (mainCamera.GetComponent<UnityEngine.EventSystems.Physics2DRaycaster>() == null)
                mainCamera.gameObject.AddComponent<UnityEngine.EventSystems.Physics2DRaycaster>();
        }
    }
}
