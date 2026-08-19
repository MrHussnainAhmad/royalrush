using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed class MagicRuneModelPreview : MonoBehaviour
{
    const int PreviewLayer = 30;
    static readonly Vector3 PreviewWorldOrigin =
        new Vector3(12000f, 12000f, 12000f);

    [SerializeField] RawImage targetImage;
    [SerializeField] GameObject runeModel;
    [SerializeField] Texture2D baseColorTexture;
    [SerializeField] Texture2D normalTexture;
    [SerializeField] Texture2D fallbackPreviewTexture;
    [SerializeField] Vector3 modelEulerAngles = new Vector3(-8f, 20f, 0f);
    [SerializeField, Min(0f)] float rotationSpeed = 16f;
    [SerializeField, Range(1f, 2f)] float framingPadding = 1.22f;
    [SerializeField, Range(256, 1024)] int textureSize = 512;

    RenderTexture previewTexture;
    Camera previewCamera;
    GameObject previewWorld;
    Transform runePivot;
    readonly List<Material> runtimeMaterials = new List<Material>();

    void Awake()
    {
        HideTargetImage();
    }

    void OnEnable()
    {
        Prepare();
    }

    void OnDisable()
    {
        if (previewCamera != null)
        {
            previewCamera.enabled = false;
        }
    }

    void Update()
    {
        if (runePivot != null && rotationSpeed > 0f)
        {
            runePivot.Rotate(Vector3.up,
                rotationSpeed * Time.unscaledDeltaTime, Space.World);
        }
    }

    void OnDestroy()
    {
        DestroyPreviewResources();
    }

    public void Prepare()
    {
        if (targetImage == null)
        {
            return;
        }

        HideTargetImage();

        try
        {
            EnsurePreviewCreated();
            if (previewTexture == null || previewCamera == null ||
                !previewTexture.IsCreated())
            {
                ShowFallback();
                return;
            }

            previewCamera.enabled = false;
            previewCamera.Render();
            targetImage.texture = previewTexture;
            targetImage.color = Color.white;
            previewCamera.enabled = true;
        }
        catch (System.Exception exception)
        {
            Debug.LogError(
                $"Magic Rune preview could not be rendered: {exception.Message}",
                this);
            DestroyPreviewResources();
            ShowFallback();
        }
    }

    void DestroyPreviewResources()
    {
        if (previewWorld != null)
        {
            Destroy(previewWorld);
            previewWorld = null;
            previewCamera = null;
            runePivot = null;
        }

        if (previewTexture != null)
        {
            previewTexture.Release();
            Destroy(previewTexture);
            previewTexture = null;
        }

        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null)
            {
                Destroy(runtimeMaterials[i]);
            }
        }

        runtimeMaterials.Clear();
    }

    void HideTargetImage()
    {
        if (targetImage == null)
        {
            return;
        }

        targetImage.texture = null;
        targetImage.color = Color.clear;
    }

    void ShowFallback()
    {
        if (targetImage == null)
        {
            return;
        }

        targetImage.texture = fallbackPreviewTexture;
        targetImage.color = fallbackPreviewTexture != null
            ? Color.white
            : Color.clear;
    }

    void EnsurePreviewCreated()
    {
        if (previewWorld != null && previewTexture != null &&
            previewCamera != null)
        {
            return;
        }

        if (targetImage == null || runeModel == null)
        {
            return;
        }

        DestroyPreviewResources();

        int resolvedSize = Mathf.Clamp(textureSize, 256, 1024);
        previewTexture = new RenderTexture(resolvedSize, resolvedSize, 16,
            RenderTextureFormat.ARGB32)
        {
            name = "Magic Rune UI Preview",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1,
            bindTextureMS = false,
            useMipMap = false,
            autoGenerateMips = false
        };
        previewTexture.Create();

        previewWorld = new GameObject("Magic Rune Preview World");
        previewWorld.hideFlags = HideFlags.HideAndDontSave;
        previewWorld.transform.position = PreviewWorldOrigin;
        SetLayerRecursively(previewWorld, PreviewLayer);

        runePivot = new GameObject("Rune Rotation Pivot").transform;
        runePivot.SetParent(previewWorld.transform, false);
        runePivot.localPosition = Vector3.zero;
        runePivot.gameObject.layer = PreviewLayer;

        GameObject model = Instantiate(runeModel, runePivot, false);
        model.name = "Magic Rune Preview Model";
        model.transform.localRotation = Quaternion.Euler(modelEulerAngles);
        DisableImportedSceneComponents(model);
        ApplyPreviewMaterials(model);
        SetLayerRecursively(model, PreviewLayer);
        CenterAndScaleModel(model);

        CreateCamera();
        CreateLight("Rune Warm Key", new Vector3(28f, -32f, 0f),
            new Color(1f, 0.72f, 0.42f, 1f), 1.3f);
        CreateLight("Rune Cool Fill", new Vector3(330f, 24f, 0f),
            new Color(0.34f, 0.58f, 1f, 1f), 0.9f);
        CreateLight("Rune Rim", new Vector3(350f, 155f, 0f),
            new Color(0.3f, 0.85f, 1f, 1f), 0.75f);
    }

    void CreateCamera()
    {
        GameObject cameraObject = new GameObject("Magic Rune Preview Camera",
            typeof(Camera));
        cameraObject.transform.SetParent(previewWorld.transform, false);
        cameraObject.layer = PreviewLayer;
        previewCamera = cameraObject.GetComponent<Camera>();
        previewCamera.targetTexture = previewTexture;
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        previewCamera.cullingMask = 1 << PreviewLayer;
        previewCamera.orthographic = true;
        previewCamera.orthographicSize = 1.35f * framingPadding;
        previewCamera.nearClipPlane = 0.01f;
        previewCamera.farClipPlane = 20f;
        previewCamera.allowHDR = false;
        previewCamera.allowMSAA = false;
        previewCamera.useOcclusionCulling = false;
        previewCamera.transform.position = PreviewWorldOrigin +
            new Vector3(0f, 0f, 5f);
        previewCamera.transform.LookAt(PreviewWorldOrigin);
    }

    void CreateLight(string lightName, Vector3 eulerAngles, Color color,
        float intensity)
    {
        GameObject lightObject = new GameObject(lightName, typeof(Light));
        lightObject.transform.SetParent(previewWorld.transform, false);
        lightObject.transform.localRotation = Quaternion.Euler(eulerAngles);
        lightObject.layer = PreviewLayer;

        Light previewLight = lightObject.GetComponent<Light>();
        previewLight.type = LightType.Directional;
        previewLight.color = color;
        previewLight.intensity = intensity;
        previewLight.shadows = LightShadows.None;
        previewLight.cullingMask = 1 << PreviewLayer;
    }

    static void CenterAndScaleModel(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        if (!TryGetBounds(renderers, out Bounds bounds))
        {
            return;
        }

        float largestDimension = Mathf.Max(bounds.size.x,
            Mathf.Max(bounds.size.y, bounds.size.z));
        if (largestDimension > 0.0001f)
        {
            model.transform.localScale *= 2.2f / largestDimension;
        }

        if (TryGetBounds(renderers, out bounds))
        {
            model.transform.position += PreviewWorldOrigin - bounds.center;
        }
    }

    static bool TryGetBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || !renderer.enabled)
            {
                continue;
            }

            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    static void DisableImportedSceneComponents(GameObject model)
    {
        Camera[] cameras = model.GetComponentsInChildren<Camera>(true);
        for (int i = 0; i < cameras.Length; i++)
        {
            cameras[i].enabled = false;
        }

        Light[] lights = model.GetComponentsInChildren<Light>(true);
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].enabled = false;
        }

        AudioListener[] listeners =
            model.GetComponentsInChildren<AudioListener>(true);
        for (int i = 0; i < listeners.Length; i++)
        {
            listeners[i].enabled = false;
        }
    }

    void ApplyPreviewMaterials(GameObject model)
    {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
        Dictionary<string, Material> materialCache =
            new Dictionary<string, Material>();

        for (int rendererIndex = 0; rendererIndex < renderers.Length;
            rendererIndex++)
        {
            Renderer renderer = renderers[rendererIndex];
            Material[] sourceMaterials = renderer.sharedMaterials;
            Material[] previewMaterials = new Material[sourceMaterials.Length];

            for (int materialIndex = 0; materialIndex < sourceMaterials.Length;
                materialIndex++)
            {
                string role = sourceMaterials[materialIndex] != null
                    ? sourceMaterials[materialIndex].name
                    : renderer.name;
                if (!materialCache.TryGetValue(role, out Material material))
                {
                    material = CreatePreviewMaterial(role);
                    materialCache.Add(role, material);
                    runtimeMaterials.Add(material);
                }

                previewMaterials[materialIndex] = material;
            }

            renderer.sharedMaterials = previewMaterials;
        }
    }

    Material CreatePreviewMaterial(string role)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            shader = Shader.Find("Standard");
        }

        if (shader == null)
        {
            throw new System.InvalidOperationException(
                "No supported preview shader is available.");
        }

        Material material = new Material(shader)
        {
            name = role + " UI Preview",
            enableInstancing = true
        };

        string normalizedRole = role.ToLowerInvariant();
        Color baseColor = new Color(0.08f, 0.28f, 0.82f, 1f);
        Color emissionColor = new Color(0.03f, 0.32f, 1f, 1f) * 1.3f;
        float metallic = 0.15f;
        float smoothness = 0.86f;

        if (normalizedRole.Contains("gold"))
        {
            baseColor = new Color(0.72f, 0.27f, 0.035f, 1f);
            emissionColor = new Color(0.48f, 0.08f, 0.005f, 1f);
            metallic = 0.92f;
            smoothness = 0.78f;
        }
        else if (normalizedRole.Contains("rune"))
        {
            baseColor = new Color(0.5f, 0.92f, 1f, 1f);
            emissionColor = new Color(0.15f, 0.78f, 1f, 1f) * 4f;
            metallic = 0.05f;
            smoothness = 0.9f;
        }
        else if (normalizedRole.Contains("arcane") ||
            normalizedRole.Contains("inner"))
        {
            baseColor = new Color(0.08f, 0.5f, 1f, 1f);
            emissionColor = new Color(0.03f, 0.48f, 1f, 1f) * 3f;
            metallic = 0f;
            smoothness = 0.75f;
        }
        else if (normalizedRole.Contains("gem"))
        {
            baseColor = new Color(0.02f, 0.62f, 1f, 1f);
            emissionColor = new Color(0.02f, 0.7f, 1f, 1f) * 2.2f;
            metallic = 0.25f;
            smoothness = 0.95f;
        }

        SetMaterialColor(material, "_BaseColor", "_Color", baseColor);
        SetMaterialFloat(material, "_Metallic", metallic);
        SetMaterialFloat(material, "_Smoothness", smoothness);

        if (baseColorTexture != null)
        {
            SetMaterialTexture(material, "_BaseMap", "_MainTex",
                baseColorTexture);
        }

        if (normalTexture != null && material.HasProperty("_BumpMap"))
        {
            material.SetTexture("_BumpMap", normalTexture);
            material.EnableKeyword("_NORMALMAP");
        }

        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", emissionColor);
            material.EnableKeyword("_EMISSION");
        }

        return material;
    }

    static void SetMaterialColor(Material material, string preferredProperty,
        string fallbackProperty, Color color)
    {
        if (material.HasProperty(preferredProperty))
        {
            material.SetColor(preferredProperty, color);
        }
        else if (material.HasProperty(fallbackProperty))
        {
            material.SetColor(fallbackProperty, color);
        }
    }

    static void SetMaterialFloat(Material material, string property,
        float value)
    {
        if (material.HasProperty(property))
        {
            material.SetFloat(property, value);
        }
    }

    static void SetMaterialTexture(Material material, string preferredProperty,
        string fallbackProperty, Texture texture)
    {
        if (material.HasProperty(preferredProperty))
        {
            material.SetTexture(preferredProperty, texture);
        }
        else if (material.HasProperty(fallbackProperty))
        {
            material.SetTexture(fallbackProperty, texture);
        }
    }

    static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        for (int i = 0; i < root.transform.childCount; i++)
        {
            SetLayerRecursively(root.transform.GetChild(i).gameObject, layer);
        }
    }
}
