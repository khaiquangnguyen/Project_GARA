using System;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using GARA.Characters.Bard;
using GARA.Combat;
using GARA.Input;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GARA.EditorTools
{
    // One window for a character: every CharacterState under it, with a
    // Preview button for those that can preview a clip (SpineAnimationState),
    // and — in play mode — a test bench that plays any of a battle
    // participant's skill cards right now (turn order, costs, loadout and
    // side ignored), normally, perfectly or with random misses, and swaps
    // any roster slot for another character (restarting the battle),
    // previews the noir looks (one character noirified, or the Noir World),
    // and applies or clears a participant's statuses.
    public class CharacterManagerWindow : EditorWindow
    {
        private CharacterDefinition _character;
        private Vector2 _scroll;
        private string _testMessage;
        private StatusEffectKind _statusKind = StatusEffectKind.Weakened;
        private int _statusAmount = 2;
        private int _healAmount = 20;
        [NonSerialized] private CharacterDefinition[] _characterPrefabs;

        [MenuItem("GARA/Characters/Character Manager")]
        public static void Open()
        {
            GetWindow<CharacterManagerWindow>("Character Manager");
        }

        public static void OpenFor(CharacterDefinition character)
        {
            var window = GetWindow<CharacterManagerWindow>("Character Manager");
            window._character = character;
            window.Repaint();
        }

        private void OnEnable()
        {
            Selection.selectionChanged += OnSelectionChanged;
            EditorApplication.projectChanged += ClearCharacterPrefabs;
        }

        private void OnDisable()
        {
            Selection.selectionChanged -= OnSelectionChanged;
            EditorApplication.projectChanged -= ClearCharacterPrefabs;
        }

        private void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying)
            {
                Repaint();
            }
        }

        private void OnSelectionChanged()
        {
            if (_character != null || Selection.activeGameObject == null)
            {
                return;
            }

            var found = Selection.activeGameObject.GetComponentInParent<CharacterDefinition>();
            if (found != null)
            {
                _character = found;
                Repaint();
            }
        }

        private void OnGUI()
        {
            _character = (CharacterDefinition)EditorGUILayout.ObjectField(
                "Character", _character, typeof(CharacterDefinition), true);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            if (EditorApplication.isPlaying)
            {
                DrawRoster();
                DrawBattleTest();
            }

            if (_character == null)
            {
                EditorGUILayout.HelpBox(
                    "Assign a character (prefab or scene instance with a CharacterDefinition) to see its states.",
                    MessageType.Info);
            }
            else
            {
                DrawStates();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawStates()
        {
            var states = _character.GetComponentsInChildren<CharacterState>(true);
            EditorGUILayout.LabelField($"States ({states.Length})", EditorStyles.boldLabel);

            foreach (var state in states)
            {
                EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
                EditorGUILayout.ObjectField(state, typeof(CharacterState), true);

                using (new EditorGUI.DisabledScope(state is not SpineAnimationState))
                {
                    if (GUILayout.Button("Preview", GUILayout.Width(80)))
                    {
                        ((SpineAnimationState)state).PreviewAnimation();
                    }
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        // Play mode: swap a slot's character, then reload the scene so the
        // battle restarts with it.
        private void DrawRoster()
        {
            var run = FindAnyObjectByType<RogueRunManager>();
            if (run == null)
            {
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Roster (swap restarts the battle)", EditorStyles.boldLabel);

                // Fresh participants (HP, death, statuses); swaps are kept.
                if (GUILayout.Button("Restart Battle", GUILayout.Width(110)))
                {
                    RestartBattle(run);
                    GUIUtility.ExitGUI();
                }
            }

            // Rebuilt when empty too: a lookup during an import can come back
            // empty, and that must not stick.
            if (_characterPrefabs == null || _characterPrefabs.Length == 0 || _characterPrefabs.Any(prefab => prefab == null))
            {
                _characterPrefabs = FindCharacterPrefabs();
            }

            var options = new[] { "(empty)" }.Concat(_characterPrefabs.Select(prefab => prefab.gameObject.name)).ToArray();

            for (var slot = 0; slot < RogueRunManager.SlotCount; slot++)
            {
                var label = slot < BattleParty.Size ? $"Player {slot + 1}" : $"Enemy {slot - BattleParty.Size + 1}";
                var current = Array.IndexOf(_characterPrefabs, run.CharacterAt(slot)) + 1;
                var picked = EditorGUILayout.Popup(label, current, options);
                if (picked != current)
                {
                    var character = picked > 0 ? _characterPrefabs[picked - 1] : null;
                    RogueRunManager.SetTestOverride(slot, character);
                    _character = character;
                    RestartBattle(run);
                    GUIUtility.ExitGUI();
                }
            }

            EditorGUILayout.Space();
        }

        private static void RestartBattle(RogueRunManager run)
        {
            EditorSceneManager.LoadSceneInPlayMode(run.gameObject.scene.path, new LoadSceneParameters(LoadSceneMode.Single));
        }

        private void ClearCharacterPrefabs()
        {
            _characterPrefabs = null;
        }

        private static CharacterDefinition[] FindCharacterPrefabs()
        {
            return AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/MainGame/Characters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
                .Select(prefab => prefab.GetComponent<CharacterDefinition>())
                .Where(definition => definition != null)
                .OrderBy(definition => definition.gameObject.name)
                .ToArray();
        }

        // Play mode: pick a participant (it becomes the Character above, as
        // its live instance) and play any of its cards through real combat.
        private void DrawBattleTest()
        {
            EditorGUILayout.LabelField("Test in battle", EditorStyles.boldLabel);

            var manager = FindAnyObjectByType<CombatSceneManager>();
            var participants = manager != null ? manager.DebugParticipants.ToList() : new List<CombatParticipant>();
            if (participants.Count == 0)
            {
                EditorGUILayout.HelpBox("No battle running yet.", MessageType.Info);
                EditorGUILayout.Space();
                return;
            }

            DrawNoirWorldLook();

            var current = participants.FindIndex(IsSelected);
            var picked = EditorGUILayout.Popup("Participant", current, participants.Select(Describe).ToArray());
            if (picked != current && picked >= 0)
            {
                var root = participants[picked].SceneRoot;
                _character = root != null ? root.GetComponent<CharacterDefinition>() : participants[picked].definition;
                current = picked;
            }

            if (current < 0)
            {
                EditorGUILayout.HelpBox("Pick a participant to test its cards.", MessageType.Info);
                EditorGUILayout.Space();
                return;
            }

            var participant = participants[current];
            DrawNoirifiedLook(participant);
            DrawStatusTools(participant);
            DrawMoodTools(participant);

            var blocker = manager.DebugPlayBlocker;
            if (blocker != null)
            {
                EditorGUILayout.HelpBox(blocker, MessageType.None);
            }

            using (new EditorGUI.DisabledScope(blocker != null))
            {
                foreach (var card in CardsOf(participant))
                {
                    DrawCard(manager, participant, card);
                }
            }

            if (!string.IsNullOrEmpty(_testMessage))
            {
                EditorGUILayout.HelpBox(_testMessage, MessageType.Warning);
            }

            EditorGUILayout.Space();
        }

        // Look only: no Noir World is entered, nothing ticks or ends it.
        private static void DrawNoirWorldLook()
        {
            var screenEffect = FindAnyObjectByType<NoirWorldScreenEffect>();
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Noir World look (whole screen)");
                using (new EditorGUI.DisabledScope(screenEffect == null))
                {
                    if (GUILayout.Button("Show", GUILayout.Width(70)))
                    {
                        screenEffect.Show();
                    }

                    if (GUILayout.Button("Hide", GUILayout.Width(70)))
                    {
                        screenEffect.Hide();
                    }
                }
            }

            if (screenEffect == null)
            {
                EditorGUILayout.HelpBox("No NoirWorldScreenEffect in the scene.", MessageType.None);
            }
        }

        // Look only: the participant isn't given the Noirified status.
        private static void DrawNoirifiedLook(CombatParticipant participant)
        {
            var root = participant.SceneRoot;
            var effect = root != null ? root.GetComponentInChildren<OnNoirifiedEffect>(true) : null;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Noirified look (this character)");
                using (new EditorGUI.DisabledScope(effect == null))
                {
                    if (GUILayout.Button("Noirify", GUILayout.Width(70)))
                    {
                        effect.OnTrigger();
                    }

                    if (GUILayout.Button("Restore", GUILayout.Width(70)))
                    {
                        effect.OnDone();
                    }
                }
            }

            if (effect == null)
            {
                EditorGUILayout.HelpBox("No OnNoirifiedEffect on this character (is it on its side's effect dummy?).", MessageType.None);
            }
        }

        // Bard's Mood Swing, through ChangeMood like a card would (a swing
        // also eases a negative status). Hidden without the passive.
        private static void DrawMoodTools(CombatParticipant participant)
        {
            if (!MoodSwingPassive.HasMoodSwing(participant))
            {
                return;
            }

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Mood", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField($"Now: {MoodSwingPassive.EmotionOf(participant)}");
                if (GUILayout.Button("Joy", GUILayout.Width(60)))
                {
                    MoodSwingPassive.ChangeMood(participant, MoodChange.ToJoy);
                }

                if (GUILayout.Button("Sadness", GUILayout.Width(70)))
                {
                    MoodSwingPassive.ChangeMood(participant, MoodChange.ToSadness);
                }

                if (GUILayout.Button("Swing", GUILayout.Width(60)))
                {
                    MoodSwingPassive.ChangeMood(participant, MoodChange.Swing);
                }
            }
        }

        // Real statuses through ApplyStatus (apply effect, icon row, and their
        // gameplay), with typical values; Act Again is left out, as it needs a
        // card and target to replay.
        private void DrawStatusTools(CombatParticipant participant)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Statuses", EditorStyles.boldLabel);

            var active = participant.Statuses;
            EditorGUILayout.LabelField("Active", active.Count == 0
                ? "(none)"
                : string.Join(", ", active.GroupBy(status => status.kind).Select(group => $"{group.Key.DisplayName()} ×{group.Sum(StackOf)}")),
                EditorStyles.wordWrappedLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                var kinds = TestableStatusKinds;
                var index = Mathf.Max(0, Array.IndexOf(kinds, _statusKind));
                index = EditorGUILayout.Popup(index, kinds.Select(kind => $"{kind.DisplayName()} ({(kind.IsNegative() ? "debuff" : "buff")})").ToArray());
                _statusKind = kinds[index];
                _statusAmount = Mathf.Max(1, EditorGUILayout.IntField(_statusAmount, GUILayout.Width(40)));

                if (GUILayout.Button("Apply", GUILayout.Width(60)))
                {
                    ApplyTestStatus(participant, _statusKind, _statusAmount);
                }
            }

            EditorGUILayout.LabelField("Number: turns, or copies for Evasive/Shielded. Forms, Invisible and Rehearsed ignore it.", EditorStyles.miniLabel);

            // Through Heal, like a skill would: heal effect and HP change
            // (the effect plays even at full HP; Food Coma blocks both).
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("Heal", GUILayout.Width(40));
                _healAmount = Mathf.Max(1, EditorGUILayout.IntField(_healAmount, GUILayout.Width(50)));
                EditorGUILayout.LabelField($"HP {participant.currentHp}", GUILayout.Width(70));
                if (GUILayout.Button("Heal", GUILayout.Width(60)))
                {
                    participant.Heal(_healAmount);
                }

                if (GUILayout.Button("Heal (everyone)", GUILayout.Width(110)))
                {
                    foreach (var each in FindAnyObjectByType<CombatSceneManager>().DebugParticipants)
                    {
                        each.Heal(_healAmount);
                    }
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Clear All Statuses"))
                {
                    participant.TakeStatuses();
                }

                if (GUILayout.Button("Clear All Statuses (everyone)"))
                {
                    foreach (var each in FindAnyObjectByType<CombatSceneManager>().DebugParticipants)
                    {
                        each.TakeStatuses();
                    }
                }
            }
        }

        private static readonly StatusEffectKind[] TestableStatusKinds = Enum.GetValues(typeof(StatusEffectKind))
            .Cast<StatusEffectKind>()
            .Where(kind => kind != StatusEffectKind.ActingAgain)
            .OrderBy(kind => kind.IsNegative())
            .ThenBy(kind => kind.DisplayName())
            .ToArray();

        private static int StackOf(StatusEffectInstance status)
        {
            return status.kind.ExtendsOnReapply() ? (status.permanent ? 0 : status.remainingTurns) : 1;
        }

        private static void ApplyTestStatus(CombatParticipant participant, StatusEffectKind kind, int amount)
        {
            const string source = "character manager";
            if (kind is StatusEffectKind.Evasive or StatusEffectKind.Shielded)
            {
                for (var i = 0; i < amount; i++)
                {
                    var copy = kind == StatusEffectKind.Evasive
                        ? StatusEffectInstance.Permanent(kind, source)
                        : new StatusEffectInstance(kind, 1, source);
                    copy.evadesNextHit = kind == StatusEffectKind.Evasive;
                    copy.blocksNextHit = kind == StatusEffectKind.Shielded;
                    participant.ApplyStatus(copy);
                }

                return;
            }

            var opponent = participant.Allegiance == FactionTag.Player ? FactionTag.Enemy : FactionTag.Player;
            var status = kind switch
            {
                StatusEffectKind.Charmed => StatusEffectInstance.Charm(opponent, amount, source),
                StatusEffectKind.Noirified => StatusEffectInstance.Suspect(null, amount, 0.75f, source),
                StatusEffectKind.Taunting => StatusEffectInstance.Taunt(amount, source),
                StatusEffectKind.Invisible => StatusEffectInstance.Invisible(source),
                StatusEffectKind.FriendlyForm => StatusEffectInstance.Form(false, 0.5f, source),
                StatusEffectKind.FoeForm => StatusEffectInstance.Form(true, 0.5f, source),
                StatusEffectKind.CallingCut => StatusEffectInstance.Cut(3, amount, source),
                StatusEffectKind.ShowingByExample => StatusEffectInstance.ShowByExample(amount, source),
                StatusEffectKind.Unfocused => StatusEffectInstance.FocusFocus(amount, source),
                StatusEffectKind.Rehearsed => StatusEffectInstance.Permanent(kind, source),
                _ => new StatusEffectInstance(kind, amount, source)
            };

            switch (kind)
            {
                case StatusEffectKind.Weakened: status.outgoingDamageMultiplier = 0.75f; break;
                case StatusEffectKind.Powered: status.outgoingDamageMultiplier = 1.25f; break;
                case StatusEffectKind.Vulnerable: status.incomingDamageMultiplier = 1.5f; break;
                case StatusEffectKind.Hardened: status.incomingDamageMultiplier = 0.75f; break;
                case StatusEffectKind.Slowed: status.speedMultiplier = 0.75f; break;
                case StatusEffectKind.Rush: status.speedMultiplier = 1.25f; break;
                case StatusEffectKind.Invulnerable: status.negatesHits = true; break;
                case StatusEffectKind.WellFed: status.healPerTurn = 5; break;
                case StatusEffectKind.FoodComa: status.blocksHealing = true; break;
                case StatusEffectKind.Exorcised: status.skipsTurn = true; break;
                case StatusEffectKind.Marked: status.bonusDamageTakenPerHit = 5; break;
                case StatusEffectKind.Rehearsed: status.doublesNextCard = true; break;
            }

            participant.ApplyStatus(status);
        }

        // The Character field names this participant (its live instance, or
        // the prefab it was spawned from).
        private bool IsSelected(CombatParticipant participant)
        {
            if (_character == null)
            {
                return false;
            }

            return participant.definition == _character
                   || (participant.SceneRoot != null && participant.SceneRoot == _character.gameObject);
        }

        private void DrawCard(CombatSceneManager manager, CombatParticipant participant, SkillCardDefinition card)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                var inHand = participant.SkillCards.Contains(card);
                EditorGUILayout.LabelField(new GUIContent(card.displayName + (inHand ? "" : "  (not in hand)"), card.description), GUILayout.MinWidth(120));
                if (GUILayout.Button("Play", GUILayout.Width(60)))
                {
                    Play(manager, participant, card, AutoPlayMode.Off);
                }

                if (GUILayout.Button("Perfect", GUILayout.Width(70)))
                {
                    Play(manager, participant, card, AutoPlayMode.Perfect);
                }

                if (GUILayout.Button("Random Fail", GUILayout.Width(90)))
                {
                    Play(manager, participant, card, AutoPlayMode.RandomFail);
                }
            }
        }

        private void Play(CombatSceneManager manager, CombatParticipant participant, SkillCardDefinition card, AutoPlayMode mode)
        {
            _testMessage = manager.DebugPlaySkillCard(participant, card, mode, out var error) ? null : error;
        }

        // Every card the participant can play: its own pool, plus anything
        // added to its hand in battle (copies, replays).
        private static IEnumerable<SkillCardDefinition> CardsOf(CombatParticipant participant)
        {
            return participant.definition.SkillCards.Concat(participant.SkillCards).Where(card => card != null).Distinct();
        }

        private static string Describe(CombatParticipant participant)
        {
            var side = participant.Allegiance != participant.faction ? $"{participant.faction}→{participant.Allegiance}" : participant.faction.ToString();
            var state = participant.IsDefeated ? "defeated" : $"HP {participant.currentHp}";
            var prefab = participant.definition.gameObject.name;
            var name = prefab == participant.definition.displayName ? prefab : $"{participant.definition.displayName} [{prefab}]";
            return $"{name} ({side}, {state})";
        }
    }
}
