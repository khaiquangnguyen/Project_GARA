using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GARA.Characters;
using UnityEngine;

namespace GARA.Combat
{
    // Marks status names in card text: each gets its icon in front and is
    // coloured with the icon's main colour. Needs the text's sprite asset set
    // to the icon set's textSprites.
    public static class StatusKeywords
    {
        private static StatusIconSet _cachedSet;
        private static Regex _pattern;
        private static Dictionary<string, StatusIconSet.Entry> _entryByForm;

        public static string Highlight(string text, StatusIconSet icons)
        {
            if (string.IsNullOrEmpty(text) || icons == null)
            {
                return text;
            }

            if (icons != _cachedSet)
            {
                Build(icons);
            }

            if (_pattern == null)
            {
                return text;
            }

            return _pattern.Replace(text, match =>
            {
                var entry = _entryByForm[match.Value.ToLowerInvariant()];
                var sprite = icons.textSprites != null ? $"<sprite name=\"{entry.kind}\">" : string.Empty;
                return $"<nobr>{sprite}<color=#{ColorUtility.ToHtmlStringRGB(entry.color)}>{match.Value}</color></nobr>";
            });
        }

        // The statuses text names, each once, in order of first mention.
        public static void FindKinds(string text, StatusIconSet icons, List<StatusEffectKind> kinds)
        {
            kinds.Clear();
            if (string.IsNullOrEmpty(text) || icons == null)
            {
                return;
            }

            if (icons != _cachedSet)
            {
                Build(icons);
            }

            if (_pattern == null)
            {
                return;
            }

            foreach (Match match in _pattern.Matches(text))
            {
                var kind = _entryByForm[match.Value.ToLowerInvariant()].kind;
                if (!kinds.Contains(kind))
                {
                    kinds.Add(kind);
                }
            }
        }

        private static void Build(StatusIconSet icons)
        {
            _cachedSet = icons;
            _entryByForm = new Dictionary<string, StatusIconSet.Entry>();
            foreach (StatusEffectKind kind in Enum.GetValues(typeof(StatusEffectKind)))
            {
                if (!icons.TryGet(kind, out var entry))
                {
                    continue;
                }

                foreach (var form in kind.KeywordForms())
                {
                    _entryByForm.TryAdd(form.ToLowerInvariant(), entry);
                }
            }

            // Longest first, so "Shielded" wins over "Shield".
            var forms = _entryByForm.Keys.OrderByDescending(form => form.Length).Select(Regex.Escape).ToArray();
            _pattern = forms.Length == 0
                ? null
                : new Regex($@"(?<!\w)(?:{string.Join("|", forms)})(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }
}
