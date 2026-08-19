using System.Collections.Generic;
using UnityEngine;

public class CharacterVisualLoader
{
    class CachedCharacterController
    {
        public RuntimeAnimatorController BaseController;
        public CharacterDefinition Character;
        public RuntimeAnimatorController Controller;
    }

    const string MenuIdleStateName = "MenuIdle";

    static readonly List<CachedCharacterController> CharacterControllers =
        new List<CachedCharacterController>();

    public static Animator LoadCharacter(GameObject characterPrefab,
        RuntimeAnimatorController controller, Transform mount,
        CharacterDefinition character, CharacterCatalog runtimeSettings)
    {
        if (characterPrefab == null)
        {
            return null;
        }

        GameObject model = Object.Instantiate(characterPrefab, mount);
        model.name = characterPrefab.name;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        if (TryGetRendererBounds(model, out Bounds bounds) && bounds.size.y > 0f)
        {
            float scale = 1f / bounds.size.y;
            model.transform.localScale = new Vector3(scale, scale, scale);
        }

        PrepareVisualOnlyComponents(model, runtimeSettings);
        Animator animator = FindHumanoidAnimator(model);
        if (animator != null)
        {
            ConfigureAnimator(animator, GetCharacterController(controller,
                character),
                runtimeSettings, playMenuIdle: false);

            GameObject visualChild = FindDirectVisualChild(mount, animator);
            if (visualChild != null && visualChild != model)
            {
                visualChild.transform.localPosition = Vector3.zero;
                visualChild.transform.localRotation = Quaternion.identity;
                visualChild.transform.localScale = Vector3.one;
            }
        }

        return animator;
    }

    public static Animator LoadMenuCharacter(GameObject characterPrefab,
        RuntimeAnimatorController controller, Transform mount,
        CharacterDefinition character, CharacterCatalog runtimeSettings)
    {
        if (characterPrefab == null)
        {
            return null;
        }

        GameObject model = Object.Instantiate(characterPrefab, mount);
        model.name = characterPrefab.name;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        PrepareVisualOnlyComponents(model, runtimeSettings);
        Animator animator = FindHumanoidAnimator(model);
        if (animator != null)
        {
            ConfigureAnimator(animator, GetCharacterController(controller,
                character),
                runtimeSettings, playMenuIdle: true);
        }

        return animator;
    }

    public static void PlayMenuIdle(Animator animator)
    {
        if (animator == null || !animator.isActiveAndEnabled ||
            animator.runtimeAnimatorController == null)
        {
            return;
        }

        animator.speed = Mathf.Max(0.01f, animator.speed);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.ResetTrigger("Play");

        animator.Play(MenuIdleStateName, 0, 0f);
    }

    static RuntimeAnimatorController GetCharacterController(
        RuntimeAnimatorController baseController, CharacterDefinition character)
    {
        if (baseController == null || character == null || character.IdleAnimation == null)
        {
            return baseController;
        }

        foreach (CachedCharacterController cached in CharacterControllers)
        {
            if (cached.BaseController == baseController &&
                cached.Character == character &&
                cached.Controller != null)
            {
                return cached.Controller;
            }
        }

        AnimatorOverrideController overrideController =
            new AnimatorOverrideController(baseController)
            {
                name = baseController.name + " - " + character.IdleAnimation.name
            };
        List<KeyValuePair<AnimationClip, AnimationClip>> overrides =
            new List<KeyValuePair<AnimationClip, AnimationClip>>(
                overrideController.overridesCount);
        overrideController.GetOverrides(overrides);

        bool replacedIdle = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original == null)
            {
                continue;
            }

            if (IsIdleClipName(original.name))
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(
                    original, character.IdleAnimation);
                replacedIdle = true;
            }
        }

        if (!replacedIdle)
        {
            Object.Destroy(overrideController);
            return baseController;
        }

        overrideController.ApplyOverrides(overrides);
        CharacterControllers.Add(new CachedCharacterController
        {
            BaseController = baseController,
            Character = character,
            Controller = overrideController
        });
        return overrideController;
    }

    static bool IsIdleClipName(string clipName)
    {
        return !string.IsNullOrEmpty(clipName) &&
            clipName.IndexOf("idle", System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static bool HasValidHumanoidAvatar(GameObject model)
    {
        if (model == null)
        {
            return false;
        }

        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
        {
            if (animator.avatar != null && animator.avatar.isValid &&
                animator.avatar.isHuman)
            {
                return true;
            }
        }

        return false;
    }

    static GameObject FindDirectVisualChild(Transform mount, Animator animator)
    {
        if (mount == null || animator == null)
        {
            return null;
        }

        Transform candidate = animator.transform;
        while (candidate.parent != null && candidate.parent != mount)
        {
            candidate = candidate.parent;
        }

        return candidate.parent == mount ? candidate.gameObject : null;
    }

    static Animator FindHumanoidAnimator(GameObject model)
    {
        Animator[] animators = model.GetComponentsInChildren<Animator>(true);
        Animator selected = null;
        foreach (Animator animator in animators)
        {
            bool isUsable = animator.avatar != null && animator.avatar.isValid &&
                animator.avatar.isHuman;
            if (selected == null && isUsable)
            {
                selected = animator;
            }
            else
            {
                animator.enabled = false;
            }
        }

        if (selected != null)
        {
            selected.enabled = true;
        }

        return selected;
    }

    static void ConfigureAnimator(Animator animator,
        RuntimeAnimatorController controller, CharacterCatalog runtimeSettings,
        bool playMenuIdle)
    {
        bool wasEnabled = animator.enabled;
        animator.enabled = false;
        animator.runtimeAnimatorController = controller;
        if (runtimeSettings != null)
        {
            animator.applyRootMotion = runtimeSettings.AnimatorApplyRootMotion;
            animator.cullingMode = runtimeSettings.AnimatorCullingMode;
            animator.updateMode = runtimeSettings.AnimatorUpdateMode;
            animator.speed = Mathf.Max(0.01f, runtimeSettings.AnimatorPlaybackSpeed);
        }
        else
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.speed = 1f;
        }

        if (controller != null)
        {
            animator.enabled = true;
        }
        else
        {
            return;
        }

        if (playMenuIdle)
        {
            PlayMenuIdle(animator);
        }
    }

    static void PrepareVisualOnlyComponents(GameObject model,
        CharacterCatalog runtimeSettings)
    {
        foreach (SkinnedMeshRenderer skinned in
            model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skinned.updateWhenOffscreen = true;
        }

        if (runtimeSettings == null)
        {
            return;
        }

        if (runtimeSettings.DisableEmbeddedCameras)
        {
            foreach (Camera modelCamera in
                model.GetComponentsInChildren<Camera>(true))
            {
                modelCamera.enabled = false;
            }
        }

        if (runtimeSettings.DisableEmbeddedLights)
        {
            foreach (Light modelLight in
                model.GetComponentsInChildren<Light>(true))
            {
                modelLight.enabled = false;
            }
        }

        if (runtimeSettings.DisableEmbeddedColliders)
        {
            foreach (Collider modelCollider in
                model.GetComponentsInChildren<Collider>(true))
            {
                modelCollider.enabled = false;
            }
        }

        if (runtimeSettings.DisableEmbeddedRigidbodyPhysics)
        {
            foreach (Rigidbody modelBody in
                model.GetComponentsInChildren<Rigidbody>(true))
            {
                modelBody.useGravity = false;
                modelBody.isKinematic = true;
                modelBody.detectCollisions = false;
            }
        }

        if (runtimeSettings.DisableLegacyAnimationComponents)
        {
            foreach (Animation legacyAnimation in
                model.GetComponentsInChildren<Animation>(true))
            {
                legacyAnimation.enabled = false;
            }
        }
    }

    static bool TryGetRendererBounds(GameObject root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool found = false;
        bounds = default;
        foreach (Renderer renderer in renderers)
        {
            if (renderer is ParticleSystemRenderer || renderer.bounds.size.sqrMagnitude <= 0f)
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

    public static Animator ConfigurePreview(GameObject instance,
        CharacterDefinition character, RuntimeAnimatorController controller)
    {
        if (instance == null)
        {
            return null;
        }

        PrepareVisualOnlyComponents(instance, null);
        Animator animator = FindHumanoidAnimator(instance);
        if (animator != null)
        {
            ConfigureAnimator(animator, GetCharacterController(controller,
                character), null, playMenuIdle: true);
        }

        return animator;
    }

    public static bool TryCreateReplacement(GameObject defaultCharacter,
        CharacterDefinition character, RuntimeAnimatorController controller,
        out GameObject replacement, out Animator replacementAnimator)
    {
        replacement = null;
        replacementAnimator = null;

        if (defaultCharacter == null || character == null || character.Model == null)
        {
            return false;
        }

        replacement = Object.Instantiate(character.Model, defaultCharacter.transform.parent);
        replacement.name = character.Model.name;
        replacement.transform.localPosition = defaultCharacter.transform.localPosition;
        replacement.transform.localRotation = defaultCharacter.transform.localRotation * Quaternion.Euler(character.RotationOffset);
        replacement.transform.localScale = defaultCharacter.transform.localScale * character.ScaleMultiplier;

        PrepareVisualOnlyComponents(replacement, null);
        replacementAnimator = FindHumanoidAnimator(replacement);

        if (replacementAnimator != null)
        {
            ConfigureAnimator(replacementAnimator, GetCharacterController(controller,
                character), null, playMenuIdle: true);
        }

        return true;
    }

    public static bool TryApplySavedCharacterToPlayer(Transform playerTransform)
    {
        if (playerTransform == null)
        {
            return false;
        }

        CharacterCatalog catalog = Resources.Load<CharacterCatalog>("CharacterCatalog");
        if (catalog == null)
        {
            return false;
        }

        CharacterDefinition saved = CharacterProgress.GetSelected(catalog.Characters);
        if (saved == null || saved.Model == null)
        {
            return false;
        }

        Transform oldModel = playerTransform.Find("Model");
        if (oldModel != null)
        {
            oldModel.gameObject.SetActive(false);
            Object.Destroy(oldModel.gameObject);
        }

        GameObject newModel = Object.Instantiate(saved.Model, playerTransform);
        newModel.name = "Model";
        newModel.transform.localPosition = Vector3.up * saved.GroundOffset;
        newModel.transform.localRotation = Quaternion.Euler(saved.RotationOffset);
        newModel.transform.localScale = Vector3.one * saved.ScaleMultiplier;

        PrepareVisualOnlyComponents(newModel, catalog);
        return true;
    }
}
