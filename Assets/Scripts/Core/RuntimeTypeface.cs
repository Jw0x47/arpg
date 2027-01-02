using UnityEngine;

namespace Ashenfall.Core
{
    public static class RuntimeTypeface
    {
        static Font resolved;
        public static Font Get()
        {
            if (resolved) return resolved;
            resolved = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // On a stripped Windows font installation Unity can return a non-null
            // built-in font that can't rasterize even a single Latin character.
            bool desktopFonts = System.Array.Exists(Font.GetOSInstalledFontNames(),
                name => name == "Segoe UI");
            if (!desktopFonts || !resolved || !resolved.HasCharacter('A'))
            {
                var fallback = Resources.Load<Font>("LiberationSans-Regular");
                if (fallback) resolved = fallback;
            }
#endif
            return resolved;
        }
    }
}
