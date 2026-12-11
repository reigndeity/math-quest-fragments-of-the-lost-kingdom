using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MathQuest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Answers
{
    /// <summary>
    /// The CalculatorHolder prefab: a basic calculator the player can open during a question to check their work.
    /// It never answers for them; the answer is still given in the answer panel.
    ///
    /// Handles + - × ÷, brackets and order of operations, a minus sign in front of a number, and multiplying by just
    /// writing a bracket next to a number, as in 2(3+4). What is typed shows on the big line; = works it out, moving
    /// the calculation up to the small line and putting the result on the big one. After =, a digit starts over and
    /// an operator carries on from the result. (Preview While Typing shows the result live instead.)
    ///
    /// Every key is listed in Keys with the text it types, so keys can be restyled, moved or relabelled in the prefab
    /// freely. Special inputs: C clears, DEL removes the last character, = works it out.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CalculatorPanel : MonoBehaviour
    {
        public const string ClearKey = "C";
        public const string DeleteKey = "DEL";
        public const string EqualsKey = "=";

        [Serializable]
        public sealed class Key
        {
            public Button button;
            [Tooltip("What the key types: a digit, ., +, -, ×, ÷, ( or ). Or C (clear), DEL (delete) or = (equals).")]
            public string input;
        }

        [SerializeField] private Key[] keys = Array.Empty<Key>();

        [Header("Display")]
        [Tooltip("The small line: what has been typed.")]
        [SerializeField] private TMP_Text expressionText;
        [Tooltip("The big line: the result.")]
        [SerializeField] private TMP_Text resultText;
        [Tooltip("Longest expression that can be typed.")]
        [SerializeField, Min(4)] private int maxLength = 28;
        [Tooltip("Off (like a basic calculator): what is typed shows on the big line, and the result only appears when = "
                 + "is pressed. On: the typing goes on the small line and the big line previews the result while typing.")]
        [SerializeField] private bool previewWhileTyping;

        [Header("Errors")]
        [Tooltip("Shown when = is pressed on something that is not a full calculation, like 5+ or (×3.")]
        [SerializeField] private string syntaxErrorText = "Syntax Error";
        [Tooltip("Shown for a division by zero, or a result too big to show.")]
        [SerializeField] private string mathErrorText = "Math Error";
        [Tooltip("The result line turns this colour while an error shows. The next key takes it away.")]
        [SerializeField] private Color errorColor = new(1f, 0.35f, 0.35f, 1f);
        [Tooltip("Results this big or bigger are a Math Error.")]
        [SerializeField, Min(1f)] private double largestResult = 1e12;

        [Header("Back to answering")]
        [Tooltip("Optional. Raises Back Pressed, which takes the player back to their answer.")]
        [SerializeField] private Button backButton;

        /// <summary>The back button was pressed.</summary>
        public event Action BackPressed;

        private readonly StringBuilder expression = new();
        private bool justEvaluated;
        private bool showingError;
        private Color resultColor;
        private Coroutine punch;

        private void Awake()
        {
            if (resultText != null)
            {
                resultColor = resultText.color;
                PivotOnRightEdge(resultText.rectTransform);
            }

            foreach (Key key in keys)
            {
                if (key?.button == null || string.IsNullOrEmpty(key.input))
                {
                    continue;
                }

                string input = key.input;
                key.button.onClick.AddListener(() => Press(input));
            }

            if (backButton != null)
            {
                backButton.onClick.AddListener(() => BackPressed?.Invoke());
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (resultText != null)
            {
                resultText.transform.localScale = Vector3.one;
            }

            punch = null;
        }

        /// <summary>Back to an empty calculator.</summary>
        public void ClearAll()
        {
            expression.Clear();
            justEvaluated = false;
            HideError();
            Refresh();
        }

        /// <summary>Types one key's input, exactly as if the key were pressed.</summary>
        public void Press(string input)
        {
            AudioManager.Play(Sfx.KeyPress);
            // Any key takes an error away; the typing stays, so it can be fixed with DEL.
            HideError();

            switch (input)
            {
                case ClearKey: ClearAll(); return;
                case DeleteKey: DeleteLast(); return;
                case EqualsKey: Evaluate(); return;
                case "(": OpenBracket(); break;
                case ")": CloseBracket(); break;
                case ".": Decimal(); break;
                case "+": case "-": case "×": case "÷": Operator(input[0]); break;
                default:
                    if (input.Length == 1 && char.IsDigit(input[0]))
                    {
                        Digit(input[0]);
                    }

                    break;
            }

            Refresh();
        }

        // ---- Typing ----------------------------------------------------------------------

        private char Last => expression.Length > 0 ? expression[^1] : '\0';
        private bool Full => expression.Length >= maxLength;

        private static bool IsOperator(char c) => c is '+' or '-' or '×' or '÷';

        private void StartOverIfEvaluated()
        {
            if (justEvaluated)
            {
                expression.Clear();
                justEvaluated = false;
            }
        }

        private void Digit(char digit)
        {
            StartOverIfEvaluated();
            if (Full)
            {
                return;
            }

            // A lone 0 at the start of a number is replaced, so 07 becomes 7.
            if (Last == '0' && CurrentNumber() == "0")
            {
                expression.Length--;
            }

            expression.Append(digit);
        }

        private void Decimal()
        {
            StartOverIfEvaluated();
            if (Full || CurrentNumber().Contains('.'))
            {
                return;
            }

            if (!char.IsDigit(Last))
            {
                expression.Append('0');
            }

            expression.Append('.');
        }

        private void Operator(char op)
        {
            // After =, carry on from the result (unless it is too big to type, like 1E+15).
            if (justEvaluated)
            {
                justEvaluated = false;
                if (expression.ToString().Contains('E'))
                {
                    expression.Clear();
                }
            }

            if (Full)
            {
                return;
            }

            if (expression.Length == 0)
            {
                if (op == '-')
                {
                    expression.Append('-'); // a negative number to start with
                }

                return;
            }

            char last = Last;

            // A minus right after ×, ÷ or ( makes the next number negative.
            if (op == '-' && (last is '×' or '÷' or '('))
            {
                expression.Append('-');
                return;
            }

            if (last == '(')
            {
                return;
            }

            if (last == '.')
            {
                expression.Length--;
            }

            // Typing an operator over another one swaps it (also a minus sign that was waiting for a number).
            while (expression.Length > 0 && IsOperator(Last))
            {
                expression.Length--;
            }

            if (expression.Length == 0 || Last == '(')
            {
                if (op == '-')
                {
                    expression.Append('-');
                }

                return;
            }

            expression.Append(op);
        }

        private void OpenBracket()
        {
            StartOverIfEvaluated();
            if (!Full)
            {
                expression.Append('(');
            }
        }

        private void CloseBracket()
        {
            // Nothing to close right after a result.
            if (justEvaluated || Full || OpenBrackets() <= 0)
            {
                return;
            }

            if (char.IsDigit(Last) || Last == ')')
            {
                expression.Append(')');
            }
        }

        private void DeleteLast()
        {
            if (justEvaluated)
            {
                ClearAll();
                return;
            }

            if (expression.Length > 0)
            {
                expression.Length--;
            }

            Refresh();
        }

        private string CurrentNumber()
        {
            int start = expression.Length;
            while (start > 0 && (char.IsDigit(expression[start - 1]) || expression[start - 1] == '.'))
            {
                start--;
            }

            return expression.ToString(start, expression.Length - start);
        }

        private int OpenBrackets()
        {
            int open = 0;
            for (int i = 0; i < expression.Length; i++)
            {
                if (expression[i] == '(')
                {
                    open++;
                }
                else if (expression[i] == ')')
                {
                    open--;
                }
            }

            return open;
        }

        // ---- Working it out --------------------------------------------------------------

        private void Evaluate()
        {
            if (expression.Length == 0 || justEvaluated)
            {
                return;
            }

            // Missing closing brackets are added, like real calculators do; anything else unfinished
            // (5+, 3×, an empty bracket) is a Syntax Error.
            string typed = expression.ToString();
            for (int i = OpenBrackets(); i > 0; i--)
            {
                typed += ")";
            }

            if (!TryCalculate(typed, out double value, out bool divideByZero))
            {
                ShowError(divideByZero ? mathErrorText : syntaxErrorText);
                return;
            }

            if (Math.Abs(value) >= largestResult)
            {
                ShowError(mathErrorText);
                return;
            }

            if (expressionText != null)
            {
                expressionText.text = typed + " =";
            }

            expression.Clear();
            expression.Append(Format(value));
            justEvaluated = true;

            if (resultText != null)
            {
                resultText.text = Format(value);
            }

            Punch(shake: false);
        }

        // The error replaces the result in red with a shake. The typing stays on the small line, to fix with DEL.
        private void ShowError(string message)
        {
            showingError = true;

            // The typing moves up to the small line so it can still be seen while the error takes the big line.
            if (expressionText != null)
            {
                expressionText.text = expression.ToString();
            }

            if (resultText != null)
            {
                resultText.text = message;
                resultText.color = errorColor;
            }

            Punch(shake: true);
        }

        private void HideError()
        {
            if (!showingError)
            {
                return;
            }

            showingError = false;
            if (resultText != null)
            {
                resultText.color = resultColor;
            }
        }

        // For the live result while typing: an unfinished end (5+) is left off and open brackets are closed.
        private string WithClosedBrackets()
        {
            var text = new StringBuilder(expression.ToString());
            while (text.Length > 0 && (IsOperator(text[^1]) || text[^1] == '(' || text[^1] == '.'))
            {
                text.Length--;
            }

            for (int i = OpenBracketsIn(text); i > 0; i--)
            {
                text.Append(')');
            }

            return text.ToString();
        }

        private static int OpenBracketsIn(StringBuilder text)
        {
            int open = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '(')
                {
                    open++;
                }
                else if (text[i] == ')')
                {
                    open--;
                }
            }

            return Mathf.Max(0, open);
        }

        private void Refresh()
        {
            if (justEvaluated)
            {
                return; // the result stays up until the next key
            }

            if (!previewWhileTyping)
            {
                // Basic calculator: the typing is the big line; the small line stays empty until =.
                if (expressionText != null)
                {
                    expressionText.text = string.Empty;
                }

                if (resultText != null)
                {
                    resultText.text = expression.Length == 0 ? "0" : expression.ToString();
                }

                return;
            }

            if (expressionText != null)
            {
                expressionText.text = expression.ToString();
            }

            if (resultText == null)
            {
                return;
            }

            if (expression.Length == 0)
            {
                resultText.text = "0";
            }
            else if (TryCalculate(WithClosedBrackets(), out double preview, out _) && Math.Abs(preview) < largestResult)
            {
                resultText.text = Format(preview);
            }
            else
            {
                resultText.text = string.Empty; // not a full calculation yet (= says what is wrong)
            }
        }

        private static string Format(double value)
        {
            if (Math.Abs(value) < 1e-10)
            {
                value = 0;
            }

            if (Math.Abs(value) >= 1e12)
            {
                return value.ToString("0.#####E+0", CultureInfo.InvariantCulture);
            }

            return Math.Round(value, 8).ToString("0.########", CultureInfo.InvariantCulture);
        }

        // ---- A small parser: + - first, then × ÷, then signs, then numbers and brackets ---------

        private static bool TryCalculate(string text, out double value, out bool divideByZero)
        {
            var parser = new Parser(text);
            value = 0;
            divideByZero = false;

            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            try
            {
                value = parser.Expression();
                if (!parser.AtEnd || double.IsNaN(value) || double.IsInfinity(value))
                {
                    return false;
                }

                return true;
            }
            catch (DivideByZeroException)
            {
                divideByZero = true;
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private sealed class Parser
        {
            private readonly string text;
            private int at;

            public Parser(string text) => this.text = text;

            public bool AtEnd => at >= text.Length;
            private char Peek => at < text.Length ? text[at] : '\0';

            public double Expression()
            {
                double value = Term();
                while (Peek is '+' or '-')
                {
                    char op = text[at++];
                    double right = Term();
                    value = op == '+' ? value + right : value - right;
                }

                return value;
            }

            private double Term()
            {
                double value = Factor();
                while (true)
                {
                    if (Peek is '×' or '÷')
                    {
                        char op = text[at++];
                        double right = Factor();
                        if (op == '÷' && Math.Abs(right) < 1e-15)
                        {
                            throw new DivideByZeroException();
                        }

                        value = op == '×' ? value * right : value / right;
                    }
                    else if (Peek == '(' || (char.IsDigit(Peek) && at > 0 && text[at - 1] == ')'))
                    {
                        value *= Factor(); // 2(3) or (2)(3) or (2)3
                    }
                    else
                    {
                        return value;
                    }
                }
            }

            private double Factor()
            {
                if (Peek == '-') { at++; return -Factor(); }
                if (Peek == '+') { at++; return Factor(); }

                if (Peek == '(')
                {
                    at++;
                    double inside = Expression();
                    if (Peek != ')')
                    {
                        throw new FormatException();
                    }

                    at++;
                    return inside;
                }

                int start = at;
                while (char.IsDigit(Peek) || Peek == '.')
                {
                    at++;
                }

                if (start == at)
                {
                    throw new FormatException();
                }

                return double.Parse(text.Substring(start, at - start), NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }

        // ---- Feedback --------------------------------------------------------------------

        // The result is right-aligned, so it pops and shakes around its right edge and never grows out of the display.
        // Moving the pivot alone would move the text, so its edges are put back after.
        private static void PivotOnRightEdge(RectTransform rect)
        {
            Vector2 min = rect.offsetMin, max = rect.offsetMax;
            rect.pivot = new Vector2(1f, rect.pivot.y);
            rect.offsetMin = min;
            rect.offsetMax = max;
        }

        // = pops the result; a calculation that cannot be worked out gives the result a little shake.
        private void Punch(bool shake)
        {
            if (resultText == null || !isActiveAndEnabled)
            {
                return;
            }

            if (punch != null)
            {
                StopCoroutine(punch);
            }

            punch = StartCoroutine(PunchRoutine(shake));
        }

        private IEnumerator PunchRoutine(bool shake)
        {
            Transform target = resultText.transform;
            const float length = 0.25f;
            for (float t = 0f; t < length; t += Time.unscaledDeltaTime)
            {
                float k = t / length;
                if (shake)
                {
                    target.localScale = Vector3.one;
                    target.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 6f) * 4f * (1f - k));
                }
                else
                {
                    target.localScale = Vector3.one * (1f + Mathf.Sin(k * Mathf.PI) * 0.08f);
                }

                yield return null;
            }

            target.localScale = Vector3.one;
            target.localRotation = Quaternion.identity;
            punch = null;
        }
    }
}
