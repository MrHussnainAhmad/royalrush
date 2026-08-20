using System;
using UnityEngine;

public enum CharacterPurchaseCurrency
{
    Coins = 0,
    MagicRune = 1
}

public enum CharacterPower
{
    None = 0,
    FreeRespawn = 1,
    DoubleCoins = 2,
    ScoreMultiplier = 3,
    ShieldBoost = 4,
    MagnetBoost = 5
}

public static class CharacterPowerDetails
{
    public static string GetDisplayName(CharacterPower power)
    {
        return power switch
        {
            CharacterPower.FreeRespawn => "Rebirth",
            CharacterPower.DoubleCoins => "Harvester",
            CharacterPower.ScoreMultiplier => "Royal Momentum",
            CharacterPower.ShieldBoost => "Super Shield",
            CharacterPower.MagnetBoost => "Collector",
            _ => "Standard Runner"
        };
    }

    public static string GetExactBenefit(CharacterPower power)
    {
        return power switch
        {
            CharacterPower.FreeRespawn =>
                "FIRST RESPAWN COSTS 0 MAGIC RUNES",
            CharacterPower.DoubleCoins =>
                "EVERY COLLECTED COIN IS WORTH 2X",
            CharacterPower.ScoreMultiplier =>
                "DAILY STAR SCORE IS WORTH 2X",
            CharacterPower.ShieldBoost =>
                "FLASH SHIELD LASTS 2X LONGER",
            CharacterPower.MagnetBoost =>
                "MAGNET POWER LASTS 2X LONGER",
            _ => "NO PASSIVE POWER"
        };
    }
}

[Serializable]
public struct DeprecatedCharacter
{
    public string Id;
    public int RefundPrice;
    public CharacterPurchaseCurrency RefundCurrency;
}

[Serializable]
public sealed class CharacterDefinition
{
    [SerializeField] string id;
    [SerializeField] string displayName;
    [SerializeField] GameObject model;
    [SerializeField, Min(1)] int price = 1;
    [SerializeField] CharacterPurchaseCurrency purchaseCurrency =
        CharacterPurchaseCurrency.Coins;
    [SerializeField] AnimationClip idleAnimation;
    [SerializeField] AnimationClip runAnimation;
    [SerializeField] Vector3 rotationOffset;
    [SerializeField, Min(0.01f)] float scaleMultiplier = 1f;
    [SerializeField] float groundOffset;
    [SerializeField] CharacterPower power = CharacterPower.None;

    public string Id => id;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName)
        ? (model != null ? model.name : "Character")
        : displayName;
    public GameObject Model => model;
    public int Price => Mathf.Max(1, price);
    public CharacterPurchaseCurrency PurchaseCurrency => purchaseCurrency;
    public bool UsesMagicRunes =>
        purchaseCurrency == CharacterPurchaseCurrency.MagicRune;
    public AnimationClip IdleAnimation => idleAnimation;
    public AnimationClip RunAnimation => runAnimation;
    public Vector3 RotationOffset => rotationOffset;
    public float ScaleMultiplier => Mathf.Max(0.01f, scaleMultiplier);
    public float GroundOffset => groundOffset;
    public CharacterPower Power => power;
    public bool IsValid => !string.IsNullOrWhiteSpace(id) && model != null;

    public CharacterDefinition(string stableId, string name, GameObject sourceModel,
        int coinPrice = 1, AnimationClip idleClip = null,
        CharacterPurchaseCurrency currency = CharacterPurchaseCurrency.Coins)
    {
        id = stableId;
        displayName = name;
        model = sourceModel;
        price = Mathf.Max(1, coinPrice);
        purchaseCurrency = currency;
        idleAnimation = idleClip;
        rotationOffset = Vector3.zero;
        scaleMultiplier = 1f;
        groundOffset = 0f;
    }
}

[CreateAssetMenu(fileName = "CharacterCatalog", menuName = "Royal Rush/Character Catalog")]
public sealed class CharacterCatalog : ScriptableObject
{
    [SerializeField] CharacterDefinition[] characters;
    [SerializeField] DeprecatedCharacter[] deprecatedCharacters;
    [SerializeField, HideInInspector] GameObject[] models;
    [SerializeField] Sprite buttonSprite;
    [SerializeField] Sprite backgroundSprite;

    [Header("Runtime Character Components")]
    [SerializeField] bool disableEmbeddedCameras = true;
    [SerializeField] bool disableEmbeddedLights = true;
    [SerializeField] bool disableEmbeddedColliders = true;
    [SerializeField] bool disableEmbeddedRigidbodyPhysics = true;
    [SerializeField] bool disableLegacyAnimationComponents = true;

    [Header("Runtime Character Animator")]
    [SerializeField] bool animatorApplyRootMotion;
    [SerializeField] AnimatorCullingMode animatorCullingMode =
        AnimatorCullingMode.AlwaysAnimate;
    [SerializeField] AnimatorUpdateMode animatorUpdateMode =
        AnimatorUpdateMode.Normal;
    [SerializeField, Min(0f)] float animatorPlaybackSpeed = 1f;

    CharacterDefinition[] legacyDefinitions;

    public CharacterDefinition[] Characters
    {
        get
        {
            if (characters != null && characters.Length > 0)
            {
                return characters;
            }

            if (legacyDefinitions != null)
            {
                return legacyDefinitions;
            }

            if (models == null || models.Length == 0)
            {
                legacyDefinitions = Array.Empty<CharacterDefinition>();
                return legacyDefinitions;
            }

            legacyDefinitions = new CharacterDefinition[models.Length];
            for (int i = 0; i < models.Length; i++)
            {
                GameObject model = models[i];
                string fallbackId = model != null
                    ? model.name.Trim().ToLowerInvariant().Replace(' ', '_')
                    : $"missing_{i}";
                legacyDefinitions[i] = new CharacterDefinition(fallbackId,
                    model != null ? model.name : "Missing Character", model, 1);
            }

            return legacyDefinitions;
        }
    }

    public DeprecatedCharacter[] DeprecatedCharacters => deprecatedCharacters != null ? deprecatedCharacters : Array.Empty<DeprecatedCharacter>();

    public Sprite ButtonSprite => buttonSprite;
    public Sprite BackgroundSprite => backgroundSprite;
    public bool DisableEmbeddedCameras => disableEmbeddedCameras;
    public bool DisableEmbeddedLights => disableEmbeddedLights;
    public bool DisableEmbeddedColliders => disableEmbeddedColliders;
    public bool DisableEmbeddedRigidbodyPhysics =>
        disableEmbeddedRigidbodyPhysics;
    public bool DisableLegacyAnimationComponents =>
        disableLegacyAnimationComponents;
    public bool AnimatorApplyRootMotion => animatorApplyRootMotion;
    public AnimatorCullingMode AnimatorCullingMode => animatorCullingMode;
    public AnimatorUpdateMode AnimatorUpdateMode => animatorUpdateMode;
    public float AnimatorPlaybackSpeed => animatorPlaybackSpeed;
}
