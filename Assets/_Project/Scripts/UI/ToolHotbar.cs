using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // bottom of the HUD: one slot per tool with its key, the tool in hand in gold, and what is left of each supply
    public class ToolHotbar : MonoBehaviour
    {
        [SerializeField] private ToolBelt toolBelt;
        [SerializeField] private float slotSize = 104f;

        private Image[] slots;
        private TextMeshProUGUI[] counts;
        private TextMeshProUGUI[] keys;
        private TextMeshProUGUI detail;

        private void Awake()
        {
            if (toolBelt == null) toolBelt = FindAnyObjectByType<ToolBelt>();
            Build();
        }

        private void OnEnable()
        {
            if (toolBelt != null) toolBelt.Changed += Refresh;
            RefreshKeys();
            Refresh(toolBelt);
        }

        private void OnDisable()
        {
            if (toolBelt != null) toolBelt.Changed -= Refresh;
        }

        // the keys are chosen on the main menu, the HUD shows them each time a level starts
        private void RefreshKeys()
        {
            if (keys == null) return;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].text = KeyBindings.GetToolKey((GardenTool)i);
            }
        }

        private void Build()
        {
            int count = ToolBelt.ToolCount;
            float spacing = 10f;
            float width = count * slotSize + (count - 1) * spacing;

            RectTransform bar = UIFactory.CreateRect("Slots", transform);
            UIFactory.Place(bar, new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(width, slotSize));

            slots = new Image[count];
            counts = new TextMeshProUGUI[count];
            keys = new TextMeshProUGUI[count];
            for (int i = 0; i < count; i++)
            {
                GardenTool tool = (GardenTool)i;
                Image slot = UIFactory.CreatePanel(tool.ToString(), bar, UIFactory.Shade);
                UIFactory.Place(slot.rectTransform, new Vector2(0f, 0.5f), new Vector2(i * (slotSize + spacing), 0f), new Vector2(slotSize, slotSize));
                slot.rectTransform.pivot = new Vector2(0f, 0.5f);
                slots[i] = slot;

                TextMeshProUGUI key = UIFactory.CreateText("Key", slot.transform, (i + 1).ToString(), 22f, TextAlignmentOptions.TopLeft);
                UIFactory.Stretch(key.rectTransform);
                key.rectTransform.offsetMin = new Vector2(8f, 0f);
                key.rectTransform.offsetMax = new Vector2(0f, -4f);
                key.color = new Color(1f, 1f, 1f, 0.6f);
                key.enableAutoSizing = true;
                key.fontSizeMax = 22f;
                key.fontSizeMin = 12f;
                keys[i] = key;

                TextMeshProUGUI name = UIFactory.CreateText("Name", slot.transform, ToolBelt.GetShortName(tool), 22f, TextAlignmentOptions.Center);
                UIFactory.Stretch(name.rectTransform);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.enableAutoSizing = true;
                name.fontSizeMin = 14f;
                name.fontSizeMax = 22f;
                name.rectTransform.offsetMin = new Vector2(4f, 0f);
                name.rectTransform.offsetMax = new Vector2(-4f, 0f);

                counts[i] = UIFactory.CreateText("Count", slot.transform, "", 20f, TextAlignmentOptions.BottomRight);
                UIFactory.Stretch(counts[i].rectTransform);
                counts[i].rectTransform.offsetMin = new Vector2(0f, 6f);
                counts[i].rectTransform.offsetMax = new Vector2(-8f, 0f);
                counts[i].color = UIFactory.Gold;
            }

            Image label = UIFactory.CreatePanel("DetailPanel", transform, UIFactory.Shade);
            label.raycastTarget = false;
            UIFactory.Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 24f + slotSize + 8f), new Vector2(520f, 40f));
            detail = UIFactory.CreateText("Detail", label.transform, "", 24f, TextAlignmentOptions.Center);
            UIFactory.Stretch(detail.rectTransform);
            detail.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void Refresh(ToolBelt belt)
        {
            if (belt == null || slots == null) return;

            for (int i = 0; i < slots.Length; i++)
            {
                GardenTool tool = (GardenTool)i;
                bool selected = tool == belt.CurrentTool;
                int supply = belt.GetSupply(tool);

                slots[i].color = selected ? new Color(0.25f, 0.52f, 0.28f, 0.95f) : UIFactory.Shade;
                Outline outline = slots[i].GetComponent<Outline>();
                if (selected && outline == null)
                {
                    outline = slots[i].gameObject.AddComponent<Outline>();
                    outline.effectColor = UIFactory.Gold;
                    outline.effectDistance = new Vector2(3f, -3f);
                }
                if (outline != null) outline.enabled = selected;

                counts[i].text = supply >= 0 ? "x" + supply : "";
                counts[i].color = supply == 0 ? new Color(1f, 0.45f, 0.4f) : UIFactory.Gold;
            }

            detail.text = belt.GetLabel();
        }
    }
}
