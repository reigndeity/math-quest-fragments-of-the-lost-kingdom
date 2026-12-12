using System.Collections.Generic;
using System.Text.RegularExpressions;
using MathQuest.Data;
using TexDrawLib;
using UnityEngine;

namespace MathQuest.Testing
{
    /// <summary>A testing aid: shows the current question's answer on screen while the DebugController asks for it.</summary>
    public sealed class AnswerHint
    {
        // The answer panel has its own Canvas above the characters, so the hint needs one that is higher still.
        private const int SortingOrder = 300;

        private static readonly Regex Fraction = new(@"\\frac\{([^{}]*)\}\{([^{}]*)\}");
        private static readonly Regex PlainPart = new(@"^[\w.]+$");

        private readonly BattleDebugController debug;
        private readonly Component questionPanel;
        private string answer;
        private TEXDraw label;

        public AnswerHint(BattleDebugController debug, Component questionPanel)
        {
            this.debug = debug;
            this.questionPanel = questionPanel;
        }

        private bool Enabled => debug != null && debug.ShowAnswerHint;

        public void Show(QuestionResource question)
        {
            answer = DescribeAnswer(question.answer);
            Refresh();
            if (Enabled)
            {
                Debug.Log($"[Answer hint] {question.name}: {PlainMath(answer)}"); // the Console cannot draw math
            }
        }

        public void Hide()
        {
            answer = null;
            Refresh();
        }

        private void Refresh()
        {
            bool visible = Enabled && !string.IsNullOrEmpty(answer);

            if (label == null)
            {
                if (!visible)
                {
                    return;
                }

                label = CreateLabel();
                if (label == null)
                {
                    return;
                }

                Canvas canvas = label.gameObject.GetComponent<Canvas>();
                if (canvas == null)
                {
                    canvas = label.gameObject.AddComponent<Canvas>();
                }

                canvas.overrideSorting = true;
                canvas.sortingOrder = SortingOrder;
            }

            label.gameObject.SetActive(visible);
            if (visible)
            {
                // Two backslashes are TEXDraw's line break.
                label.text = "Answer:\\\\ " + answer.Replace("\n", "\\\\ ");
                label.transform.SetAsLastSibling();
            }
        }

        private TEXDraw CreateLabel()
        {
            Canvas canvas = questionPanel != null ? questionPanel.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                return null;
            }

            if (debug.AnswerHintPrefab != null)
            {
                return Object.Instantiate(debug.AnswerHintPrefab, canvas.rootCanvas.transform, false);
            }

            var go = new GameObject("AnswerHint (debug)", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.rootCanvas.transform, false);

            // Top left, clear of the camera notch.
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(150f, -30f);
            rect.sizeDelta = new Vector2(900f, 700f);

            TEXDraw text = go.AddComponent<TEXDraw>();
            text.size = 60f;
            text.color = Color.yellow;
            text.alignment = new Vector2(0f, 1f);
            text.overflow = TexDrawLib.Core.Overflow.DownScale;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>The right answer as text: the option, the number, or each accepted tile arrangement.</summary>
        public static string DescribeAnswer(AnswerResource answer)
        {
            switch (answer)
            {
                case MultipleChoiceAnswerResource choice:
                    return choice.GetOption(choice.CorrectIndex);
                case NumberAnswerResource number:
                    return number.CorrectValue.ToString("0.####");
                case ExpressionBuilderAnswerResource expression:
                    if (expression.AcceptedArrangements.Count == 0)
                    {
                        return "(no accepted arrangement)";
                    }

                    var lines = new List<string>();
                    foreach (ExpressionArrangement arrangement in expression.AcceptedArrangements)
                    {
                        var parts = new List<string>();
                        foreach (string tileId in arrangement.tileIds)
                        {
                            parts.Add(expression.TryGetTile(tileId, out ExpressionTile tile) ? tile.math : tileId);
                        }

                        lines.Add(string.Join(" ", parts));
                    }

                    return string.Join("\nor\n", lines);
                default:
                    return "?";
            }
        }

        /// <summary>Turns TEXDraw math into one readable line: $\frac{x+5}{2}$ becomes (x+5)/2.</summary>
        public static string PlainMath(string math)
        {
            if (string.IsNullOrEmpty(math))
            {
                return math;
            }

            string text = math.Replace("$", string.Empty);
            string previous;
            do
            {
                previous = text;
                text = Fraction.Replace(text, match => Wrap(match.Groups[1].Value) + "/" + Wrap(match.Groups[2].Value));
            }
            while (text != previous);

            return text.Replace("\\cdot", "*").Replace("\\times", "*").Replace("\\", string.Empty);
        }

        private static string Wrap(string part)
        {
            return PlainPart.IsMatch(part) ? part : "(" + part + ")";
        }
    }
}
