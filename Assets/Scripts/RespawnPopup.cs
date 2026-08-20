using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

public sealed class RespawnPopup : MonoBehaviour
{
    const int CurrentLayoutVersion = 4;

    [SerializeField] GameObject popupRoot;
    [SerializeField] MagicRuneModelPreview runePreview;
    [SerializeField] TMP_Text requiredRuneText;
    [SerializeField] TMP_Text availableRuneText;
    [SerializeField] Button respawnButton;
    [SerializeField] Button giveUpButton;
    [SerializeField, Min(0.05f)] float showDuration = 0.25f;
    [SerializeField] int layoutVersion;

    UnityAction respawnAction;
    UnityAction giveUpAction;

    public bool IsVisible => popupRoot != null && popupRoot.activeSelf;
    public bool HasCurrentLayout => layoutVersion == CurrentLayoutVersion &&
        runePreview != null;

    public void Initialize(UnityAction onRespawn, UnityAction onGiveUp)
    {
        Dispose();
        respawnAction = onRespawn;
        giveUpAction = onGiveUp;

        if (respawnButton != null && respawnAction != null)
        {
            respawnButton.onClick.AddListener(respawnAction);
        }

        if (giveUpButton != null && giveUpAction != null)
        {
            giveUpButton.onClick.AddListener(giveUpAction);
        }
    }

    public void Show(int requiredRunes, int availableRunes)
    {
        if (requiredRuneText != null)
        {
            if (requiredRunes == 0)
                requiredRuneText.text = "FREE RESPAWN!";
            else
                requiredRuneText.text = requiredRunes == 1
                    ? "RESPAWN COST: 1 MAGIC RUNE"
                    : $"RESPAWN COST: {requiredRunes:N0} MAGIC RUNES";
        }

        if (availableRuneText != null)
        {
            availableRuneText.text = $"AVAILABLE: {availableRunes:N0}";
        }

        if (respawnButton != null)
        {
            respawnButton.interactable = availableRunes >= requiredRunes;
        }

        UITransitions.ShowPanel(popupRoot, 0.92f, showDuration);
        if (runePreview != null)
        {
            runePreview.Prepare();
        }
    }

    public void HideImmediate()
    {
        if (popupRoot == null)
        {
            return;
        }

        PanelTransition transition = popupRoot.GetComponent<PanelTransition>();
        if (transition != null)
        {
            transition.HideImmediate();
            return;
        }

        CanvasGroup canvasGroup = popupRoot.GetComponent<CanvasGroup>();
        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        popupRoot.SetActive(false);
    }

    public void Dispose()
    {
        if (respawnButton != null && respawnAction != null)
        {
            respawnButton.onClick.RemoveListener(respawnAction);
        }

        if (giveUpButton != null && giveUpAction != null)
        {
            giveUpButton.onClick.RemoveListener(giveUpAction);
        }

        respawnAction = null;
        giveUpAction = null;
    }
}
