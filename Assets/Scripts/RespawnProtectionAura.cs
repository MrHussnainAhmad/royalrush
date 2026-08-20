using UnityEngine;

/// <summary>
/// A lightweight, procedural post-respawn shield. It deliberately uses no
/// pickup model or HUD icon; the cyan rings around the live character are the
/// complete presentation.
/// </summary>
[DisallowMultipleComponent]
public sealed class RespawnProtectionAura : MonoBehaviour
{
    const int SegmentCount = 72;
    const int RingCount = 3;

    static readonly Color CoreColor = new Color(0.18f, 0.82f, 1f, 0.95f);
    static readonly Color GlowColor = new Color(0.1f, 0.68f, 1f, 0.22f);

    readonly LineRenderer[] coreRings = new LineRenderer[RingCount];
    readonly LineRenderer[] glowRings = new LineRenderer[RingCount];
    readonly float[] baseHeights = { 0.72f, 1.02f, 1.32f };
    readonly float[] baseRadii = { 0.72f, 1.02f, 0.82f };

    GameObject auraRoot;
    Material coreMaterial;
    Material glowMaterial;
    Light auraLight;
    float expiresAt;

    public void ShowUntil(float expiryTime)
    {
        EnsureBuilt();
        expiresAt = Mathf.Max(expiresAt, expiryTime);
        auraRoot.SetActive(true);
        UpdatePresentation();
    }

    public void Hide()
    {
        expiresAt = 0f;
        if (auraRoot != null)
        {
            auraRoot.SetActive(false);
        }
    }

    void LateUpdate()
    {
        if (auraRoot == null || !auraRoot.activeSelf)
        {
            return;
        }

        if (Time.time >= expiresAt)
        {
            Hide();
            return;
        }

        UpdatePresentation();
    }

    void EnsureBuilt()
    {
        if (auraRoot != null)
        {
            return;
        }

        auraRoot = new GameObject("Respawn Protection Aura");
        auraRoot.transform.SetParent(transform, false);

        Shader shader = Shader.Find("Sprites/Default");
        coreMaterial = new Material(shader)
        {
            name = "Respawn Aura Core (Runtime)",
            color = Color.white,
            hideFlags = HideFlags.DontSave
        };
        glowMaterial = new Material(shader)
        {
            name = "Respawn Aura Glow (Runtime)",
            color = Color.white,
            hideFlags = HideFlags.DontSave
        };

        for (int i = 0; i < RingCount; i++)
        {
            glowRings[i] = CreateRing("Glow Ring " + (i + 1),
                glowMaterial, 0.13f, GlowColor);
            coreRings[i] = CreateRing("Energy Ring " + (i + 1),
                coreMaterial, 0.032f, CoreColor);
        }

        GameObject lightObject = new GameObject("Aura Light");
        lightObject.transform.SetParent(auraRoot.transform, false);
        lightObject.transform.localPosition = Vector3.up;
        auraLight = lightObject.AddComponent<Light>();
        auraLight.type = LightType.Point;
        auraLight.color = new Color(0.15f, 0.72f, 1f);
        auraLight.range = 3.2f;
        auraLight.intensity = 1.15f;
        auraLight.shadows = LightShadows.None;
    }

    LineRenderer CreateRing(string ringName, Material material, float width,
        Color color)
    {
        GameObject ringObject = new GameObject(ringName);
        ringObject.transform.SetParent(auraRoot.transform, false);

        LineRenderer ring = ringObject.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = SegmentCount;
        ring.widthMultiplier = width;
        ring.numCornerVertices = 3;
        ring.numCapVertices = 2;
        ring.textureMode = LineTextureMode.Stretch;
        ring.alignment = LineAlignment.TransformZ;
        ring.sharedMaterial = material;
        ring.startColor = color;
        ring.endColor = color;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return ring;
    }

    void UpdatePresentation()
    {
        float time = Time.time;
        float remaining = Mathf.Max(0f, expiresAt - time);
        float fade = Mathf.Clamp01(remaining * 2.5f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(time * 8f);

        for (int ringIndex = 0; ringIndex < RingCount; ringIndex++)
        {
            float radius = baseRadii[ringIndex] *
                (1f + Mathf.Sin(time * (3.2f + ringIndex * 0.45f) +
                    ringIndex * 1.7f) * 0.055f);
            float phase = time * (1.8f + ringIndex * 0.55f) +
                ringIndex * 2.1f;

            for (int segment = 0; segment < SegmentCount; segment++)
            {
                float angle = segment * Mathf.PI * 2f / SegmentCount + phase;
                float verticalWave = Mathf.Sin(angle * 3f + time * 5f) * 0.025f;
                Vector3 point = new Vector3(Mathf.Cos(angle) * radius,
                    baseHeights[ringIndex] + verticalWave,
                    Mathf.Sin(angle) * radius);
                coreRings[ringIndex].SetPosition(segment, point);
                glowRings[ringIndex].SetPosition(segment, point);
            }

            Color core = CoreColor;
            core.a *= fade * (0.82f + pulse * 0.18f);
            coreRings[ringIndex].startColor = core;
            coreRings[ringIndex].endColor = core;

            Color glow = GlowColor;
            glow.a *= fade * (0.72f + pulse * 0.28f);
            glowRings[ringIndex].startColor = glow;
            glowRings[ringIndex].endColor = glow;
        }

        auraLight.intensity = fade * (0.85f + pulse * 0.55f);
    }

    void OnDestroy()
    {
        if (coreMaterial != null)
        {
            Destroy(coreMaterial);
        }

        if (glowMaterial != null)
        {
            Destroy(glowMaterial);
        }
    }
}
