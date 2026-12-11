using System;
using System.Collections;
using System.Collections.Generic;
using MathQuest.Audio;
using MathQuest.Battle.Characters;
using MathQuest.Battle.Vfx;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Testing
{
    /// <summary>
    /// A test tool for the EnemyAttackTest scene: on-screen buttons that make the enemy use any skill on the player, or
    /// the player use theirs on the enemy, exactly as in a battle (attack animation, the PlaySkill moment, the VFX, the hit
    /// with its hurt animation, hearts, shake and sounds). Switch side flips between the two sets of attacks; pick another
    /// enemy to see the attacks with its sprite. Not used by the game itself.
    /// The buttons are regular UI made when the scene starts, so they work in the Device Simulator and on a phone.
    /// </summary>
    public sealed class EnemyAttackPreview : MonoBehaviour
    {
        [SerializeField] private CharacterAssetConfig characters;
        [SerializeField] private VfxManager vfx;
        [Tooltip("The player character that gets hit.")]
        [SerializeField] private CharacterResource player;
        [Tooltip("The enemies whose sprite can be shown. Next Enemy steps through them; every attack stays available.")]
        [SerializeField] private List<CharacterResource> enemies = new();
        [Tooltip("Every enemy attack, shown by Show All. By default only the shown enemy's own attacks get buttons.")]
        [SerializeField] private List<SkillResource> skills = new();
        [Tooltip("Every player attack, shown by Show All after Switch Side. By default only the player's own attacks get buttons.")]
        [SerializeField] private List<SkillResource> playerSkills = new();
        [Tooltip("Both sides' hearts in the preview. They refill when nearly gone.")]
        [SerializeField, Min(2)] private int previewHearts = 10;
        [Tooltip("Seconds between attacks when Play All runs through every skill.")]
        [SerializeField, Min(0f)] private float playAllGap = 0.6f;
        [Tooltip("How many attack buttons sit side by side in a row.")]
        [SerializeField, Range(1, 4)] private int buttonsPerRow = 3;
        [Tooltip("Seconds the defeat dissolve takes (the battle's Defeat Dissolve Duration).")]
        [SerializeField, Min(0.05f)] private float dissolveDuration = 1f;
        [Tooltip("Seconds the dissolved enemy stays gone before it comes back.")]
        [SerializeField, Min(0f)] private float dissolveHold = 0.8f;
        [Tooltip("Seconds to wait for an attack animation's PlaySkill event before going on without it.")]
        [SerializeField, Min(0.1f)] private float attackEventTimeout = 3f;

        private int enemyIndex;
        private bool busy;
        private string status = "Pick an attack";
        private bool playerAttacks;
        private bool showAll; // off: only the attacking character's own attacks
        private Text showAllLabel;

        private void Start()
        {
            ShowCharacters();
            BuildUi();
        }

        private CharacterResource Enemy => enemies.Count > 0 ? enemies[Mathf.Clamp(enemyIndex, 0, enemies.Count - 1)] : null;
        private List<SkillResource> Skills
        {
            get
            {
                if (showAll)
                {
                    return playerAttacks ? playerSkills : skills;
                }

                List<SkillResource> own = Equipped(playerAttacks ? player : Enemy);
                return own.Count > 0 || !playerAttacks ? own : playerSkills;
            }
        }

        // The character's attacks, each once (a skill set for several difficulties is one button).
        private static List<SkillResource> Equipped(CharacterResource character)
        {
            var list = new List<SkillResource>();
            if (character == null)
            {
                return list;
            }

            foreach (DifficultySkill entry in character.skills)
            {
                if (entry != null && entry.skill != null && !list.Contains(entry.skill))
                {
                    list.Add(entry.skill);
                }
            }
            return list;
        }
        private CharacterRole Attacker => playerAttacks ? CharacterRole.Player : CharacterRole.Enemy;
        private CharacterRole Defender => playerAttacks ? CharacterRole.Enemy : CharacterRole.Player;

        private void ShowCharacters()
        {
            if (characters == null)
            {
                return;
            }

            if (player != null)
            {
                characters.Apply(player, previewHearts);
            }

            if (Enemy != null)
            {
                characters.Apply(Enemy, previewHearts);
            }

            characters.SetStatsAlpha(CharacterRole.Player, 1f);
            characters.SetStatsAlpha(CharacterRole.Enemy, 1f);
        }

        private IEnumerator Attack(SkillResource skill)
        {
            busy = true;
            status = skill.name.Replace("SkillResource_", "");
            CharacterRole attacker = Attacker, defender = Defender;

            // keep whoever gets hit standing
            if (characters.Health(defender) <= 1)
            {
                CharacterResource target = defender == CharacterRole.Player ? player : Enemy;
                if (target != null)
                {
                    characters.Apply(target, previewHearts);
                }
            }

            // The same steps as BattleController.HitThenReply: a wrong answer (the enemy attacks) or a right one (the player).
            string trigger = string.IsNullOrEmpty(skill.attackTrigger) ? "Attack_Basic" : skill.attackTrigger;
            CharacterAnimationEvents events = characters.GetAnimationEvents(attacker);
            if (events != null && characters.TryPlayAttackTrigger(attacker, trigger))
            {
                bool requested = false;
                Action onSkill = () => requested = true;
                events.SkillRequested += onSkill;
                for (float waited = 0f; !requested && waited < attackEventTimeout; waited += Time.deltaTime)
                {
                    yield return null;
                }

                events.SkillRequested -= onSkill;
                if (!requested)
                {
                    status += $"  (no PlaySkill event in {trigger})";
                }
            }
            else
            {
                status += $"  (no {trigger} trigger on the Animator)";
            }

            VfxRun run = vfx != null ? vfx.Begin(skill, attacker, defender) : null;
            // The attack's own sound if it has one; else the effect's own sound; else the shared slash or lunge.
            if (skill != null && skill.attackSound != null)
            {
                AudioManager.PlayClip(skill.attackSound, skill.attackSoundVolume);
            }
            else if (run == null || !run.HasOwnSound)
            {
                AudioManager.Play(attacker == CharacterRole.Player ? Sfx.PlayerAttack : Sfx.EnemyAttack);
            }

            if (run != null && run.ImpactDelay > 0f)
            {
                yield return new WaitForSeconds(run.ImpactDelay);
            }

            characters.Damage(defender, 1);
            run?.Impact();
            yield return new WaitForSeconds(run != null && run.ReplyDelay >= 0f ? run.ReplyDelay : 0.6f);
            run?.End();
            events?.ResetSortingOrder();

            busy = false;
        }

        // The enemy's defeat dissolve, as when the player wins, then the enemy comes back for the next try.
        private IEnumerator DissolveEnemy()
        {
            CharacterResource enemy = Enemy;
            if (characters == null || enemy == null)
            {
                yield break;
            }

            busy = true;
            status = enemy.defeatDissolve != null ? $"Dissolve: {enemy.defeatDissolve.name}" : "No Defeat Dissolve set";
            yield return characters.FadeStats(CharacterRole.Enemy, 0f, 0.25f);
            yield return characters.Dissolve(CharacterRole.Enemy, dissolveDuration);
            yield return new WaitForSeconds(dissolveHold);
            ShowCharacters(); // a fresh copy of the enemy, its name and hearts
            busy = false;
        }

        private IEnumerator PlayAll()
        {
            foreach (SkillResource skill in Skills)
            {
                if (skill == null)
                {
                    continue;
                }

                yield return Attack(skill);
                yield return new WaitForSeconds(playAllGap);
            }
            status = "Played them all";
        }

        // ---- On-screen buttons: regular UI, so taps work in the Device Simulator and on a phone ----------------------------

        private readonly List<Button> buttons = new();
        private Text statusText;

        private void BuildUi()
        {
            var canvasGo = new GameObject("EnemyAttackPreviewUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // above the battle
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup));
            var panelRect = (RectTransform)panel.transform;
            panelRect.SetParent(canvasGo.transform, false);
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(1f, 1f);
            panelRect.pivot = new Vector2(0.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -110f);
            panelRect.sizeDelta = new Vector2(-60f, 0f);
            var layout = panel.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            var fitter = panel.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            statusText = MakeText(panelRect, "Pick an attack", 34, 60f);

            RectTransform row = MakeRow(panelRect);
            MakeButton(row, "Next enemy", () =>
            {
                if (enemies.Count == 0)
                {
                    return;
                }

                enemyIndex = (enemyIndex + 1) % enemies.Count;
                ShowCharacters();
                BuildSkillButtons(); // this enemy's own attacks
                status = "Pick an attack";
            });
            MakeButton(row, "Play all", () => StartCoroutine(PlayAll()));
            MakeButton(row, "Switch side", () =>
            {
                playerAttacks = !playerAttacks;
                BuildSkillButtons();
                status = "Pick an attack";
            });
            showAllLabel = MakeButton(row, "Show all", () =>
            {
                showAll = !showAll;
                showAllLabel.text = showAll ? "Equipped only" : "Show all";
                BuildSkillButtons();
                status = "Pick an attack";
            });

            RectTransform tools = MakeRow(panelRect);
            MakeButton(tools, "Dissolve enemy", () => StartCoroutine(DissolveEnemy()));

            var area = new GameObject("Skills", typeof(RectTransform), typeof(VerticalLayoutGroup));
            skillArea = (RectTransform)area.transform;
            skillArea.SetParent(panelRect, false);
            var areaLayout = area.GetComponent<VerticalLayoutGroup>();
            areaLayout.spacing = 12f;
            areaLayout.childForceExpandHeight = false;
            areaLayout.childControlHeight = true;
            areaLayout.childControlWidth = true;
            BuildSkillButtons();
        }

        private RectTransform skillArea;
        private readonly List<Button> skillButtons = new();

        // The attacks, Buttons Per Row to a row.
        private void BuildSkillButtons()
        {
            if (skillArea == null)
            {
                return;
            }

            foreach (Button b in skillButtons)
            {
                buttons.Remove(b);
            }

            skillButtons.Clear();
            for (int i = skillArea.childCount - 1; i >= 0; i--)
            {
                Destroy(skillArea.GetChild(i).gameObject);
            }

            List<SkillResource> list = Skills;
            int perRow = Mathf.Max(1, buttonsPerRow);
            for (int i = 0; i < list.Count; i += perRow)
            {
                RectTransform row = MakeRow(skillArea);
                for (int j = i; j < Mathf.Min(i + perRow, list.Count); j++)
                {
                    SkillResource skill = list[j];
                    if (skill == null)
                    {
                        continue;
                    }

                    string label = skill.name.Replace("SkillResource_Enemy_", "").Replace("SkillResource_Player_", "");
                    MakeButton(row, label, () => StartCoroutine(Attack(skill)));
                    skillButtons.Add(buttons[^1]);
                }
            }
        }

        private void Update()
        {
            if (statusText != null)
            {
                statusText.text = $"{(playerAttacks ? "Player" : "Enemy")} {(showAll ? "(all)" : "(equipped)")}   |   {(Enemy != null ? Enemy.displayName : "no enemy")}   |   {status}";
            }

            foreach (Button b in buttons)
            {
                b.interactable = !busy;
            }
        }

        private static Font UiFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private static RectTransform MakeRow(RectTransform parent)
        {
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            var rect = (RectTransform)row.transform;
            rect.SetParent(parent, false);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childForceExpandWidth = true;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            row.GetComponent<LayoutElement>().preferredHeight = 80f;
            return rect;
        }

        private Text MakeButton(RectTransform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.16f, 0.85f);
            var button = go.GetComponent<Button>();
            button.onClick.AddListener(onClick);
            buttons.Add(button);
            Text text = MakeText((RectTransform)go.transform, label, 30, 0f);
            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            return text;
        }

        private static Text MakeText(RectTransform parent, string content, int size, float height)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = UiFont;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.text = content;
            text.raycastTarget = false;
            if (height > 0f)
            {
                go.AddComponent<LayoutElement>().preferredHeight = height;
            }

            return text;
        }
    }
}
