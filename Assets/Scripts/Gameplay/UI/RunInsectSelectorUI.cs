using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using YouHaveToLeaf.Gameplay.Leaves;

namespace YouHaveToLeaf.Gameplay.UI
{
    /// <summary>
    /// Builds and manages an in-game MainMenu UI panel allowing the player to choose which insects spawn in a run,
    /// reusing the project's existing pixel-art button style from the MainMenu Canvas.
    /// </summary>
    public sealed class RunInsectSelectorUI : MonoBehaviour
    {
        private static readonly Color GreenButtonColor = new Color(0.424f, 0.992f, 0.149f, 1f);
        private static readonly Color RedButtonColor = new Color(0.992f, 0.271f, 0.149f, 1f);
        private static readonly Color DisabledButtonColor = new Color(0.55f, 0.55f, 0.55f, 0.95f);
        private static readonly Color PanelColor = new Color(0.14f, 0.24f, 0.15f, 0.98f);

        private GameObject modalOverlay;
        private TMP_FontAsset uiFont;
        private Material uiFontMaterial;
        private Sprite buttonSprite;
        private Image.Type buttonImageType = Image.Type.Sliced;
        private float buttonPixelsPerUnit = 1f;
        private ColorBlock buttonColors = ColorBlock.defaultColorBlock;
        private bool built;
        private readonly Dictionary<InsectType, (Image bg, TMP_Text label, string name)> rowViews = new();

        private void Awake()
        {
            BuildIfNeeded();
        }

        public void BuildIfNeeded()
        {
            if (built)
            {
                return;
            }

            Canvas canvas = FindMenuCanvas();
            if (canvas == null)
            {
                return;
            }

            built = true;
            CacheExistingButtonStyle(canvas);

            CreateOpenButton(canvas.transform);
            CreateModalPanel(canvas.transform);
            RefreshRows();
        }

        public void Open()
        {
            BuildIfNeeded();
            if (modalOverlay != null)
            {
                RefreshRows();
                modalOverlay.SetActive(true);
            }
        }

        public void Close()
        {
            if (modalOverlay != null)
            {
                modalOverlay.SetActive(false);
            }
        }

        private Canvas FindMenuCanvas()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].gameObject.scene == gameObject.scene)
                {
                    return canvases[i];
                }
            }

            return canvases.Length > 0 ? canvases[0] : null;
        }

        private void CacheExistingButtonStyle(Canvas canvas)
        {
            Transform templateTransform = canvas.transform.Find("Infos")
                ?? canvas.transform.Find("Play")
                ?? canvas.transform.Find("Exit");

            Button templateBtn = templateTransform != null
                ? templateTransform.GetComponent<Button>()
                : canvas.GetComponentInChildren<Button>(true);

            if (templateBtn != null)
            {
                buttonColors = templateBtn.colors;

                Image templateImg = templateBtn.GetComponent<Image>();
                if (templateImg != null)
                {
                    buttonSprite = templateImg.sprite;
                    buttonImageType = templateImg.type;
                    buttonPixelsPerUnit = templateImg.pixelsPerUnitMultiplier;
                }

                TMP_Text templateText = templateBtn.GetComponentInChildren<TMP_Text>(true);
                if (templateText != null)
                {
                    uiFont = templateText.font;
                    uiFontMaterial = templateText.fontSharedMaterial;
                }
            }

            if (uiFont == null)
            {
                TMP_Text anyText = canvas.GetComponentInChildren<TMP_Text>(true);
                if (anyText != null)
                {
                    uiFont = anyText.font;
                    uiFontMaterial = anyText.fontSharedMaterial;
                }
            }
        }

        private void CreateOpenButton(Transform canvasTransform)
        {
            Button openBtn = CreateStyledButton(canvasTransform, "RunInsectsButton", "Insectes", GreenButtonColor, 20, () =>
            {
                AudioManager.Instance?.PlayMenuValidate();
                Open();
            });

            RectTransform rt = openBtn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(20f, 20f);
            rt.sizeDelta = new Vector2(150f, 52f);
        }

        private void CreateModalPanel(Transform canvasTransform)
        {
            modalOverlay = new GameObject("RunInsectsOverlay", typeof(RectTransform), typeof(Image));
            modalOverlay.transform.SetParent(canvasTransform, false);
            modalOverlay.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

            RectTransform overlayRt = modalOverlay.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            GameObject card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            card.transform.SetParent(modalOverlay.transform, false);
            Image cardImg = card.GetComponent<Image>();
            ApplyButtonSprite(cardImg, PanelColor);

            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(420f, 500f);

            VerticalLayoutGroup layout = card.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(22, 22, 18, 18);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateText(card.transform, "Title", "Insectes de la run", 26, 38f);

            for (int i = 0; i < RunInsectSelection.AllInsects.Length; i++)
            {
                var entry = RunInsectSelection.AllInsects[i];
                Button rowBtn = CreateStyledButton(card.transform, "Toggle_" + entry.Type, entry.Label, GreenButtonColor, 20, () =>
                {
                    AudioManager.Instance?.PlayMenuValidate();
                    bool next = !RunInsectSelection.IsEnabled(entry.Type);
                    RunInsectSelection.SetEnabled(entry.Type, next);
                    RefreshRows();
                });

                rowBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 44f);
                rowViews[entry.Type] = (rowBtn.GetComponent<Image>(), rowBtn.GetComponentInChildren<TMP_Text>(), entry.Label);
            }

            GameObject footer = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            footer.transform.SetParent(card.transform, false);
            footer.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 48f);

            HorizontalLayoutGroup footerLayout = footer.GetComponent<HorizontalLayoutGroup>();
            footerLayout.spacing = 10f;
            footerLayout.childControlWidth = true;
            footerLayout.childControlHeight = true;
            footerLayout.childForceExpandWidth = true;
            footerLayout.childForceExpandHeight = true;

            CreateStyledButton(footer.transform, "AllBtn", "Tout", GreenButtonColor, 18, () =>
            {
                AudioManager.Instance?.PlayMenuValidate();
                RunInsectSelection.SetAll(true);
                RefreshRows();
            });

            CreateStyledButton(footer.transform, "NoneBtn", "Aucun", DisabledButtonColor, 18, () =>
            {
                AudioManager.Instance?.PlayMenuValidate();
                RunInsectSelection.SetAll(false);
                RefreshRows();
            });

            CreateStyledButton(footer.transform, "CloseBtn", "Fermer", RedButtonColor, 18, () =>
            {
                AudioManager.Instance?.PlayMenuValidate();
                Close();
            });

            modalOverlay.SetActive(false);
        }

        private void RefreshRows()
        {
            foreach (var kvp in rowViews)
            {
                bool enabled = RunInsectSelection.IsEnabled(kvp.Key);
                kvp.Value.bg.color = enabled ? GreenButtonColor : DisabledButtonColor;
                kvp.Value.label.text = (enabled ? "[X] " : "[  ] ") + kvp.Value.name;
            }
        }

        private void ApplyButtonSprite(Image img, Color color)
        {
            if (buttonSprite != null)
            {
                img.sprite = buttonSprite;
                img.type = buttonImageType;
                img.pixelsPerUnitMultiplier = buttonPixelsPerUnit;
            }

            img.color = color;
        }

        private TMP_Text CreateText(Transform parent, string name, string text, int fontSize, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, height);

            TMP_Text tmp = go.GetComponent<TMP_Text>();
            if (uiFont != null)
            {
                tmp.font = uiFont;
            }
            if (uiFontMaterial != null)
            {
                tmp.fontSharedMaterial = uiFontMaterial;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        private Button CreateStyledButton(
            Transform parent,
            string name,
            string label,
            Color bgColor,
            int fontSize,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            Image img = go.GetComponent<Image>();
            ApplyButtonSprite(img, bgColor);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.colors = buttonColors;
            btn.onClick.AddListener(onClick);

            TMP_Text tmp = CreateText(go.transform, "Label", label, fontSize, 0f);
            RectTransform labelRt = tmp.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(10f, 4f);
            labelRt.offsetMax = new Vector2(-10f, -4f);

            return btn;
        }
    }
}
