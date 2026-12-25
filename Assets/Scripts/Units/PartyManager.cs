using System;
using UnityEngine;
using UnityEngine.EventSystems;
public class PartyManager : MonoBehaviour
{
    public static PartyManager instance;
    public static event Action OnPartyChanged;

    public Unit[] partySlots = new Unit[4];

    private void Awake()
    {
        instance = this;
    }

    public void Start()
    {
        LoadParty();
    }

    public void SaveParty()
    {
        Save.SaveParty(partySlots);
    }

    public void LoadParty()
    {
        bool hasAnyData = Save.HasPartySaveData(partySlots.Length);

        ClearOwnedPartyInstances();

        for (int i = 0; i < partySlots.Length; i++)
        {
            string unitName = Save.GetPartySlotUnitName(i);

            if (!string.IsNullOrEmpty(unitName))
            {
                Unit prefab = Resources.Load<Unit>($"Unit/{unitName}");
                partySlots[i] = CreatePartySlotInstance(prefab);
            }
            else
            {
                partySlots[i] = null;
            }
        }

        // 저장된 파티 데이터가 전혀 없을 경우
        if (!hasAnyData)
        {
            SetDefaultParty();
        }
        else
        {
            NotifyPartyChanged();
        }
    }

    private void SetDefaultParty()
    {
        Debug.Log("저장된 파티 데이터가 없어 기본 파티를 생성합니다.");

        Unit defaultWarrior = Resources.Load<Unit>("Unit/Cutter");
        if (defaultWarrior != null)
        {
            partySlots[0] = CreatePartySlotInstance(defaultWarrior);
        }
        SaveParty();
        NotifyPartyChanged();
    }

    private void ClearOwnedPartyInstances()
    {
        if (partySlots == null)
            return;

        for (int i = 0; i < partySlots.Length; i++)
        {
            Unit existing = partySlots[i];
            if (existing != null &&
                existing.gameObject.scene.IsValid() &&
                existing.transform.IsChildOf(transform))
            {
                Destroy(existing.gameObject);
            }

            partySlots[i] = null;
        }
    }

    private Unit CreatePartySlotInstance(Unit source)
    {
        if (source == null)
            return null;

        // 씬 오브젝트(예: 방 UI에 배치된 유닛)가 전달된 경우에도 원본 씬 오브젝트를 직접 쓰지 않고
        // Resources 프리팹 또는 복제본으로 새 인스턴스를 생성해 사망 후 재영입 시 상태가 오염되지 않게 한다.
        string baseName = GetUnitBaseName(source);
        Unit template = source;
        if (source.gameObject.scene.IsValid() && !string.IsNullOrEmpty(baseName))
        {
            Unit resourcePrefab = Resources.Load<Unit>($"Unit/{baseName}");
            if (resourcePrefab != null)
                template = resourcePrefab;
        }

        Unit instance = Instantiate(template, transform);
        instance.name = string.IsNullOrEmpty(baseName) ? template.name : baseName;
        instance.gameObject.SetActive(false);
        return instance;
    }

    private static string GetUnitBaseName(Unit unit)
    {
        return unit != null ? unit.name.Replace("(Clone)", "").Trim() : string.Empty;
    }

    private static bool IsSlotUnitAlive(Unit unit)
    {
        return unit != null && unit.health > 0f && !unit.IsDying;
    }

    private static void NotifyPartyChanged()
    {
        OnPartyChanged?.Invoke();
    }

    /// <summary>
    /// 현재 파티에 동일한 유닛이 살아있는 상태로 소속되어 있는지 확인합니다.
    /// 사망했거나 제거된 유닛은 false를 반환하여 재영입이 가능하도록 합니다.
    /// </summary>
    public bool HasUnit(Unit unit)
    {
        if (unit == null || partySlots == null)
            return false;

        string targetName = GetUnitBaseName(unit);
        for (int i = 0; i < partySlots.Length; i++)
        {
            Unit slotUnit = partySlots[i];
            if (!IsSlotUnitAlive(slotUnit))
                continue;

            if (slotUnit == unit || (!string.IsNullOrEmpty(targetName) && GetUnitBaseName(slotUnit) == targetName))
                return true;
        }

        return false;
    }

    /// <summary>
    /// 사망 처리 중 전투가 종료되는 등의 이유로 파티 슬롯에 남은 사망 유닛을 즉시 정리합니다.
    /// </summary>
    public bool PruneDeadUnits()
    {
        if (partySlots == null)
            return false;

        bool removed = false;
        for (int i = 0; i < partySlots.Length; i++)
        {
            Unit slotUnit = partySlots[i];
            if (slotUnit == null || IsSlotUnitAlive(slotUnit))
                continue;

            partySlots[i] = null;
            if (slotUnit.gameObject.scene.IsValid() && slotUnit.transform.IsChildOf(transform))
            {
                Destroy(slotUnit.gameObject);
            }
            removed = true;
        }

        if (removed)
        {
            ShiftPartyForward();
            SaveParty();
            NotifyPartyChanged();
        }

        return removed;
    }

    public bool Add(Unit unit)
    {
        if (unit == null || partySlots == null) return false;

        PruneDeadUnits();

        if (HasUnit(unit))
            return false;

        if (IsPartyFull())
            return false;

        for (int i = 0; i < partySlots.Length; i++)
        {
            if (partySlots[i] == null)
            {
                partySlots[i] = CreatePartySlotInstance(unit);
                SaveParty();
                NotifyPartyChanged();
                return true;
            }
        }

        return false;
    }

    public bool Remove(Unit unit)
    {
        if (unit == null) return false;

        string targetName = GetUnitBaseName(unit);
        bool removed = false;
        for (int i = 0; i < partySlots.Length; i++)
        {
            if (partySlots[i] == unit ||
                (!string.IsNullOrEmpty(targetName) && GetUnitBaseName(partySlots[i]) == targetName))
            {
                Unit old = partySlots[i];
                partySlots[i] = null;
                if (old != null && old.gameObject.scene.IsValid() && old.transform.IsChildOf(transform))
                {
                    Destroy(old.gameObject);
                }
                removed = true;
                break;
            }
        }

        if (removed)
        {
            ShiftPartyForward();
            SaveParty();
            NotifyPartyChanged();
        }

        return removed;
    }

    /// <summary>
    /// 빈 슬롯(null 또는 사망 유닛)을 건너뛰고 살아있는 파티원들을 0번 슬롯부터 순서대로 앞으로 당겨 정렬합니다.
    /// </summary>
    public void ShiftPartyForward()
    {
        if (partySlots == null) return;

        Unit[] compact = new Unit[partySlots.Length];
        int writeIdx = 0;

        for (int i = 0; i < partySlots.Length; i++)
        {
            Unit u = partySlots[i];
            if (u != null && u.health > 0)
            {
                compact[writeIdx++] = u;
            }
        }

        partySlots = compact;
    }


    /// <summary>
    /// 파티 슬롯(4칸)이 모두 채워져 있는지 확인합니다. 빈 슬롯이 없으면 true를 반환합니다.
    /// </summary>
    public bool IsPartyFull()
    {
        if (partySlots == null || partySlots.Length == 0) return false;

        for (int i = 0; i < partySlots.Length; i++)
        {
            if (!IsSlotUnitAlive(partySlots[i]))
            {
                return false; // 빈 슬롯 또는 사망 슬롯이 있으므로 가득 차지 않음
            }
        }

        return true; // 4칸 모두 살아있는 유닛이 채워짐
    }

    /// <summary>
    /// 지정된 Transform 위치 배열에 맞추어 파티 유닛들을 씬에 배치(필요시 인스턴스화)합니다.
    /// </summary>
    public void PlacePartyAtPositions(Transform[] positions)
    {
        if (positions == null || positions.Length == 0) return;

        for (int i = 0; i < partySlots.Length; i++)
        {
            if (partySlots[i] == null) continue;

            Transform targetPoint = (i < positions.Length && positions[i] != null) ? positions[i] : null;
            Vector3 targetPos = (targetPoint != null) ? targetPoint.position : Vector3.zero;
            Quaternion targetRot = (targetPoint != null) ? targetPoint.rotation : Quaternion.identity;

            // 씬에 인스턴스화되지 않은 프리팹 에셋인 경우 씬에 Instantiate
            if (!partySlots[i].gameObject.scene.IsValid())
            {
                Unit instance = Instantiate(partySlots[i], targetPos, targetRot, transform);
                instance.name = partySlots[i].name;
                partySlots[i] = instance;
            }
            else
            {
                // 이미 씬에 존재하는 인스턴스인 경우 위치 및 회전 이동
                if (targetPoint != null)
                {
                    partySlots[i].transform.position = targetPos;
                    partySlots[i].transform.rotation = targetRot;
                }
            }

            partySlots[i].gameObject.SetActive(true);
        }
    }

    /// <summary>
    /// 필드에 배치된 파티 유닛들을 비활성화하여 회수합니다.
    /// </summary>
    public void RecallParty()
    {
        if (partySlots == null) return;

        for (int i = 0; i < partySlots.Length; i++)
        {
            if (partySlots[i] != null && partySlots[i].gameObject.scene.IsValid())
            {
                partySlots[i].gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// 지정된 유닛의 파티 슬롯 인덱스를 반환합니다. 없으면 -1을 반환합니다.
    /// </summary>
    public int GetPlayerIndex(Unit unit)
    {
        if (partySlots == null || unit == null) return -1;
        for (int i = 0; i < partySlots.Length; i++)
        {
            if (partySlots[i] == unit) return i;
        }
        return -1;
    }

    /// <summary>
    /// 두 슬롯의 유닛 위치를 교환하고 필드 Transform 배치를 갱신합니다.
    /// </summary>
    public void SwapPartySlots(int indexA, int indexB)
    {
        if (partySlots == null) return;
        if (indexA < 0 || indexA >= partySlots.Length || indexB < 0 || indexB >= partySlots.Length) return;
        if (indexA == indexB) return;

        Unit temp = partySlots[indexA];
        partySlots[indexA] = partySlots[indexB];
        partySlots[indexB] = temp;

        if (BattleManager.instance != null && BattleManager.instance.Party != null)
        {
            PlacePartyAtPositions(BattleManager.instance.Party);
        }
    }
}
