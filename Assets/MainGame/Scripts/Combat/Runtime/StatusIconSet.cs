using System;
using System.Collections.Generic;
using GARA.Characters;
using TMPro;
using UnityEngine;

namespace GARA.Combat
{
    // Each status's icon and the colour its apply effect is tinted (the
    // icon's main colour), plus the icons as an inline text sprite sheet.
    // Built from UI/StatusIcons by
    // GARA/Characters/Rebuild Status Icons.
    [CreateAssetMenu(menuName = "GARA/Status Icon Set", fileName = "StatusIcons")]
    public class StatusIconSet : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public StatusEffectKind kind;
            public Sprite icon;
            public Color color = Color.white;
        }

        // An inline icon that isn't a status, e.g. the Bard's Joy sun.
        [Serializable]
        public class TextIcon
        {
            public string name;
            public Sprite icon;
        }

        public List<Entry> entries = new();

        [Tooltip("Inline-only icons, by name (<sprite name=\"Joy\">): e.g. the Bard's Joy sun and Sadness cloud. Built into Text Sprites with the set.")]
        public List<TextIcon> textIcons = new();

        [Tooltip("The same icons for inline text (<sprite name=\"<kind>\">). Built with the set.")]
        public TMP_SpriteAsset textSprites;

        [NonSerialized] private Dictionary<StatusEffectKind, Entry> _byKind;

        public bool TryGet(StatusEffectKind kind, out Entry entry)
        {
            if (_byKind == null)
            {
                _byKind = new Dictionary<StatusEffectKind, Entry>();
                foreach (var each in entries)
                {
                    if (each != null && each.icon != null)
                    {
                        _byKind[each.kind] = each;
                    }
                }
            }

            return _byKind.TryGetValue(kind, out entry);
        }

        private void OnValidate()
        {
            _byKind = null;
        }
    }
}
