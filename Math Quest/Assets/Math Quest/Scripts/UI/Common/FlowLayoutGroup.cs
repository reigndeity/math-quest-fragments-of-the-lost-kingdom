using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MathQuest.UI.Common
{
    /// <summary>
    /// Lays its children out left to right like words in a sentence, starting a new line when the next one does not
    /// fit.
    /// </summary>
    [AddComponentMenu("Layout/Flow Layout")]
    [RequireComponent(typeof(RectTransform))]
    public sealed class FlowLayoutGroup : UIBehaviour, ILayoutGroup, ILayoutElement
    {
        [SerializeField] private RectOffset padding = new();
        [SerializeField] private Vector2 spacing = new(16f, 16f);

        private readonly List<RectTransform> children = new();
        private DrivenRectTransformTracker tracker;
        private float preferredHeightValue;
        private float preferredWidthValue;

        public Vector2 Spacing
        {
            get => spacing;
            set { spacing = value; SetDirty(); }
        }

        private RectTransform Rect => (RectTransform)transform;

        public float minWidth => 0f;
        public float preferredWidth => preferredWidthValue;
        public float flexibleWidth => -1f;
        public float minHeight => preferredHeightValue;
        public float preferredHeight => preferredHeightValue;
        public float flexibleHeight => -1f;
        public int layoutPriority => 1; // above the switched-off layout group and any Image on this object

        public void CalculateLayoutInputHorizontal()
        {
            CollectChildren();
            float widest = 0f;
            foreach (RectTransform child in children)
            {
                widest = Mathf.Max(widest, ChildSize(child).x);
            }

            preferredWidthValue = widest + padding.horizontal;
        }

        public void CalculateLayoutInputVertical()
        {
            preferredHeightValue = Arrange(false) + padding.vertical;
        }

        public void SetLayoutHorizontal()
        {
            tracker.Clear();
            CollectChildren();
            Arrange(true);
        }

        public void SetLayoutVertical() => Arrange(true);

        protected override void OnEnable()
        {
            base.OnEnable();
            SetDirty();
        }

        protected override void OnDisable()
        {
            tracker.Clear();
            LayoutRebuilder.MarkLayoutForRebuild(Rect);
            base.OnDisable();
        }

        protected override void OnRectTransformDimensionsChange() => SetDirty();

        private void OnTransformChildrenChanged() => SetDirty();

#if UNITY_EDITOR
        protected override void OnValidate() => SetDirty();
#endif

        private void SetDirty()
        {
            if (IsActive())
            {
                LayoutRebuilder.MarkLayoutForRebuild(Rect);
            }
        }

        private void CollectChildren()
        {
            children.Clear();
            foreach (Transform t in transform)
            {
                if (t is not RectTransform child || !child.gameObject.activeInHierarchy)
                {
                    continue;
                }

                if (child.TryGetComponent(out ILayoutIgnorer ignorer) && ignorer.ignoreLayout)
                {
                    continue;
                }

                children.Add(child);
            }
        }

        private float Arrange(bool place)
        {
            float available = Rect.rect.width - padding.horizontal;
            var line = new List<RectTransform>();
            float lineWidth = 0f, lineHeight = 0f, y = padding.top;

            for (int i = 0; i <= children.Count; i++)
            {
                bool end = i == children.Count;
                Vector2 size = end ? Vector2.zero : ChildSize(children[i]);
                float added = line.Count == 0 ? size.x : lineWidth + spacing.x + size.x;

                if (end || (line.Count > 0 && added > available))
                {
                    if (place)
                    {
                        PlaceLine(line, lineWidth, lineHeight, y, available);
                    }

                    if (line.Count > 0)
                    {
                        y += lineHeight + spacing.y;
                    }

                    line.Clear();
                    lineWidth = 0f;
                    lineHeight = 0f;
                    if (end)
                    {
                        break;
                    }

                    added = size.x;
                }

                line.Add(children[i]);
                lineWidth = added;
                lineHeight = Mathf.Max(lineHeight, size.y);
            }

            return Mathf.Max(0f, y - spacing.y - padding.top);
        }

        private void PlaceLine(List<RectTransform> line, float lineWidth, float lineHeight, float y, float available)
        {
            float x = padding.left + Mathf.Max(0f, available - lineWidth) * 0.5f;
            foreach (RectTransform child in line)
            {
                Vector2 size = ChildSize(child);
                tracker.Add(this, child, DrivenTransformProperties.Anchors | DrivenTransformProperties.AnchoredPosition
                                         | DrivenTransformProperties.SizeDelta);

                child.anchorMin = child.anchorMax = new Vector2(0f, 1f);
                child.sizeDelta = size;
                float top = y + (lineHeight - size.y) * 0.5f;
                child.anchoredPosition = new Vector2(x + size.x * child.pivot.x, -top - size.y * (1f - child.pivot.y));
                x += size.x + spacing.x;
            }
        }

        private static Vector2 ChildSize(RectTransform child)
        {
            float width = LayoutUtility.GetPreferredWidth(child);
            float height = LayoutUtility.GetPreferredHeight(child);
            return new Vector2(width > 0f ? width : child.rect.width, height > 0f ? height : child.rect.height);
        }
    }
}
