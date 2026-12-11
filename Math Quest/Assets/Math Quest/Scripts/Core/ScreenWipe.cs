using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Core
{
    /// <summary>The looks a <see cref="ScreenWipe"/> can have.</summary>
    public enum WipeStyle
    {
        /// <summary>Pixel squares pop in at random.</summary>
        PixelScatter = 0,
        /// <summary>Pixel squares sweep in diagonally from the top left.</summary>
        PixelWave = 1,
        /// <summary>Pixel squares wind inward in a spiral.</summary>
        PixelSpiral = 2,
        /// <summary>Pixel squares spread out in a circle from the middle.</summary>
        PixelRipple = 3,
        /// <summary>Pixel squares spread out in a diamond from the middle.</summary>
        PixelDiamond = 4,
        /// <summary>Pixel squares fill row by row, back and forth.</summary>
        PixelSnake = 5,
        /// <summary>Half of the squares pop in like a checkerboard, then the other half.</summary>
        PixelChecker = 6,
        /// <summary>Pixel squares drop down column by column.</summary>
        PixelRain = 7,
        /// <summary>Horizontal bars slide in from alternating sides.</summary>
        Shutters = 8,
        /// <summary>Vertical bars grow from alternating ends, like window blinds.</summary>
        Blinds = 9,
        /// <summary>Two halves close from the top and the bottom.</summary>
        Curtain = 10
    }

    /// <summary>
    /// A loading transition made of pieces (pixel squares or bars) that appear in some order until they cover the
    /// whole screen, then disappear in the same order. The pieces are built when a style is played, so the same
    /// component can show any of the <see cref="WipeStyle"/> looks.
    ///
    ///   StartCoroutine(wipe.Play(WipeStyle.PixelWave, () => SwapScreens()));
    ///
    /// Everything runs on real time, so it also works while the game is paused.
    /// </summary>
    public sealed class ScreenWipe : MonoBehaviour
    {
        private sealed class Cell
        {
            public RectTransform rect;
            public Image image;
            public float delay;  // 0 to 1: when, within the whole wipe, this piece starts
            public float tone;   // 0 to 1: how far toward the accent color this piece is
            public int kind;     // 0 grows in both directions, 1 grows sideways, 2 grows up or down
        }

        [Header("Pieces")]
        [Tooltip("An empty RectTransform that stretches over the whole screen. The pieces are created inside it.")]
        [SerializeField] private RectTransform cellRoot;
        [Tooltip("A transparent full-screen Image that catches taps while a wipe runs. Leave it switched off.")]
        [SerializeField] private Graphic blocker;

        [Header("Look")]
        [SerializeField] private Color color = new Color(0.06f, 0.05f, 0.1f, 1f);
        [Tooltip("Some pieces lean toward this color, so the squares are not one flat block.")]
        [SerializeField] private Color accent = new Color(0.17f, 0.14f, 0.26f, 1f);
        [SerializeField, Range(0f, 1f)] private float colorVariation = 0.7f;
        [Tooltip("How many pixel squares fit across the screen. The rows follow from the screen's shape.")]
        [SerializeField, Min(4)] private int pixelColumns = 12;

        [Header("Timing (seconds, at speed 1)")]
        [SerializeField, Min(0.05f)] private float coverDuration = 0.7f;
        [Tooltip("How long the screen stays covered after the change, so the new screen is ready before it is shown.")]
        [SerializeField, Min(0f)] private float holdDuration = 0.3f;
        [SerializeField, Min(0.05f)] private float revealDuration = 0.7f;
        [Tooltip("Higher is faster. 1 is the times above.")]
        [SerializeField, Min(0.1f)] private float speed = 1f;

        private readonly List<Cell> cells = new List<Cell>();
        private float cellSpan = 0.35f; // the share of the wipe one piece takes to grow

        /// <summary>True from the first piece appearing until the last one has gone.</summary>
        public bool IsRunning { get; private set; }

        private void Awake()
        {
            EnsureParts();
        }

        // The parts are wired in the scene (the showcase does this), or built here when the component is simply
        // added to a canvas (the game's ScreenTransition does this).
        private void EnsureParts()
        {
            if (cellRoot == null)
            {
                GameObject cells = new GameObject("Cells", typeof(RectTransform));
                cellRoot = (RectTransform)cells.transform;
                cellRoot.SetParent(transform, false);
                StretchToParent(cellRoot);
            }

            if (blocker == null)
            {
                GameObject block = new GameObject("Blocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                RectTransform rect = (RectTransform)block.transform;
                rect.SetParent(transform, false);
                StretchToParent(rect);

                Image image = block.GetComponent<Image>();
                image.color = new Color(0f, 0f, 0f, 0f); // invisible, but it still catches taps
                blocker = image;
                block.SetActive(false);
            }
        }

        private static void StretchToParent(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public float Speed
        {
            get => speed;
            set => speed = Mathf.Max(0.1f, value);
        }

        /// <summary>Changes the color of the pieces (the accent is the shade some of them lean toward).</summary>
        public void SetPalette(Color baseColor, Color accentColor)
        {
            color = baseColor;
            accent = accentColor;
            foreach (Cell cell in cells)
            {
                cell.image.color = ToneColor(cell.tone);
            }
        }

        /// <summary>Covers the screen, calls the action while covered, then uncovers.</summary>
        public IEnumerator Play(WipeStyle style, Action whileCovered)
        {
            return Play(style, () => Wrap(whileCovered));
        }

        /// <summary>Covers the screen, runs the coroutine (and waits for it) while covered, then uncovers.</summary>
        public IEnumerator Play(WipeStyle style, Func<IEnumerator> whileCovered)
        {
            return PlayRoutine(style, whileCovered);
        }

        private static IEnumerator Wrap(Action action)
        {
            action?.Invoke();
            yield break;
        }

        private IEnumerator PlayRoutine(WipeStyle style, Func<IEnumerator> whileCovered)
        {
            if (IsRunning)
            {
                yield break;
            }

            IsRunning = true;
            Build(style);
            if (blocker != null)
            {
                blocker.gameObject.SetActive(true);
            }

            yield return Run(false, coverDuration / speed);

            IEnumerator work = whileCovered?.Invoke();
            if (work != null)
            {
                yield return StartCoroutine(work);
            }

            // A couple of frames for the new screen to start, then a moment of being covered.
            yield return null;
            yield return null;
            if (holdDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDuration / speed);
            }

            yield return Run(true, revealDuration / speed);

            Clear();
            if (blocker != null)
            {
                blocker.gameObject.SetActive(false);
            }

            IsRunning = false;
        }

        private IEnumerator Run(bool reveal, float duration)
        {
            Apply(0f, reveal);
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                Apply(time / duration, reveal);
                yield return null;
            }

            Apply(1f, reveal);
        }

        // progress 0 to 1 across the whole wipe. Covering: each piece grows once its turn comes. Revealing: each piece
        // shrinks away in the same order it appeared.
        private void Apply(float progress, bool reveal)
        {
            foreach (Cell cell in cells)
            {
                float local = Mathf.Clamp01((progress - cell.delay * (1f - cellSpan)) / cellSpan);
                float amount = reveal ? 1f - local : local;
                amount = amount * amount * (3f - 2f * amount);

                bool visible = amount > 0.001f;
                cell.image.enabled = visible;
                if (!visible)
                {
                    continue;
                }

                cell.rect.localScale = cell.kind == 1 ? new Vector3(amount, 1f, 1f)
                                     : cell.kind == 2 ? new Vector3(1f, amount, 1f)
                                     : new Vector3(amount, amount, 1f);
            }
        }

        // ---------------------------------------------------------------- building the pieces

        private void Clear()
        {
            foreach (Cell cell in cells)
            {
                if (cell.rect != null)
                {
                    Destroy(cell.rect.gameObject);
                }
            }

            cells.Clear();
        }

        private void Build(WipeStyle style)
        {
            Clear();

            // The pieces are laid out in the canvas's own units, so the size must come from the canvas (not pixels).
            Canvas.ForceUpdateCanvases();
            Vector2 screen = cellRoot.rect.size;
            if (screen.sqrMagnitude < 1f)
            {
                screen = ((RectTransform)cellRoot.root).rect.size;
            }

            if (screen.sqrMagnitude < 1f)
            {
                screen = new Vector2(Screen.width, Screen.height);
            }

            switch (style)
            {
                case WipeStyle.Shutters:
                    BuildBars(screen, rows: 10, columns: 1, kind: 1);
                    cellSpan = 0.45f;
                    return;
                case WipeStyle.Blinds:
                    BuildBars(screen, rows: 1, columns: 8, kind: 2);
                    cellSpan = 0.45f;
                    return;
                case WipeStyle.Curtain:
                    BuildBars(screen, rows: 2, columns: 1, kind: 2);
                    cellSpan = 1f;
                    return;
            }

            // Pixel styles: a grid of squares.
            int cols = pixelColumns;
            float size = screen.x / cols;
            int rows = Mathf.CeilToInt(screen.y / size);

            float[,] delays = PixelDelays(style, cols, rows);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector2 center = new Vector2((c + 0.5f) * size, -(r + 0.5f) * size);
                    AddCell(center, new Vector2(size + 2f, size + 2f), new Vector2(0.5f, 0.5f), 0, delays[c, r]);
                }
            }

            cellSpan = style == WipeStyle.PixelScatter ? 0.3f
                     : style == WipeStyle.PixelChecker ? 0.5f
                     : 0.35f;
        }

        // Bars: rows x columns pieces that each fill their share of the screen. They grow from alternating sides.
        private void BuildBars(Vector2 screen, int rows, int columns, int kind)
        {
            float w = screen.x / columns;
            float h = screen.y / rows;
            int count = rows * columns;
            int index = 0;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    bool flip = index % 2 == 1;
                    float delay = rows == 2 && columns == 1 ? 0f : index / Mathf.Max(1f, count - 1f);

                    // The piece's pivot is the edge it grows from.
                    Vector2 pivot;
                    if (kind == 1)
                    {
                        pivot = new Vector2(flip ? 1f : 0f, 0.5f);                  // sideways: from the left or the right
                    }
                    else
                    {
                        pivot = new Vector2(0.5f, (rows == 2 ? r == 0 : !flip) ? 1f : 0f); // up/down: from the top or the bottom
                    }

                    Vector2 size = new Vector2(w + 2f, h + 2f);
                    Vector2 center = new Vector2((c + 0.5f) * w, -(r + 0.5f) * h);
                    AddCell(center, size, pivot, kind, delay);
                    index++;
                }
            }
        }

        private void AddCell(Vector2 center, Vector2 size, Vector2 pivot, int kind, float delay)
        {
            GameObject go = new GameObject("Piece", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(cellRoot, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = pivot;
            rect.sizeDelta = size;

            // anchoredPosition places the pivot, so shift from the piece's center to its pivot.
            rect.anchoredPosition = center + new Vector2((pivot.x - 0.5f) * size.x, (pivot.y - 0.5f) * size.y);

            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;

            Cell cell = new Cell
            {
                rect = rect,
                image = image,
                delay = delay,
                tone = UnityEngine.Random.value * colorVariation,
                kind = kind
            };

            image.color = ToneColor(cell.tone);
            image.enabled = false;
            cells.Add(cell);
        }

        private Color ToneColor(float tone)
        {
            return Color.Lerp(color, accent, tone);
        }

        // When, from 0 to 1, each square of the grid starts to grow.
        private static float[,] PixelDelays(WipeStyle style, int cols, int rows)
        {
            float[,] result = new float[cols, rows];
            Vector2 middle = new Vector2((cols - 1) * 0.5f, (rows - 1) * 0.5f);
            float[] columnOffset = new float[cols];
            for (int c = 0; c < cols; c++)
            {
                columnOffset[c] = UnityEngine.Random.value;
            }

            int[,] spiral = style == WipeStyle.PixelSpiral ? SpiralOrder(cols, rows) : null;
            float min = float.MaxValue;
            float max = float.MinValue;

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float value;
                    switch (style)
                    {
                        case WipeStyle.PixelWave:
                            value = c + r;
                            break;
                        case WipeStyle.PixelSpiral:
                            value = spiral[c, r];
                            break;
                        case WipeStyle.PixelRipple:
                            value = (new Vector2(c, r) - middle).magnitude;
                            break;
                        case WipeStyle.PixelDiamond:
                            value = Mathf.Abs(c - middle.x) + Mathf.Abs(r - middle.y);
                            break;
                        case WipeStyle.PixelSnake:
                            value = r * cols + (r % 2 == 0 ? c : cols - 1 - c);
                            break;
                        case WipeStyle.PixelChecker:
                            value = ((r + c) % 2) * 0.5f + UnityEngine.Random.value * 0.45f;
                            break;
                        case WipeStyle.PixelRain:
                            value = columnOffset[c] * 0.55f + (r / (float)rows) * 0.45f;
                            break;
                        default: // PixelScatter
                            value = UnityEngine.Random.value;
                            break;
                    }

                    result[c, r] = value;
                    min = Mathf.Min(min, value);
                    max = Mathf.Max(max, value);
                }
            }

            float range = Mathf.Max(0.0001f, max - min);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    result[c, r] = (result[c, r] - min) / range;
                }
            }

            return result;
        }

        // The step at which a spiral starting at the top left and winding inward reaches each square.
        private static int[,] SpiralOrder(int cols, int rows)
        {
            int[,] order = new int[cols, rows];
            int left = 0, right = cols - 1, top = 0, bottom = rows - 1, step = 0;

            while (left <= right && top <= bottom)
            {
                for (int c = left; c <= right; c++)
                {
                    order[c, top] = step++;
                }

                top++;
                for (int r = top; r <= bottom; r++)
                {
                    order[right, r] = step++;
                }

                right--;
                if (top <= bottom)
                {
                    for (int c = right; c >= left; c--)
                    {
                        order[c, bottom] = step++;
                    }

                    bottom--;
                }

                if (left <= right)
                {
                    for (int r = bottom; r >= top; r--)
                    {
                        order[left, r] = step++;
                    }

                    left++;
                }
            }

            return order;
        }
    }
}
