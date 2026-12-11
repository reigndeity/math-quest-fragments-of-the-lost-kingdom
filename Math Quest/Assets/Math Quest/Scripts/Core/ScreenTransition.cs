using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Core
{
    /// <summary>
    /// The game's loading transition: pixel squares cover the screen (Pixel Ripple unless another style is asked
    /// for), whatever has to change is changed while the screen is covered, then the squares uncover it again.
    ///
    /// Use it from anywhere:
    ///   ScreenTransition.Run(() => panel.SetActive(true));                  // change something while covered
    ///   ScreenTransition.Run(() => LoadSomething());                        // or a coroutine to wait for
    ///   ScreenTransition.Run(() => LoadSomething(), WipeStyle.PixelWave);   // with another look
    ///   SceneLoader.Replace("Battle", scene, true);                         // swap scenes behind it
    ///
    /// The transition lives in a prefab at Resources/ScreenTransition. It is created the first time it is needed and
    /// stays for the whole game, so it works from every scene, including when a scene is played on its own. The
    /// squares are drawn by a <see cref="ScreenWipe"/>; put one on the prefab to tune its colors and timing, or leave
    /// it out and a default one is added.
    /// </summary>
    public sealed class ScreenTransition : MonoBehaviour
    {
        private const string ResourceName = "Systems/ScreenTransition";

        private static ScreenTransition instance;

        [Tooltip("The look used by every Run that does not ask for one.")]
        [SerializeField] private WipeStyle defaultStyle = WipeStyle.PixelRipple;
        [Tooltip("The ScreenWipe that draws the squares. Empty: the one on this object, or a new one.")]
        [SerializeField] private ScreenWipe wipe;

        private readonly List<Func<IEnumerator>> pending = new List<Func<IEnumerator>>();
        private bool running;
        private bool covered;

        /// <summary>True from the first square appearing until the last one has gone.</summary>
        public static bool IsRunning => instance != null && instance.running;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        /// <summary>Covers the screen, runs the action while it is covered, then uncovers.</summary>
        public static void Run(Action whileCovered)
        {
            Run(() => Wrap(whileCovered));
        }

        /// <summary>The same, with a transition style for this one run.</summary>
        public static void Run(Action whileCovered, WipeStyle style)
        {
            Run(() => Wrap(whileCovered), style);
        }

        /// <summary>Covers the screen, runs the coroutine (and waits for it) while covered, then uncovers.</summary>
        public static void Run(Func<IEnumerator> whileCovered)
        {
            Run(whileCovered, null);
        }

        /// <summary>The same, with a transition style for this one run.</summary>
        public static void Run(Func<IEnumerator> whileCovered, WipeStyle style)
        {
            Run(whileCovered, (WipeStyle?)style);
        }

        private static void Run(Func<IEnumerator> whileCovered, WipeStyle? style)
        {
            ScreenTransition transition = Get();
            if (transition == null)
            {
                // No transition prefab: do the change straight away rather than not at all.
                Execute(whileCovered);
                return;
            }

            transition.Begin(whileCovered, style ?? transition.defaultStyle);
        }

        private static IEnumerator Wrap(Action action)
        {
            action?.Invoke();
            yield break;
        }

        private static void Execute(Func<IEnumerator> work)
        {
            IEnumerator routine = work?.Invoke();
            if (routine == null)
            {
                return;
            }

            // Without a transition object there is nothing to run a coroutine on, so finish it in one go.
            while (routine.MoveNext()) { }
        }

        private static ScreenTransition Get()
        {
            if (instance == null)
            {
                ScreenTransition prefab = Resources.Load<ScreenTransition>(ResourceName);
                if (prefab == null)
                {
                    Debug.LogWarning("There is no ScreenTransition prefab in a Resources folder, so there is no transition.");
                    return null;
                }

                instance = Instantiate(prefab);
                instance.name = "ScreenTransition";
                DontDestroyOnLoad(instance.gameObject);
            }

            return instance;
        }

        private void Awake()
        {
            if (wipe == null)
            {
                wipe = GetComponent<ScreenWipe>();
            }

            if (wipe == null)
            {
                wipe = gameObject.AddComponent<ScreenWipe>();
            }

            // The circle this transition used to have (and its logo) are no longer part of it.
            foreach (string old in new[] { "Circle", "Logo" })
            {
                Transform leftover = transform.Find(old);
                if (leftover != null)
                {
                    leftover.gameObject.SetActive(false);
                }
            }
        }

        private void Begin(Func<IEnumerator> work, WipeStyle style)
        {
            if (running)
            {
                // Two things asked for at once (for example a Hide and a Show on one button): they share one
                // transition. Before the screen is covered they just wait their turn; after, they run at once.
                if (!covered)
                {
                    pending.Add(work);
                }
                else
                {
                    StartCoroutine(work());
                }

                return;
            }

            pending.Add(work);
            StartCoroutine(Sequence(style));
        }

        private IEnumerator Sequence(WipeStyle style)
        {
            running = true;
            covered = false;

            // The wipe covers the screen, calls RunPending, holds a moment, then uncovers.
            yield return wipe.Play(style, RunPending);

            covered = false;
            running = false;
        }

        // Everything that was asked for runs while nothing can be seen.
        private IEnumerator RunPending()
        {
            covered = true;

            for (int i = 0; i < pending.Count; i++)
            {
                IEnumerator routine = pending[i]?.Invoke();
                if (routine != null)
                {
                    yield return StartCoroutine(routine);
                }
            }

            pending.Clear();
        }
    }
}
