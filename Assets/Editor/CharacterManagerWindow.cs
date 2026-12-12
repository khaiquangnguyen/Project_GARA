using System;
using System.Collections.Generic;
using System.Linq;
using GARA.Characters;
using GARA.Characters.Bard;
using GARA.Combat;
using GARA.Input;
using MoreMountains.Feedbacks;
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
    // and applies or clears a participant's statuses. The Effects tab
    // fires any participant's character effects (the On<X>Effect clones
    // from the effect dummy) or single feedbacks inside them, plus the
    // Noir World screen look.
    public class CharacterManagerWindow : EditorWindow
    {
        private CharacterDefinition _character;
        private Vector2 _scroll;
        private string _testMessage;
        private StatusEffectKind _statusKind = StatusEffectKind.Weakened;
        private int _statusAmount = 2;
        private int _healAmount = 20;
        [NonSerialized] private CharacterDefinition[] _characterPrefabs;
        private static readonly string[] TabNames = { "Character", "Effects" };
        private int _tab;
        private readonly HashSet<string> _openEffects = new();

        // Test plays' target: null = the card's usual pick (taunt,
        // card-forced targets, random); otherwise every hit goes to it.
        [NonSerialized] private CombatParticipant _forcedTarget;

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

            _tab = GUILayout.Toolbar(_tab, TabNames);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            if (_tab == 1)
            {
                DrawEffectsTab();
                EditorGUILayout.EndScrollView();
                return;
            }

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

            var participant = DrawParticipantPicker(participants);
            if (participant == null)
            {
                EditorGUILayout.HelpBox("Pick a participant to test its cards.", MessageType.Info);
                EditorGUILayout.Space();
                return;
            }

            DrawStatusTools(participant);
            DrawMoodTools(participant);

            var blocker = manager.DebugPlayBlocker;
            if (blocker != null)
            {
                EditorGUILayout.HelpBox(blocker, MessageType.None);
            }

            DrawTargetPicker(participants);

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

        // "Default" leaves targeting to the card; any other entry hard-forces
        // that participant as the target of Play and Parry tests.
        private void DrawTargetPicker(List<CombatParticipant> participants)
        {
            var living = participants.Where(participant => !participant.IsDefeated).ToList();
            if (_forcedTarget != null && !living.Contains(_forcedTarget))
            {
                _forcedTarget = null;
            }

            var labels = new[] { "Default" }.Concat(living.Select(Describe)).ToArray();
            var current = _forcedTarget != null ? living.IndexOf(_forcedTarget) + 1 : 0;
            var content = new GUIContent("Target", "Default: the card's usual pick (taunt, card-forced targets, random). Otherwise every hit goes to the chosen participant.");
            var picked = EditorGUILayout.Popup(content, current, labels.Select(label => new GUIContent(label)).ToArray());
            _forcedTarget = picked > 0 ? living[picked - 1] : null;
        }

        // The participant the Character field names, picked from (and
        // written back to) that field; null when none matches.
        private CombatParticipant DrawParticipantPicker(List<CombatParticipant> participants)
        {
            var current = SelectedIndex(participants);
            var picked = EditorGUILayout.Popup("Participant", current, participants.Select(Describe).ToArray());
            if (picked != current && picked >= 0)
            {
                var root = participants[picked].SceneRoot;
                _character = root != null ? root.GetComponent<CharacterDefinition>() : participants[picked].definition;
                current = picked;
            }

            return current >= 0 ? participants[current] : null;
        }

        // Play mode: a participant's character effects, each fired whole
        // (Trigger/Done, as its event would) or one feedback at a time.
        private void DrawEffectsTab()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play mode with a battle running to test effects.", MessageType.Info);
                return;
            }

            var manager = FindAnyObjectByType<CombatSceneManager>();
            var participants = manager != null ? manager.DebugParticipants.ToList() : new List<CombatParticipant>();
            if (participants.Count == 0)
            {
                EditorGUILayout.HelpBox("No battle running yet.", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("Screen", EditorStyles.boldLabel);
            DrawNoirWorldLook();
            EditorGUILayout.Space();

            EditorGUILayout.LabelField("Character effects", EditorStyles.boldLabel);
            var participant = DrawParticipantPicker(participants);
            var root = participant?.SceneRoot;
            if (root == null)
            {
                EditorGUILayout.HelpBox("Pick a participant to test its effects.", MessageType.Info);
                return;
            }

            var effects = CharacterEffectsOn(root);
            if (effects.Count == 0)
            {
                EditorGUILayout.HelpBox("No character effects on this participant (are they on its side's effect dummy?).", MessageType.None);
                return;
            }

            foreach (var effect in effects)
            {
                DrawEffect(participant, effect);
            }
        }

        // The On<X>Effect clones under a character: any behaviour with an
        // OnTrigger (no args, or OnActiveActorEffect's bool) and an OnDone.
        private static List<MonoBehaviour> CharacterEffectsOn(GameObject root)
        {
            return root.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(behaviour => behaviour != null && TriggerOf(behaviour.GetType()) != null && behaviour.GetType().GetMethod("OnDone", Type.EmptyTypes) != null)
                .OrderBy(behaviour => behaviour.GetType().Name)
                .ThenBy(behaviour => behaviour.gameObject.name)
                .ToList();
        }

        private static System.Reflection.MethodInfo TriggerOf(Type type)
        {
            return type.GetMethod("OnTrigger", Type.EmptyTypes) ?? type.GetMethod("OnTrigger", new[] { typeof(bool) });
        }

        private void DrawEffect(CombatParticipant participant, MonoBehaviour effect)
        {
            var type = effect.GetType();
            var name = ObjectNames.NicifyVariableName(type.Name);
            var key = effect.GetEntityId().ToString();
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    var open = EditorGUILayout.Foldout(_openEffects.Contains(key), new GUIContent(name, effect.gameObject.name), true);
                    if (open)
                    {
                        _openEffects.Add(key);
                    }
                    else
                    {
                        _openEffects.Remove(key);
                    }

                    if (GUILayout.Button(new GUIContent("Trigger", "Fire it as its event would."), GUILayout.Width(60)))
                    {
                        var trigger = TriggerOf(type);
                        // OnActiveActorEffect picks its look by who controls the actor.
                        trigger.Invoke(effect, trigger.GetParameters().Length == 0 ? null : new object[] { participant.IsPlayerControlled });
                    }

                    if (GUILayout.Button(new GUIContent("Done", "End or restore it."), GUILayout.Width(48)))
                    {
                        type.GetMethod("OnDone", Type.EmptyTypes).Invoke(effect, null);
                    }
                }

                if (!_openEffects.Contains(key))
                {
                    return;
                }

                foreach (var player in effect.GetComponentsInChildren<MMF_Player>(true))
                {
                    foreach (var feedback in player.FeedbacksList)
                    {
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.Space(16);
                            var label = string.IsNullOrEmpty(feedback.Label) ? feedback.GetType().Name : feedback.Label;
                            EditorGUILayout.LabelField(new GUIContent(label, $"{player.name} / {feedback.GetType().Name}"), GUILayout.MinWidth(80));
                            if (GUILayout.Button(new GUIContent("Play", "Play only this feedback, at the effect's position."), GUILayout.Width(44)))
                            {
                                feedback.Play(player.transform.position);
                            }
                        }
                    }
                }
            }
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
        // gameplay), with typical values.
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

        // The participant the Character field names: its live instance
        // first (so repeated enemies stay apart), else the first spawned
        // from that prefab.
        private int SelectedIndex(List<CombatParticipant> participants)
        {
            if (_character == null)
            {
                return -1;
            }

            var exact = participants.FindIndex(participant => participant.SceneRoot != null && participant.SceneRoot == _character.gameObject);
            return exact >= 0 ? exact : participants.FindIndex(participant => participant.definition == _character);
        }

        private void DrawCard(CombatSceneManager manager, CombatParticipant participant, SkillCardDefinition card)
        {
            var inHand = participant.SkillCards.Contains(card);
            var label = new GUIContent(card.displayName + (inHand ? "" : "  (not in hand)"), card.description);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(label, GUILayout.MinWidth(80));
                    if (GUILayout.Button("Play", GUILayout.Width(44)))
                    {
                        Play(manager, participant, card, AutoPlayMode.Off);
                    }

                    // AI attacks always land perfect: no input modes.
                    if (participant.IsPlayerControlled)
                    {
                        if (GUILayout.Button(new GUIContent("Perfect", "Auto-play every input right."), GUILayout.Width(56)))
                        {
                            Play(manager, participant, card, AutoPlayMode.Perfect);
                        }

                        if (GUILayout.Button(new GUIContent("Fail", "Auto-play, fumbling some inputs."), GUILayout.Width(40)))
                        {
                            Play(manager, participant, card, AutoPlayMode.RandomFail);
                        }

                        if (GUILayout.Button(new GUIContent("No Input", "Skips the input: every one counts as perfect."), GUILayout.Width(62)))
                        {
                            Play(manager, participant, card, AutoPlayMode.NoInput);
                        }
                    }
                }

                if (participant.IsPlayerControlled)
                {
                    return;
                }

                // AI attacks: at a player-controlled target, the parry
                // reaction always opens.
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(new GUIContent("Parry", "Parry reaction guaranteed; you enter it."), GUILayout.Width(48)))
                    {
                        PlayParry(manager, participant, card, AutoPlayMode.Off);
                    }

                    if (GUILayout.Button(new GUIContent("Parry OK", "Parry reaction guaranteed; the defender enters it right."), GUILayout.Width(64)))
                    {
                        PlayParry(manager, participant, card, AutoPlayMode.Perfect);
                    }

                    if (GUILayout.Button(new GUIContent("Parry Fail", "Parry reaction guaranteed; the defender gets an input wrong."), GUILayout.Width(70)))
                    {
                        PlayParry(manager, participant, card, AutoPlayMode.RandomFail);
                    }
                }
            }
        }

        private void Play(CombatSceneManager manager, CombatParticipant participant, SkillCardDefinition card, AutoPlayMode mode)
        {
            var started = manager.DebugPlaySkillCard(participant, card, mode, _forcedTarget, out var error);
            _testMessage = started ? null : error;

            // A hand-played card on a player-controlled character waits for
            // keyboard input, which only reaches the game from the Game view.
            if (started && mode == AutoPlayMode.Off && participant.IsPlayerControlled)
            {
                EditorApplication.delayCall += FocusGameView;
            }
        }

        private void PlayParry(CombatSceneManager manager, CombatParticipant participant, SkillCardDefinition card, AutoPlayMode parryMode)
        {
            var started = manager.DebugPlayParryTest(participant, card, parryMode, _forcedTarget, out var error);
            _testMessage = started ? null : error;

            // Clicking leaves keyboard focus on this window, and the Input
            // System only feeds keys to the game while the Game view is
            // focused. Deferred so this window finishes its GUI pass first.
            if (started)
            {
                EditorApplication.delayCall += FocusGameView;
            }
        }

        private static void FocusGameView()
        {
            EditorApplication.ExecuteMenuItem("Window/General/Game");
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
            // The slot keeps repeated characters apart (a popup drops
            // duplicate labels).
            var slot = participant.slot != null ? $"{participant.faction} {participant.slot.index + 1}: " : "";
            return $"{slot}{name} ({side}, {state})";
        }
    }
}
