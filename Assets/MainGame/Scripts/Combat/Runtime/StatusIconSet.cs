using System;
using System.Collections.Generic;
using GARA.Characters;
using UnityEngine;

namespace GARA.Combat
{
    // Each status's icon and the colour its apply effect is tinted (the
    // icon's main colour). Built from UI/StatusIcons by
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

        public List<Entry> entries = new();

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
