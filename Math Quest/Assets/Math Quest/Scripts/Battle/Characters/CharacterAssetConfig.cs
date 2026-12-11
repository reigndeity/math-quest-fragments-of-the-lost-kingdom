using System;
using System.Collections;
using MathQuest.Audio;
using MathQuest.Battle.Vfx;
using MathQuest.Core.Save;
using MathQuest.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Characters
{
    /// <summary>The scene pieces that show one fighter.</summary>
    [Serializable]
    public sealed class CharacterSlot
    {
        [Tooltip("PlayerModel or EnemyModel. The character prefab is spawned inside it.")]
        public RectTransform modelHolder;

        // The character spawned last, so it can be replaced.
        [NonSerialized] public GameObject spawned;

        [Tooltip("The PlayerDialogueHolder or EnemyDialogueHolder. Moved up with a character drawn bigger (Model Scale) so the bubble stays above its head. Empty: the DialogueHolder next to the Model Holder is used.")]
        public RectTransform dialogueHolder;

        // Where the bubble holder and the stats box sit in the scene, before a Model Scale moves them.
        [NonSerialized] public Vector3 dialogueRest;
        [NonSerialized] public Vector3 statsRest;
        [NonSerialized] public bool restKnown;

        // Hearts left, and the most there can be. Set when the character is shown.
        [NonSerialized] public int health;
        [NonSerialized] public int maxHealth;

        // The health bar shown instead of the hearts, when Gameplay Config says Bar.
        [NonSerialized] public HealthBarView bar;

        // Who is shown here right now.
        [NonSerialized] public CharacterResource character;

        [Tooltip("The NameText in the CharacterStatsHolder.")]
        public TMP_Text nameText;

        [Tooltip("The HeartHolder. Hearts are added or removed here to match the character's max hearts.")]
        public RectTransform heartHolder;

        [Tooltip("The HealthbarSlot. The health bar is spawned here (and the slot sized to fit it) when Gameplay Config says Bar.")]
        public RectTransform healthBarHolder;

        [Tooltip("The CanvasGroup on the CharacterStatsHolder (name and hearts). Faded in when the battle starts and out when it ends.")]
        public CanvasGroup statsGroup;
    }

    /// <summary>
    /// Connects the Battle scene to CharacterResources. The scene stays the same for every
    /// level; the player comes from this component, and the enemy from the level.
    /// </summary>
    public sealed class CharacterAssetConfig : MonoBehaviour
    {
        [Header("Characters")]
        [Tooltip("The player's character asset.")]
        [SerializeField] private CharacterResource player;

        [Header("Player side")]
        [SerializeField] private CharacterSlot playerSlot = new();

        [Header("Enemy side")]
        [SerializeField] private CharacterSlot enemySlot = new();

        [Header("Character prefab")]
        [Tooltip("On: the spawned prefab's root is stretched to fill the holder. Off: it keeps the size it has in its prefab.")]
        [SerializeField] private bool fitToHolder = true;

        [Header("Hearts")]
        [Tooltip("The HealthHearts prefab, spawned into each HeartHolder.")]
        [SerializeField] private GameObject heartPrefab;

        [Header("Health bar")]
        [Tooltip("The Healthbar prefab. Shown instead of the hearts when Resources/Config/GameConfig's Health Display is Bar. "
                 + "It goes in the stats box right where the HeartHolder is.")]
        [SerializeField] private HealthBarView healthBarPrefab;

        private string playerNameOverride;
        private int levelPlayerHearts; // the level's Player Hearts (0: the player's own Max Hearts)

        /// <summary>Sets what the player typed. Empty goes back to the asset's Display Name.</summary>
        public void SetPlayerName(string typedName)
        {
            playerNameOverride = typedName;
            if (player != null)
            {
                Apply(player, levelPlayerHearts);
            }
        }

        /// <summary>Shows the player and the level's enemy.</summary>
        public void Apply(LevelResource level)
        {
            levelPlayerHearts = level != null ? level.playerHearts : 0;
            if (player != null)
            {
                Apply(player, levelPlayerHearts);
            }
            else
            {
                Debug.LogWarning("CharacterAssetConfig has no Player character assigned.", this);
            }

            if (level != null && level.enemy != null)
            {
                Apply(level.enemy, level.EnemyHearts);
            }
            else
            {
                Debug.LogWarning("The level has no Enemy character assigned.", this);
            }
        }

        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");

        /// <summary>Shows or hides a side's name and hearts at once (0 hidden, 1 shown).</summary>
        public void SetStatsAlpha(CharacterRole role, float alpha)
        {
            CanvasGroup group = SlotFor(role).statsGroup;
            if (group != null)
            {
                group.alpha = alpha;
            }
        }

        public enum StatsTransition
        {
            /// <summary>Flattens shut and opens like an old TV. Everything stays solid, so overlapping layers never show through.</summary>
            Squash,
            /// <summary>Fades the alpha. Overlapping layers (an outline behind a background) show through each other halfway.</summary>
            Fade
        }

        [Header("Name and health box")]
        [Tooltip("How each side's name and health box appears and disappears.")]
        [SerializeField] private StatsTransition statsTransition = StatsTransition.Squash;

        /// <summary>Shows (1) or hides (0) a side's name and health over the given seconds, as Stats Transition says.</summary>
        public IEnumerator FadeStats(CharacterRole role, float to, float seconds)
        {
            CanvasGroup group = SlotFor(role).statsGroup;
            if (group == null)
            {
                yield break;
            }

            if (statsTransition == StatsTransition.Squash)
            {
                yield return Squash(group, to > 0.5f, seconds);
                yield break;
            }

            float from = group.alpha;
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, seconds)));
                yield return null;
            }

            group.alpha = to;
        }

        // Opening: a thin line stretches open to full height with a little overshoot. Closing: a quick swell, then it
        // flattens to a line (and a touch wider) and is gone. The box is never see-through in between.
        private static IEnumerator Squash(CanvasGroup group, bool open, float seconds)
        {
            Transform box = group.transform;
            float length = Mathf.Max(0.01f, seconds);
            group.alpha = 1f;

            for (float t = 0f; t < length; t += Time.deltaTime)
            {
                float k = t / length;
                float y, x;
                if (open)
                {
                    y = EaseOutBack(k);
                    x = Mathf.Lerp(1.08f, 1f, k);
                }
                else
                {
                    // Swell for the first fifth, then flatten.
                    y = k < 0.2f ? Mathf.Lerp(1f, 1.08f, k / 0.2f) : Mathf.Lerp(1.08f, 0f, Mathf.SmoothStep(0f, 1f, (k - 0.2f) / 0.8f));
                    x = Mathf.Lerp(1f, 1.08f, k);
                }

                box.localScale = new Vector3(x, Mathf.Max(0f, y), 1f);
                yield return null;
            }

            box.localScale = Vector3.one;
            group.alpha = open ? 1f : 0f; // fully hidden at the end, back to normal scale for next time
        }

        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        /// <summary>
        /// Dissolves the character on this side with its Defeat Dissolve material, from whole to gone over
        /// the given seconds. Does nothing if the character has no Defeat Dissolve. Each call gets its own
        /// copy of the material, so the shared material asset is never changed.
        /// </summary>
        public IEnumerator Dissolve(CharacterRole role, float seconds)
        {
            CharacterSlot slot = SlotFor(role);
            Material source = slot.character != null ? slot.character.defeatDissolve : null;
            if (source == null || slot.spawned == null)
            {
                yield break;
            }

            var material = new Material(source);
            material.SetFloat(DissolveId, 0f);
            foreach (Image image in slot.spawned.GetComponentsInChildren<Image>())
            {
                image.material = material;
            }

            float elapsed = 0f;
            while (elapsed < seconds)
            {
                elapsed += Time.deltaTime;
                material.SetFloat(DissolveId, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, seconds)));
                yield return null;
            }

            material.SetFloat(DissolveId, 1f);
        }

        /// <summary>Hearts left for this side.</summary>
        public int Health(CharacterRole role) => SlotFor(role).health;

        public bool IsDefeated(CharacterRole role) => SlotFor(role).health <= 0;

        /// <summary>
        /// Takes hearts from one side: the last full heart loses its fill, and the hurt
        /// animation plays if the character prefab has an Animator with a "hurt" trigger.
        /// </summary>
        public void Damage(CharacterRole role, int amount = 1)
        {
            CharacterSlot slot = SlotFor(role);
            slot.health = Mathf.Max(0, slot.health - amount);
            LoseHearts(slot);
            PlayHurt(slot);
            AudioManager.Play(Sfx.Hit);
            AudioManager.Play(Sfx.HeartBreak, 0.06f);
            UpdateHeartbeat(slot);
        }

        // The player's last heart gets a soft heartbeat; any other count (more hearts, or none) stops it. Not the enemy.
        private void UpdateHeartbeat(CharacterSlot slot)
        {
            if (slot == playerSlot)
            {
                AudioManager.SetHeartbeat(IsLastHit(slot));
            }
        }

        // Leaving the battle (the menu, a restart, the next scene) never leaves the heartbeat going.
        private void OnDisable() => AudioManager.SetHeartbeat(false);

        [Header("Heart polish")]
        [Tooltip("Seconds between one heart popping in and the next when the names and hearts appear.")]
        [SerializeField, Min(0f)] private float heartAppearStagger = 0.07f;
        [Tooltip("Seconds the flinch takes to travel from a lost heart to each next one.")]
        [SerializeField, Min(0f)] private float heartBumpStagger = 0.04f;

        /// <summary>Pops this side's hearts in one after another. Call as the name and hearts fade in.</summary>
        public void PlayHeartsAppear(CharacterRole role)
        {
            CharacterSlot slot = SlotFor(role);
            if (slot.bar != null)
            {
                slot.bar.Appear();
                return;
            }

            HeartView[] hearts = Hearts(slot);
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i].Appear(i * heartAppearStagger);
            }
        }

        private static HeartView[] Hearts(CharacterSlot slot) =>
            slot.heartHolder != null ? slot.heartHolder.GetComponentsInChildren<HeartView>(false) : new HeartView[0];

        // The hearts past the health left break; the ones still standing flinch, the nearest first.
        private void LoseHearts(CharacterSlot slot)
        {
            if (slot.bar != null)
            {
                slot.bar.Damage(slot.health, slot.maxHealth);
                slot.bar.SetCritical(IsLastHit(slot), slot == playerSlot);
                return;
            }

            HeartView[] hearts = Hearts(slot);
            int lost = -1;
            for (int i = 0; i < hearts.Length; i++)
            {
                if (i >= slot.health && hearts[i].IsFilled)
                {
                    hearts[i].Lose(slot.health == 0);
                    lost = Mathf.Max(lost, i);
                }
            }

            for (int i = 0; i < slot.health && i < hearts.Length; i++)
            {
                if (lost >= 0)
                {
                    hearts[i].Bump((lost - i) * heartBumpStagger);
                }
            }

            UpdateCritical(slot, hearts);
        }

        // One heart left (of more than one): it beats and trembles.
        private static bool IsLastHit(CharacterSlot slot) => slot.health == 1 && slot.maxHealth > 1;

        // Only the player's beating heart plays the heartbeat sound.
        private void UpdateCritical(CharacterSlot slot, HeartView[] hearts)
        {
            bool lastOne = slot.health == 1 && hearts.Length > 1;
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i].SetCritical(lastOne && i == 0, slot == playerSlot);
            }
        }

        /// <summary>The skill the character on this side uses for a question difficulty, or null.</summary>
        public SkillResource GetSkill(CharacterRole role, QuestionDifficulty difficulty)
        {
            CharacterResource shown = SlotFor(role).character;
            return shown != null ? shown.GetSkill(difficulty) : null;
        }

        /// <summary>The anchor points (Root, Center, Top) of the character shown on this side, or null.</summary>
        public VfxAnchors GetAnchors(CharacterRole role)
        {
            GameObject spawned = SlotFor(role).spawned;
            return spawned != null ? spawned.GetComponentInChildren<VfxAnchors>() : null;
        }

        private CharacterSlot SlotFor(CharacterRole role) => role == CharacterRole.Player ? playerSlot : enemySlot;

        private void ShowFilledHearts(CharacterSlot slot)
        {
            if (slot.bar != null)
            {
                slot.bar.SetHealth(slot.health, slot.maxHealth);
                slot.bar.SetCritical(IsLastHit(slot), slot == playerSlot);
                return;
            }

            if (slot.heartHolder == null)
            {
                return;
            }

            HeartView[] hearts = Hearts(slot);
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i].SetFilled(i < slot.health);
            }

            UpdateCritical(slot, hearts);
        }

        private static void PlayHurt(CharacterSlot slot)
        {
            TrySetTrigger(slot, "hurt");
        }

        /// <summary>
        /// Sets a trigger on the first Animator that has it: the one on the holder (PlayerModel or
        /// EnemyModel), or one inside the spawned character prefab. False if none has it.
        /// </summary>
        private static bool TrySetTrigger(CharacterSlot slot, string trigger)
        {
            var animators = new System.Collections.Generic.List<Animator>();
            if (slot.modelHolder != null && slot.modelHolder.TryGetComponent(out Animator onHolder))
            {
                animators.Add(onHolder);
            }

            if (slot.spawned != null)
            {
                animators.AddRange(slot.spawned.GetComponentsInChildren<Animator>());
            }

            foreach (Animator animator in animators)
            {
                if (animator.runtimeAnimatorController == null)
                {
                    continue;
                }

                foreach (AnimatorControllerParameter parameter in animator.parameters)
                {
                    if (parameter.name == trigger && parameter.type == AnimatorControllerParameterType.Trigger)
                    {
                        animator.SetTrigger(trigger);
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The Animator trigger that starts the attack for a difficulty: easyAtk, moderateAtk or difficultAtk.</summary>
        public static string AttackTrigger(QuestionDifficulty difficulty)
        {
            return difficulty switch
            {
                QuestionDifficulty.Moderate => "moderateAtk",
                QuestionDifficulty.Difficult => "difficultAtk",
                _ => "easyAtk"
            };
        }

        /// <summary>
        /// Starts this side's attack animation for the difficulty. False if there is no such
        /// animation (no Animator, or no matching trigger), so the caller can skip waiting for it.
        /// </summary>
        public bool TryPlayAttack(CharacterRole role, QuestionDifficulty difficulty)
        {
            return TrySetTrigger(SlotFor(role), AttackTrigger(difficulty));
        }

        /// <summary>Starts an attack animation by its Animator trigger name. False if no Animator has that trigger.</summary>
        public bool TryPlayAttackTrigger(CharacterRole role, string trigger)
        {
            return !string.IsNullOrEmpty(trigger) && TrySetTrigger(SlotFor(role), trigger);
        }

        /// <summary>
        /// The receiver of this side's animation events (on PlayerModel or EnemyModel, next to the
        /// Animator). Added automatically if the holder has an Animator but no receiver yet.
        /// </summary>
        public CharacterAnimationEvents GetAnimationEvents(CharacterRole role)
        {
            RectTransform holder = SlotFor(role).modelHolder;
            if (holder == null)
            {
                return null;
            }

            if (!holder.TryGetComponent(out CharacterAnimationEvents events) && holder.TryGetComponent(out Animator _))
            {
                events = holder.gameObject.AddComponent<CharacterAnimationEvents>();
            }

            return events;
        }

        /// <summary>Shows one character on the side its role says. Hearts above 0 replace the character's own Max Hearts.</summary>
        public void Apply(CharacterResource character, int hearts = 0)
        {
            bool isPlayer = character.role == CharacterRole.Player;
            CharacterSlot slot = isPlayer ? playerSlot : enemySlot;

            slot.character = character;

            // The player is the boy or the girl the player chose, under the name they typed. Both come from
            // the save (loaded now if it has not been yet); the Display Name is only the fallback.
            if (isPlayer)
            {
                _ = SaveSystem.Data;
            }

            SpawnModel(slot, isPlayer ? character.GetPrefab(PlayerProfile.Character) : character.characterPrefab);
            ApplyModelLayout(slot, character.modelScale, character.modelOffset);

            if (slot.nameText != null)
            {
                string shownName = character.displayName;
                if (isPlayer)
                {
                    if (!string.IsNullOrEmpty(playerNameOverride))
                    {
                        shownName = playerNameOverride;
                    }
                    else if (!string.IsNullOrWhiteSpace(PlayerProfile.PlayerName))
                    {
                        shownName = PlayerProfile.PlayerName;
                    }
                }

                slot.nameText.text = shownName;
            }

            ShowHearts(slot, hearts > 0 ? hearts : character.maxHearts);
            UpdateHeartbeat(slot); // a fresh battle starts with full hearts, so this stops any heartbeat left over

            if (slot.nameText != null && slot.nameText.transform.parent is RectTransform statsBox)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(statsBox);
            }
        }

        // Model Scale grows the model from its feet (the bottom of its rect, where the Root anchor is) so it keeps standing
        // on the same spot; Model Offset then moves it. Effects are not children of the model, so their size is not
        // touched; the anchors they spawn on are inside the model, so they move with it. The bubble moves as far as the
        // head (Top anchor) did, and the name and hearts as far as the middle (Center anchor) did. The shadow is left alone.
        private static void ApplyModelLayout(CharacterSlot slot, float modelScale, Vector2 modelOffset)
        {
            float scale = modelScale > 0f ? modelScale : 1f;

            RectTransform dialogue = slot.dialogueHolder;
            if (dialogue == null && slot.modelHolder != null && slot.modelHolder.parent != null)
            {
                foreach (Transform sibling in slot.modelHolder.parent)
                {
                    if (sibling.name.EndsWith("DialogueHolder") && sibling is RectTransform rect)
                    {
                        dialogue = slot.dialogueHolder = rect;
                        break;
                    }
                }
            }
            Transform stats = slot.statsGroup != null ? slot.statsGroup.transform : null;

            // Back to where they were designed, so changing characters never stacks the moves.
            if (!slot.restKnown)
            {
                if (dialogue != null)
                {
                    slot.dialogueRest = dialogue.localPosition;
                }

                if (stats != null)
                {
                    slot.statsRest = stats.localPosition;
                }

                slot.restKnown = true;
            }
            if (dialogue != null)
            {
                dialogue.localPosition = slot.dialogueRest;
            }

            if (stats != null)
            {
                stats.localPosition = slot.statsRest;
            }

            bool scaled = !Mathf.Approximately(scale, 1f);
            bool moved = modelOffset != Vector2.zero;
            if ((!scaled && !moved) || slot.spawned == null || slot.spawned.transform is not RectTransform model)
            {
                return;
            }

            VfxAnchors anchors = slot.spawned.GetComponentInChildren<VfxAnchors>();
            Transform top = anchors != null ? anchors.Get(VfxAnchorPoint.Top) : null;
            Transform center = anchors != null ? anchors.Get(VfxAnchorPoint.Center) : null;
            Vector3 topBefore = top != null ? top.position : Vector3.zero;
            Vector3 centerBefore = center != null ? center.position : Vector3.zero;

            if (scaled)
            {
                // Move the pivot to the feet without moving the rect (its offsets stay the same), then scale around it.
                Vector2 pivot = new Vector2(model.pivot.x, 0f);
                model.anchoredPosition += Vector2.Scale(model.sizeDelta, pivot - model.pivot);
                model.pivot = pivot;
                model.localScale *= scale;
            }

            if (moved)
            {
                model.anchoredPosition += modelOffset; // in the holder's own UI units
            }

            // The bubble follows the head and the name and hearts follow the middle, however far they went.
            if (dialogue != null && top != null)
            {
                dialogue.position += Flat(top.position - topBefore);
            }

            if (stats != null && center != null)
            {
                stats.position += Flat(center.position - centerBefore);
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, v.y, 0f);

        private void SpawnModel(CharacterSlot slot, GameObject prefab)
        {
            if (slot.modelHolder == null || prefab == null)
            {
                return;
            }

            if (slot.spawned != null)
            {
                Destroy(slot.spawned);
            }

            slot.spawned = Instantiate(prefab, slot.modelHolder, false);
            slot.spawned.name = prefab.name;

            if (fitToHolder && slot.spawned.transform is RectTransform rect)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
            }
        }

        private void ShowHearts(CharacterSlot slot, int count)
        {
            slot.maxHealth = count;
            if (slot.heartHolder == null)
            {
                return;
            }

            // Bar or hearts, as Gameplay Config says: each spawns into its own holder, and the other holder is hidden.
            // Either way the health is the same whole number.
            bool useBar = GameConfig.CurrentHealthDisplay == HealthDisplay.Bar
                          && slot.healthBarHolder != null && healthBarPrefab != null;
            slot.heartHolder.gameObject.SetActive(!useBar);
            if (slot.healthBarHolder != null)
            {
                slot.healthBarHolder.gameObject.SetActive(useBar);
            }

            if (useBar)
            {
                ShowBar(slot, count);
                return;
            }

            slot.bar = null;

            int shown = 0;
            foreach (Transform child in slot.heartHolder)
            {
                if (child.gameObject.activeSelf)
                {
                    shown++;
                }
            }

            // Remove extras from the end.
            for (int i = slot.heartHolder.childCount - 1; i >= 0 && shown > count; i--)
            {
                Transform child = slot.heartHolder.GetChild(i);
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }

                child.gameObject.SetActive(false); // the layout stops counting it right away
                Destroy(child.gameObject);
                shown--;
            }

            if (heartPrefab == null && shown < count)
            {
                Debug.LogError("CharacterAssetConfig needs the Heart Prefab (HealthHearts) assigned.", this);
            }

            while (shown < count && heartPrefab != null)
            {
                Instantiate(heartPrefab, slot.heartHolder, false);
                shown++;
            }

            // Every heart starts full.
            slot.health = count;
            ShowFilledHearts(slot);

            if (slot.heartHolder.TryGetComponent(out HeartRowLimiter limiter))
            {
                limiter.Refresh();
            }
        }

        // The bar spawns into the HealthbarSlot, like hearts into the HeartHolder. The stats box's layout would resize the
        // prefab itself (and stretch the bar to the heart's height), so the slot is what the layout sizes: it takes the
        // space everything the bar draws needs, heart included, and the bar keeps exactly the size it has in its prefab.
        private void ShowBar(CharacterSlot slot, int count)
        {
            RectTransform holder = slot.healthBarHolder;
            if (slot.bar == null)
            {
                // Clear anything left in the slot (a bar placed there while designing, for example).
                for (int i = holder.childCount - 1; i >= 0; i--)
                {
                    Destroy(holder.GetChild(i).gameObject);
                }

                slot.bar = Instantiate(healthBarPrefab, holder, false);
                slot.bar.name = healthBarPrefab.name;

                var rect = (RectTransform)slot.bar.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(rect);

                if (!holder.TryGetComponent(out LayoutElement layout))
                {
                    layout = holder.gameObject.AddComponent<LayoutElement>();
                }

                layout.preferredWidth = bounds.size.x;
                layout.preferredHeight = bounds.size.y;

                // Centre what the bar draws (not just its own rect) in the slot.
                rect.anchoredPosition = -(Vector2)bounds.center;
            }

            slot.health = count;
            ShowFilledHearts(slot);
        }
    }
}
