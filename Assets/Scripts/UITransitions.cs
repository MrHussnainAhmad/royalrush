using UnityEngine;

public static class UITransitions
{
    public static void ShowPanel(GameObject panel, float startScale = 0.95f,
        float duration = 0.25f)
    {
        if (panel == null)
        {
            return;
        }

        PanelTransition transition = panel.GetComponent<PanelTransition>();
        if (transition == null)
        {
            transition = panel.AddComponent<PanelTransition>();
        }

        transition.Show(startScale, duration);
    }

    public static void HidePanel(GameObject panel, float duration = 0.2f)
    {
        if (panel == null || !panel.activeSelf)
        {
            return;
        }

        PanelTransition transition = panel.GetComponent<PanelTransition>();
        if (transition == null)
        {
            transition = panel.AddComponent<PanelTransition>();
        }

        transition.Hide(duration);
    }

    public static void ShowPanelFadeOnly(GameObject panel, float duration = 0.25f)
    {
        if (panel == null)
        {
            return;
        }

        PanelTransition transition = panel.GetComponent<PanelTransition>();
        if (transition == null)
        {
            transition = panel.AddComponent<PanelTransition>();
        }

        transition.ShowFadeOnly(duration);
    }

    public static void HidePanelFadeOnly(GameObject panel, float duration = 0.2f)
    {
        if (panel == null || !panel.activeSelf)
        {
            return;
        }

        PanelTransition transition = panel.GetComponent<PanelTransition>();
        if (transition == null)
        {
            transition = panel.AddComponent<PanelTransition>();
        }

        transition.HideFadeOnly(duration);
    }
}
