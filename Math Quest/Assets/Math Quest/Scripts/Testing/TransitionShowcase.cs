using System;
using MathQuest.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Testing
{
    /// <summary>
    /// On the TransitionShowcase scene. Every button plays one loading transition over a fake "scene change": while
    /// the screen is covered the page behind swaps between Scene A and Scene B, which is exactly what a real load
    /// hides. There is also a speed control and a color switch to try the transitions in other shades.
    /// </summary>
    public sealed class TransitionShowcase : MonoBehaviour
    {
        [SerializeField] private ScreenWipe wipe;
        [Header("The fake scene")]
        [SerializeField] private Image page;
        [SerializeField] private TMP_Text pageLabel;
        [SerializeField] private Color pageColorA = new Color(0.29f, 0.11f, 0.25f, 1f);
        [SerializeField] private Color pageColorB = new Color(0.08f, 0.28f, 0.33f, 1f);
        [Header("Readouts")]
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private TMP_Text speedLabel;
        [SerializeField] private TMP_Text colorLabel;

        private static readonly float[] Speeds = { 0.5f, 0.75f, 1f, 1.5f, 2f };

        private static readonly string[] PaletteNames = { "Black", "Purple", "White" };
        private static readonly Color[] PaletteBase =
        {
            new Color(0.06f, 0.05f, 0.10f, 1f),
            new Color(0.29f, 0.11f, 0.25f, 1f),
            new Color(0.96f, 0.95f, 0.92f, 1f)
        };
        private static readonly Color[] PaletteAccent =
        {
            new Color(0.17f, 0.14f, 0.26f, 1f),
            new Color(0.45f, 0.20f, 0.38f, 1f),
            new Color(0.78f, 0.76f, 0.80f, 1f)
        };

        private int speedIndex = 2;
        private int paletteIndex;
        private bool onPageB;

        private bool Busy => wipe.IsRunning || ScreenTransition.IsRunning;

        private void Start()
        {
            ApplyPalette();
            ApplySpeed();
            ShowPage();
            SetStatus("Pick a transition");
        }

        /// <summary>A button for one <see cref="WipeStyle"/> (the style number is set on the button).</summary>
        public void PlayStyle(int style)
        {
            if (Busy)
            {
                return;
            }

            WipeStyle chosen = (WipeStyle)style;
            SetStatus(Pretty(chosen));
            StartCoroutine(wipe.Play(chosen, SwapPage));
        }

        public void PlayRandom()
        {
            if (Busy)
            {
                return;
            }

            Array values = Enum.GetValues(typeof(WipeStyle));
            PlayStyle((int)values.GetValue(UnityEngine.Random.Range(0, values.Length)));
        }

        public void Slower()
        {
            speedIndex = Mathf.Max(0, speedIndex - 1);
            ApplySpeed();
        }

        public void Faster()
        {
            speedIndex = Mathf.Min(Speeds.Length - 1, speedIndex + 1);
            ApplySpeed();
        }

        public void NextColor()
        {
            paletteIndex = (paletteIndex + 1) % PaletteNames.Length;
            ApplyPalette();
        }

        private void SwapPage()
        {
            onPageB = !onPageB;
            ShowPage();
        }

        private void ShowPage()
        {
            if (page != null)
            {
                page.color = onPageB ? pageColorB : pageColorA;
            }

            if (pageLabel != null)
            {
                pageLabel.text = onPageB ? "Scene B" : "Scene A";
            }
        }

        private void ApplySpeed()
        {
            wipe.Speed = Speeds[speedIndex];
            if (speedLabel != null)
            {
                speedLabel.text = $"Speed {Speeds[speedIndex]:0.##}x";
            }
        }

        private void ApplyPalette()
        {
            wipe.SetPalette(PaletteBase[paletteIndex], PaletteAccent[paletteIndex]);
            if (colorLabel != null)
            {
                colorLabel.text = $"Color: {PaletteNames[paletteIndex]}";
            }
        }

        private void SetStatus(string text)
        {
            if (statusLabel != null)
            {
                statusLabel.text = text;
            }
        }

        // "PixelWave" -> "Pixel Wave"
        private static string Pretty(WipeStyle style)
        {
            return System.Text.RegularExpressions.Regex.Replace(style.ToString(), "(?<=[a-z])(?=[A-Z])", " ");
        }
    }
}
