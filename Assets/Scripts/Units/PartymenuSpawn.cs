
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>파티 유닛 프리팹을 지정된 위치에 생성한다.</summary>
public class PartymenuSpawn : MonoBehaviour
{
    private static readonly List<PartymenuSpawn> activeSpawners =
        new List<PartymenuSpawn>();

    [Header("Party Slots")]
    [SerializeField] private GameObject partySettingUI;
    public Unit[] PartySlotUI = new Unit[4];
    public Transform[] PartySlotPosition = new Transform[4];

    private readonly Unit[] spawnedUnits = new Unit[4];

    [Header("Spawn Animation")]
    [SerializeField] private float spawnMoveDuration = 0.5f;
    [SerializeField] private float spawnStartDistance = 10f;

    private void Awake()
    {
        if (!activeSpawners.Contains(this))
            activeSpawners.Add(this);

        ResolvePanelAndSlots();
    }

    private void Start()
    {
        PartySlot();
    }

    private void OnDestroy()
    {
        activeSpawners.Remove(this);
    }

    /// <summary>파티 설정 패널 상태 변경 시 호출한다.</summary>
    public static void NotifyPanelState(GameObject panel)
    {
        if (panel == null || panel.name != "Party Setting UI")
            return;

        PartymenuSpawn spawner = FindSpawnerFor(panel);

        if (spawner == null)
            spawner = panel.AddComponent<PartymenuSpawn>();

        spawner.partySettingUI = panel;
        spawner.ResolvePanelAndSlots();

        if (panel.activeInHierarchy)
            spawner.PartySpawn();
        else
            spawner.ClearSpawnedUnits();
    }

    private static PartymenuSpawn FindSpawnerFor(GameObject panel)
    {
        foreach (PartymenuSpawn spawner in activeSpawners)
        {
            if (spawner != null && spawner.IsForPanel(panel))
                return spawner;
        }

        return panel.GetComponent<PartymenuSpawn>();
    }

    private bool IsForPanel(GameObject panel)
    {
        if (partySettingUI == panel)
            return true;

        foreach (Transform slot in PartySlotPosition)
        {
            if (slot != null && slot.IsChildOf(panel.transform))
                return true;
        }

        return false;
    }

    private void ResolvePanelAndSlots()
    {
        if (partySettingUI == null || PartySlotPosition == null)
            return;

        for (int i = 0; i < PartySlotPosition.Length; i++)
        {
            if (PartySlotPosition[i] == null)
                continue;

            if (PartySlotPosition[i].IsChildOf(partySettingUI.transform))
                continue;

            Transform found = partySettingUI.transform.Find($"Slot {i + 1}");

            if (found != null)
                PartySlotPosition[i] = found;
        }
    }

    public void PartySlot()
    {
        if (PartyManager.instance == null)
        {
            Debug.LogWarning(
                "[PartymenuSpawn] PartyManager 인스턴스를 찾을 수 없습니다."
            );
            return;
        }

        for (int i = 0; i < PartySlotUI.Length; i++)
        {
            PartySlotUI[i] =
                i < PartyManager.instance.partySlots.Length
                ? PartyManager.instance.partySlots[i]
                : null;
        }
    }

    /// <summary>왼쪽에서 슬롯 방향으로 파티 유닛을 생성한다.</summary>
    public void PartySpawn()
    {
        ResolvePanelAndSlots();
        PartySlot();

        for (int i = 0; i < PartySlotUI.Length; i++)
        {
            if (spawnedUnits[i] != null)
            {
                Destroy(spawnedUnits[i].gameObject);
                spawnedUnits[i] = null;
            }

            if (PartySlotUI[i] == null ||
                i >= PartySlotPosition.Length ||
                PartySlotPosition[i] == null)
            {
                continue;
            }

            Transform slot = PartySlotPosition[i];

            // 왼쪽 시작 위치 계산
            Vector3 startPosition =
                slot.position + Vector3.left * spawnStartDistance;

            // 캐릭터 생성
            Unit spawned = Instantiate(
                PartySlotUI[i],
                startPosition,
                slot.rotation
            );

            spawned.name = PartySlotUI[i].name;

            spawned.transform.localScale = Vector3.one;

            spawned.gameObject.SetActive(true);

            spawnedUnits[i] = spawned;

            Debug.Log(
                $"생성: {spawned.name}, 시작 위치: {startPosition}"
            );

            // 슬롯까지 이동 시작
            StartCoroutine(
                MoveToSlot(spawned.transform, slot.position)
            );
        }

        Debug.Log("[PartymenuSpawn] PartySpawn 메서드가 완료되었습니다.");
    }

    /// <summary>캐릭터를 지정된 슬롯까지 부드럽게 이동시킨다.</summary>
    private IEnumerator MoveToSlot(Transform unit, Vector3 target)
    {
        if (unit == null)
            yield break;

        Vector3 start = unit.position;
        float elapsed = 0f;

        while (elapsed < spawnMoveDuration)
        {
            if (unit == null)
                yield break;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                elapsed / spawnMoveDuration
            );

            // 부드러운 감속
            t = Mathf.SmoothStep(0f, 1f, t);

            unit.position = Vector3.Lerp(
                start,
                target,
                t
            );

            yield return null;
        }

        if (unit != null)
            unit.position = target;
    }

    /// <summary>
    /// 씬에 등록된 모든 PartymenuSpawn의 소환 유닛을 회수한다.
    /// </summary>
    public static void RecallAllSpawnedUnits()
    {
        for (int i = activeSpawners.Count - 1; i >= 0; i--)
        {
            PartymenuSpawn spawner = activeSpawners[i];

            if (spawner == null)
            {
                activeSpawners.RemoveAt(i);
                continue;
            }

            spawner.RecallSpawnedUnits();
        }
    }

    public void RecallSpawnedUnits()
    {
        ClearSpawnedUnits();

        Debug.Log("[PartymenuSpawn] 소환된 파티 유닛을 모두 회수했습니다.");
    }

    /// <summary>소환된 모든 캐릭터를 삭제한다.</summary>
    private void ClearSpawnedUnits()
    {
        for (int i = 0; i < spawnedUnits.Length; i++)
        {
            if (spawnedUnits[i] != null)
                Destroy(spawnedUnits[i].gameObject);

            spawnedUnits[i] = null;
        }
    }
}
