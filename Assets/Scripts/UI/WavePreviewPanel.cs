using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static EncyclopediaUI;

// the next wave's insects while the wave bar is hovered (Tommy, 2026-11-30, GD - Wave Preview and Plant Stats Prompt): a
// panel in the tooltips' flower frame (TooltipFrameLook) left of the wave bar's own tooltip, its top level with it: the
// wave's name, then one row per insect in the order they first come (its picture, how many, its name), an elite marked
// Elite in gold, one the save has never met marked NEW. counted by ProceduralLevel.PreviewWave, nothing spawned. during
// the last wave it only says Final wave
public class WavePreviewPanel : MonoBehaviour
{
    private static WavePreviewPanel instance;

    private RectTransform root, panel, rows;
    private TextMeshProUGUI title;
    private int shownWave = int.MinValue, shownSeen = -1;

    private const float IconSize = 32f;

    public static void Show(int wave, bool finalWave)
    {
        if (instance == null) Build();
        instance.gameObject.SetActive(true);
        instance.Fill(wave, finalWave);
        instance.Place();
    }

    public static void Hide()
    {
        if (instance != null) instance.gameObject.SetActive(false);
    }

    private static void Build()
    {
        RectTransform root = EndScreenKit.NewCanvas("Wave Preview", 60, out RectTransform screen);
        root.GetComponent<GraphicRaycaster>().enabled = false;
        instance = root.gameObject.AddComponent<WavePreviewPanel>();
        instance.root = root;

        RectTransform panel = Column(root, 8f, new RectOffset(24, 24, 22, 22));
        panel.name = "Panel";
        Image back = panel.gameObject.AddComponent<Image>();
        back.raycastTarget = false;
        TooltipFrameLook.Apply(back, PlantData.ElementPanelColor(ElementalType.Physical));
        ContentSizeFitter fit = panel.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        panel.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(1f, 1f);
        instance.panel = panel;
        instance.title = Text(panel, "", 20f, EndScreenKit.Gold, EndScreenKit.Ink, 2f);
        instance.rows = Column(panel, 6f);
        instance.rows.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
    }

    private void Fill(int wave, bool finalWave)
    {
        SaveData save = SaveManager.instance != null ? SaveManager.instance.saveData : null;
        int seen = save != null && save.seenInsects != null ? save.seenInsects.Count : 0;
        int key = finalWave ? -1 : wave;
        if (key == shownWave && seen == shownSeen) return;
        shownWave = key;
        shownSeen = seen;

        for (int i = rows.childCount - 1; i >= 0; i--) Destroy(rows.GetChild(i).gameObject);
        if (finalWave)
        {
            SetText(title, "Final wave");
            return;
        }
        SetText(title, $"Wave {wave}");
        ProceduralLevel level = ProceduralLevel.Instance;
        List<ProceduralLevel.WavePreviewEntry> list = level != null ? level.PreviewWave(wave) : new List<ProceduralLevel.WavePreviewEntry>();
        if (list.Count == 0)
        {
            Text(rows, "No insects", 20f, Cream, EndScreenKit.Ink, 2f);
            return;
        }
        foreach (ProceduralLevel.WavePreviewEntry e in list)
        {
            RectTransform row = Row(rows, 8f, TextAnchor.MiddleLeft);
            Icon(row, "Insect", e.data.sprite, IconSize, IconSize);
            Text(row, "x" + e.count, 20f, Cream, EndScreenKit.Ink, 2f);
            string name = string.IsNullOrEmpty(e.data.displayName) ? e.data.name : e.data.displayName;
            Text(row, name, 20f, Cream, EndScreenKit.Ink, 2f);
            if (e.elite) Text(row, "Elite", 20f, EndScreenKit.Gold, EndScreenKit.Ink, 2f);
            if (SaveManager.instance != null && !SaveManager.instance.HasSeenInsect(e.data)) NewBadge(row, false);
        }
    }

    // left of the wave bar's tooltip, top to top, kept on the screen
    private void Place()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        RectTransform tip = PlantUpgradeUI.instance != null ? PlantUpgradeUI.instance.TooltipRect : null;
        Vector2 screenPoint = new Vector2(Screen.width * 0.7f, Screen.height * 0.6f);
        if (tip != null && tip.gameObject.activeInHierarchy)
        {
            Vector3[] corners = new Vector3[4];
            tip.GetWorldCorners(corners);
            Canvas canvas = tip.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            screenPoint = RectTransformUtility.WorldToScreenPoint(cam, corners[1]);
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screenPoint, null, out Vector2 local)) return;
        Vector2 size = panel.rect.size;
        Rect area = root.rect;
        // 8 units of space from the tooltip; never off the left or the bottom of the screen
        float x = Mathf.Max(local.x - 8f, area.xMin + size.x);
        float y = Mathf.Max(local.y, area.yMin + size.y);
        panel.anchoredPosition = new Vector2(Mathf.Round(x), Mathf.Round(y));
    }
}
