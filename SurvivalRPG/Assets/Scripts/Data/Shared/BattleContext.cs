using Game.Data.Shared.Mobs;
using UnityEngine;

namespace Game.Data.Shared
{
    public enum BattleResult
    {
        None = 0,
        Win = 1,
        Flee = 2,
        Lose = 3
    }

    [CreateAssetMenu(fileName = "BattleContext", menuName = "Game/Battle Context")]
    public class BattleContext : ScriptableObject
    {
        [Header("Encounter State")]
        [SerializeField] private MobData _activeMob;
        [SerializeField] private BattleResult _lastResult = BattleResult.None;
        [SerializeField] private Vector3 _returnPosition;

        public MobData ActiveMob => _activeMob;

        public BattleResult LastResult
        {
            get => _lastResult;
            set => _lastResult = value;
        }

        public Vector3 ReturnPosition => _returnPosition;

        public void SetEncounter(MobData mob, Vector3 playerPos)
        {
            _activeMob = mob;
            _returnPosition = playerPos;
            _lastResult = BattleResult.None;
        }

        public void ClearContext()
        {
            _activeMob = null;
            _lastResult = BattleResult.None;
            _returnPosition = Vector3.zero;
        }
    }
}
