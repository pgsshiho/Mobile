using System.Collections.Generic;
using UnityEngine;

public class TurnManager : MonoBehaviour
{
    public static TurnManager instance;

    public List<Unit> turnList = new();

    public Unit currentUnit;

    /// <summary>현재 전투 라운드입니다. 전투 시작 시 1이며 모든 생존 유닛이 행동하면 증가합니다.</summary>
    public int CurrentRound { get; private set; } = 1;

    int currentTurnIndex = 0;
    bool battleEnded = false;

    public bool waitingForTarget = false;
    public GameObject reward;

    private void Awake()
    {
        instance = this;
    }

    public void RegisterRoom(Room room)
    {
        if (room == null ||
            !Room.IsCombatRoom(room.roomType))
        {
            return;
        }

        battleEnded = false;
        waitingForTarget = false;
        currentUnit = null;

        turnList.Clear();

        foreach (Unit party
            in PartyManager.instance.partySlots)
        {
            if (party != null &&
                party.health > 0)
            {
                turnList.Add(party);
            }
        }

        foreach (Enemy enemy
            in room.enemies)
        {
            if (enemy != null &&
                enemy.health > 0)
            {
                turnList.Add(enemy);
            }
        }

        CurrentRound = 1;
        SortTurnListByCurrentSpeed();

        currentTurnIndex = 0;

        StartTurn();
    }
    public void OnUnitDeath(Unit unit)
    {
        if (battleEnded)
            return;

        // 현재 행동 중인 유닛이 지속 피해/반동 등으로 사망할 수 있다.
        // 기존에는 목록에서만 제거되어 currentUnit이 죽은 유닛을 계속 가리키고
        // 이후 StartTurn이 호출되지 않아 전투 UI가 사라진 채 멈췄다.
        bool wasCurrentUnit = currentUnit == unit;

        RemoveUnit(unit);

        if (CheckBattleEnd())
            return;

        if (wasCurrentUnit)
        {
            currentUnit = null;
            EndTurn();
        }
    }
    public void StartTurn()
    {
        if (battleEnded)
            return;

        if (CheckBattleEnd())
            return;

        if (turnList.Count <= 0)
            return;

        if (currentTurnIndex >= turnList.Count)
            currentTurnIndex = 0;

        currentUnit = turnList[currentTurnIndex];

        ItemManager.Instance?.BeginTurn();

        if (currentUnit == null ||
            currentUnit.health <= 0 ||
            !currentUnit.gameObject.activeInHierarchy)
        {
            RemoveUnit(currentUnit);
            StartTurn();
            return;
        }

        BattleManager.instance.StartTurn(currentUnit);

        Debug.Log(currentUnit.Unitname + " 턴");

        currentUnit.MyTurn();
    }

    private static int playerLayer = -1;
    private static int enemyLayer = -1;

    private static void EnsureLayersCached()
    {
        if (playerLayer == -1)
        {
            playerLayer = LayerMask.NameToLayer("Player");
            enemyLayer = LayerMask.NameToLayer("Enemy");
        }
    }

    bool CheckBattleEnd()
    {
        if (battleEnded)
            return true;

        bool playerAlive = false;
        bool enemyAlive = false;

        EnsureLayersCached();

        foreach (Unit unit in turnList)
        {
            if (unit == null ||
                unit.health <= 0)
                continue;

            // 프리팹/런타임 스폰 시 레이어가 바뀌어도 전투 종료가 틀어지지 않게
            // 실제 유닛 타입을 우선하고, 레이어는 레거시 유닛의 보조 판정으로만 쓴다.
            if (unit is PlayerUnit || unit.gameObject.layer == playerLayer)
            {
                playerAlive = true;
            }
            else if (unit is Enemy || unit.gameObject.layer == enemyLayer)
            {
                enemyAlive = true;
            }
        }

        if (!enemyAlive)
        {
            battleEnded = true;
            BattleManager.instance.EndBattle(true);
            return true;
        }

        if (!playerAlive)
        {
            battleEnded = true;
            BattleManager.instance.EndBattle(false);
            return true;
        }

        return false;
    }
    public void EndTurn()
    {
        BattleManager.instance.SKillname("");
        if (currentUnit != null &&
            currentUnit.myturnUI != null)
        {
            currentUnit.myturnUI.SetActive(false);
        }

        if (CheckBattleEnd())
            return;

        currentTurnIndex++;

        if (currentTurnIndex >= turnList.Count)
        {
            currentTurnIndex = 0;
            CurrentRound++;

            // 버프/디버프/상태이상으로 바뀐 최종 속도를 다음 라운드부터 반영한다.
            // 턴 진행 중에는 순서를 유지하여 중복 행동이나 턴 누락을 방지한다.
            SortTurnListByCurrentSpeed();
            Debug.Log($"[TurnManager] {CurrentRound}라운드 시작 - 현재 속도로 턴 순서 갱신");
        }

        StartTurn();
    }

    /// <summary>
    /// 살아있는 유닛을 최종 속도 내림차순으로 정렬한다.
    /// 속도가 동률이면 플레이어가 적보다 먼저 행동하며,
    /// 같은 진영 안에서는 직전 순서를 유지해 매 라운드 순서가 불필요하게 흔들리지 않게 한다.
    /// </summary>
    private void SortTurnListByCurrentSpeed()
    {
        EnsureLayersCached();

        Dictionary<Unit, int> previousOrder = new Dictionary<Unit, int>();

        for (int i = 0; i < turnList.Count; i++)
        {
            Unit unit = turnList[i];
            if (unit != null && !previousOrder.ContainsKey(unit))
                previousOrder.Add(unit, i);
        }

        turnList.Sort((a, b) =>
        {
            int speedComparison = b.GetSpeed().CompareTo(a.GetSpeed());
            if (speedComparison != 0)
                return speedComparison;

            bool aIsPlayer = a != null && a.gameObject.layer == playerLayer;
            bool bIsPlayer = b != null && b.gameObject.layer == playerLayer;
            if (aIsPlayer != bIsPlayer)
                return aIsPlayer ? -1 : 1;

            int aPreviousIndex = previousOrder.TryGetValue(a, out int aIndex)
                ? aIndex
                : int.MaxValue;
            int bPreviousIndex = previousOrder.TryGetValue(b, out int bIndex)
                ? bIndex
                : int.MaxValue;
            return aPreviousIndex.CompareTo(bPreviousIndex);
        });
    }

    public void RemoveUnit(Unit unit)
    {
        if (turnList.Contains(unit))
        {
            int removedIndex =
                turnList.IndexOf(unit);

            turnList.Remove(unit);

            if (removedIndex <= currentTurnIndex)
            {
                currentTurnIndex--;
            }
        }

        if (currentTurnIndex < 0)
            currentTurnIndex = 0;

        if (currentTurnIndex >= turnList.Count)
            currentTurnIndex = 0;
    }
}
