using UnityEngine;

public enum BattleBiomeType { Grass, GrassBase, Ocean, Bridge, Void, VoidBase }
public enum BattleTimePhase { Day, Dusk, Night }

public class BattleEnvironmentController : MonoBehaviour
{
    public SpriteRenderer arenaBackgroundRenderer;

    [Header("Grass Sprites")]
    public Sprite grassDay;
    public Sprite grassDusk;
    public Sprite grassNight;

    [Header("Grass Base Sprites")]
    public Sprite grassBaseDay;
    public Sprite grassBaseDusk;
    public Sprite grassBaseNight;

    [Header("Ocean Sprites")]
    public Sprite oceanDay;
    public Sprite oceanDusk;
    public Sprite oceanNight;

    [Header("Bridge Sprites")]
    public Sprite bridgeDay;
    public Sprite bridgeDusk;
    public Sprite bridgeNight;

    [Header("Void Sprites")]
    public Sprite voidSprite;
    public Sprite voidBaseSprite;

    public void ApplyEnvironment(BattleBiomeType biome, BattleTimePhase timePhase)
    {
        if (arenaBackgroundRenderer == null) return;

        Sprite chosen = biome switch
        {
            BattleBiomeType.Grass => PickByTime(grassDay, grassDusk, grassNight, timePhase),
            BattleBiomeType.GrassBase => PickByTime(grassBaseDay, grassBaseDusk, grassBaseNight, timePhase),
            BattleBiomeType.Ocean => PickByTime(oceanDay, oceanDusk, oceanNight, timePhase),
            BattleBiomeType.Bridge => PickByTime(bridgeDay, bridgeDusk, bridgeNight, timePhase),
            BattleBiomeType.VoidBase => voidBaseSprite != null ? voidBaseSprite : voidSprite,
            BattleBiomeType.Void => voidSprite,
            _ => grassDay
        };

        if (chosen != null)
            arenaBackgroundRenderer.sprite = chosen;
    }

    private Sprite PickByTime(Sprite day, Sprite dusk, Sprite night, BattleTimePhase phase)
    {
        return phase switch
        {
            BattleTimePhase.Dusk => dusk != null ? dusk : day,
            BattleTimePhase.Night => night != null ? night : day,
            _ => day
        };
    }
}