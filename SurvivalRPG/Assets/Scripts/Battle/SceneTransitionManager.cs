using UnityEngine;

public class EnemyEncounterTrigger : MonoBehaviour
{
    public string uniqueEnemyId = "Bee_01";
    public BattleMobData mobData;
    public BattleBiomeType currentBiome = BattleBiomeType.Grass;
    public BattleTimePhase currentTimePhase = BattleTimePhase.Day;
    public string battleSceneName = "BattleScene";

    private bool triggered = false;

    private void Start()
    {
        // Nonaktifkan musuh di Survival jika baru saja dikalahkan di Battle
        if (BattleSessionData.lastBattleWon && BattleSessionData.defeatedEnemyUniqueId == uniqueEnemyId)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (triggered || !other.CompareTag("Player")) return;
        triggered = true;

        if (SceneTransitionManager.Instance == null)
        {
            GameObject mgr = new GameObject("SceneTransitionManager");
            mgr.AddComponent<SceneTransitionManager>();
        }

        SceneTransitionManager.Instance.StartBattleTransition(
            mobData,
            currentBiome,
            currentTimePhase,
            other.transform.position,
            uniqueEnemyId,
            battleSceneName
        );
    }
}