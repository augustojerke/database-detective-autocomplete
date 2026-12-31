using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DatabaseDetective.Autocomplete
{
    /// <summary>The list shown under the word being typed.</summary>
    internal sealed class SuggestionPopup
    {
        private static readonly Color Border = new Color32(60, 60, 60, 255);
        private static readonly Color Background = new Color32(250, 250, 250, 255);
        private static readonly Color Highlight = new Color32(190, 215, 255, 255);
        private static readonly Color TableColor = new Color32(200, 110, 0, 255);
        private static readonly Color ColumnColor = new Color32(205, 50, 40, 255);
        private static readonly Color DetailColor = new Color32(110, 110, 110, 255);

        private sealed class Row
        {
            public GameObject Object;
            public Image Image;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Detail;
        }

        private readonly TMP_InputField input;
        private readonly Canvas rootCanvas;
        private readonly GameObject root;
        private readonly RectTransform rect;
        private readonly Canvas canvas;
        private readonly List<Row> rows = new List<Row>();
        private readonly float fontSize;
        private readonly float rowHeight;
        private readonly float padding;
        private readonly float border;

        private List<Suggestion> items = new List<Suggestion>();
        private int selected;
        private int first;

        public bool IsOpen => root != null && root.activeSelf;
        public Suggestion Selected => selected >= 0 && selected < items.Count ? items[selected] : null;

        public SuggestionPopup(TMP_InputField field, Action<Suggestion> accept)
        {
            input = field;
            rootCanvas = field.textComponent.canvas.rootCanvas;
            fontSize = field.textComponent.fontSize * 0.9f;
            rowHeight = fontSize * 1.35f;
            padding = fontSize * 0.4f;
            border = Mathf.Max(1f, fontSize * 0.06f);

            // Being a child of the input field keeps it focused when the list is clicked.
            root = NewObject("Autocomplete", field.transform);
            rect = (RectTransform)root.transform;
            root.AddComponent<LayoutElement>().ignoreLayout = true;
            canvas = root.AddComponent<Canvas>();
            root.AddComponent<GraphicRaycaster>();
            root.AddComponent<Image>().color = Border;
            PopupPointer blocker = root.AddComponent<PopupPointer>();
            blocker.Scrolled = delta => Move(delta > 0 ? -1 : 1, false);

            for (int i = 0; i < Plugin.MaxRows.Value; i++)
            {
                int index = i;
                var row = new Row { Object = NewObject("Row", rect) };
                row.Image = row.Object.AddComponent<Image>();
                row.Name = NewLabel(row.Object.transform, TextAlignmentOptions.MidlineLeft);
                row.Detail = NewLabel(row.Object.transform, TextAlignmentOptions.MidlineRight);
                row.Detail.color = DetailColor;
                PopupPointer pointer = row.Object.AddComponent<PopupPointer>();
                pointer.Pressed = () =>
                {
                    if (first + index < items.Count) accept(items[first + index]);
                };
                pointer.Moved = () => Select(first + index);
                pointer.Scrolled = blocker.Scrolled;
                rows.Add(row);
            }
            root.SetActive(false);
        }

        public void Show(List<Suggestion> suggestions, int characterIndex)
        {
            items = suggestions;
            selected = 0;
            first = 0;
            root.SetActive(true);
            // Unity ignores these while the object is inactive.
            canvas.overrideSorting = true;
            canvas.sortingLayerID = rootCanvas.sortingLayerID;
            canvas.sortingOrder = Mathf.Min(rootCanvas.sortingOrder + 1000, short.MaxValue);
            canvas.additionalShaderChannels = rootCanvas.additionalShaderChannels |
                AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal |
                AdditionalCanvasShaderChannels.Tangent;
            Resize();
            Draw();
            Place(characterIndex);
        }

        public void Hide()
        {
            if (root != null) root.SetActive(false);
        }

        public void Move(int amount, bool wrap = true)
        {
            int next = selected + amount;
            Select(wrap ? (next + items.Count) % items.Count : Mathf.Clamp(next, 0, items.Count - 1));
        }

        private void Select(int index)
        {
            if (index < 0 || index >= items.Count || index == selected) return;
            selected = index;
            if (selected < first) first = selected;
            else if (selected >= first + rows.Count) first = selected - rows.Count + 1;
            Draw();
        }

        private void Draw()
        {
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                bool used = first + i < items.Count;
                row.Object.SetActive(used);
                if (!used) continue;
                Suggestion item = items[first + i];
                row.Name.text = item.Text;
                row.Name.color = item.Kind == SuggestionKind.Table ? TableColor : ColumnColor;
                row.Detail.text = item.Detail;
                row.Image.color = first + i == selected ? Highlight : Background;
            }
        }

        private void Resize()
        {
            float width = fontSize * 10f;
            foreach (Suggestion item in items)
            {
                float name = rows[0].Name.GetPreferredValues(item.Text).x;
                float detail = rows[0].Detail.GetPreferredValues(item.Detail).x;
                width = Mathf.Max(width, name + detail + fontSize * 1.5f + padding * 2f);
            }
            int visible = Mathf.Min(items.Count, rows.Count);
            rect.sizeDelta = new Vector2(width + border * 2f, visible * rowHeight + border * 2f);

            for (int i = 0; i < rows.Count; i++)
            {
                var row = (RectTransform)rows[i].Object.transform;
                row.anchorMin = new Vector2(0f, 1f);
                row.anchorMax = new Vector2(1f, 1f);
                row.pivot = new Vector2(0.5f, 1f);
                row.offsetMin = new Vector2(border, -border - (i + 1) * rowHeight);
                row.offsetMax = new Vector2(-border, -border - i * rowHeight);
            }
        }

        private void Place(int characterIndex)
        {
            TMP_Text text = input.textComponent;
            text.ForceMeshUpdate();
            TMP_TextInfo info = text.textInfo;
            float x = 0f, top = 0f, bottom = 0f;
            if (info.characterCount > 0)
            {
                TMP_CharacterInfo character =
                    info.characterInfo[Mathf.Clamp(characterIndex, 0, info.characterCount - 1)];
                x = character.origin;
                top = character.ascender;
                bottom = character.descender;
            }

            var area = (RectTransform)rootCanvas.transform;
            Rect limits = area.rect;
            Vector3 below = text.transform.TransformPoint(new Vector3(x, bottom, 0f));
            Vector3 above = text.transform.TransformPoint(new Vector3(x, top, 0f));

            // Popup size measured in canvas units, because game windows can be scaled.
            Vector3 size = area.InverseTransformVector(rect.TransformVector(rect.rect.size));
            Vector3 position = area.InverseTransformPoint(below);
            bool flip = position.y - Mathf.Abs(size.y) < limits.yMin;
            if (flip) position = area.InverseTransformPoint(above);
            position.x = Mathf.Max(limits.xMin, Mathf.Min(position.x, limits.xMax - Mathf.Abs(size.x)));

            rect.pivot = new Vector2(0f, flip ? 0f : 1f);
            rect.position = area.TransformPoint(position);
        }

        private GameObject NewObject(string name, Transform parent)
        {
            var created = new GameObject(name, typeof(RectTransform)) { layer = input.gameObject.layer };
            created.transform.SetParent(parent, false);
            return created;
        }

        private TextMeshProUGUI NewLabel(Transform parent, TextAlignmentOptions alignment)
        {
            var label = NewObject("Text", parent).AddComponent<TextMeshProUGUI>();
            label.font = input.textComponent.font;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.richText = false;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform area = label.rectTransform;
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(padding, 0f);
            area.offsetMax = new Vector2(-padding, 0f);
            return label;
        }
    }

    /// <summary>Mouse support. Handling the drag here stops it from selecting text in the editor.</summary>
    internal sealed class PopupPointer : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler,
        IPointerMoveHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public Action Pressed;
        public Action Moved;
        public Action<float> Scrolled;

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) Pressed?.Invoke();
        }

        public void OnPointerMove(PointerEventData data) => Moved?.Invoke();
        public void OnScroll(PointerEventData data) => Scrolled?.Invoke(data.scrollDelta.y);
        public void OnPointerUp(PointerEventData data) { }
        public void OnPointerClick(PointerEventData data) { }
        public void OnBeginDrag(PointerEventData data) { }
        public void OnDrag(PointerEventData data) { }
        public void OnEndDrag(PointerEventData data) { }
    }
}
