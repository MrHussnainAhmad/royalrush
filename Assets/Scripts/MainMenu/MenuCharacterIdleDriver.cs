using UnityEngine;

/// <summary>
/// Starts the menu/shop character in idle when it is bound or re-enabled.
/// </summary>
[DisallowMultipleComponent]
public sealed class MenuCharacterIdleDriver : MonoBehaviour
{
    Animator animator;
    bool playRequested;

    public void Bind(Animator target)
    {
        animator = target;
        playRequested = false;
        ForceIdle();
    }

    public void NotifyPlayRequested()
    {
        playRequested = true;
    }

    void OnEnable()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        ForceIdle();
    }

    void ForceIdle()
    {
        if (playRequested)
        {
            return;
        }

        CharacterVisualLoader.PlayMenuIdle(animator);
    }
}
