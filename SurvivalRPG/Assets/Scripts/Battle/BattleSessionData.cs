using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BattleSessionData
{
    public static BattleMobData pendingMobData;
    public static BattleBiomeType currentBiome = BattleBiomeType.Grass;
    public static BattleTimePhase currentTimePhase = BattleTimePhase.Day;

    public static bool hasReturnState = false;
    public static string survivalSceneName = "SurvivalScene";
    public static Vector3 returnPlayerPosition;
    public static string defeatedEnemyUniqueId;
    public static bool lastBattleWon = false;
}

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }
    private CanvasGroup fadeCanvasGroup;
    private bool isTransitioning = false;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        BuildFadeOverlay();
    }

    private void BuildFadeOverlay()
    {
        GameObject canvasObj = new GameObject("FadeTransitionCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        GameObject panel = new GameObject("BlackFadePanel");
        panel.transform.SetParent(canvasObj.transform, false);

        Image img = panel.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;

        RectTransform rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        fadeCanvasGroup = panel.AddComponent<CanvasGroup>();
        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.blocksRaycasts = false;
    }

    public void StartBattleTransition(
        BattleMobData mobData,
        BattleBiomeType biome,
        BattleTimePhase timePhase,
        Vector3 survivalPlayerPos,
        string enemyUniqueId,
        string battleSceneName = "BattleScene",
        float fadeDuration = 0.45f)
    {
        if (isTransitioning) return;

        BattleSessionData.pendingMobData = mobData;
        BattleSessionData.currentBiome = biome;
        BattleSessionData.currentTimePhase = timePhase;
        BattleSessionData.hasReturnState = true;
        BattleSessionData.survivalSceneName = SceneManager.GetActiveScene().name;
        BattleSessionData.returnPlayerPosition = survivalPlayerPos;
        BattleSessionData.defeatedEnemyUniqueId = enemyUniqueId;
        BattleSessionData.lastBattleWon = false;

        StartCoroutine(TransitionRoutine(battleSceneName, fadeDuration));
    }

    public void ReturnToSurvivalTransition(bool wonBattle, float fadeDuration = 0.45f)
    {
        if (isTransitioning) return;
        BattleSessionData.lastBattleWon = wonBattle;
        StartCoroutine(TransitionRoutine(BattleSessionData.survivalSceneName, fadeDuration));
    }

    private IEnumerator TransitionRoutine(string targetScene, float duration)
    {
        isTransitioning = true;
        fadeCanvasGroup.blocksRaycasts = true;

        // Fade Out ke Hitam
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            fadeCanvasGroup.alpha = Mathf.Clamp01(t / duration);
            yield return null;
        }
        fadeCanvasGroup.alpha = 1f;

        AsyncOperation op = SceneManager.LoadSceneAsync(targetScene);
        while (!op.isDone) yield return null;

        // Kembalikan posisi player saat balik ke SurvivalScene
        if (targetScene == BattleSessionData.survivalSceneName && BattleSessionData.hasReturnState)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) player.transform.position = BattleSessionData.returnPlayerPosition;
        }

        // Fade In ke Scene Baru
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            fadeCanvasGroup.alpha = 1f - Mathf.Clamp01(t / duration);
            yield return null;
        }
        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.blocksRaycasts = false;
        isTransitioning = false;
    }
}