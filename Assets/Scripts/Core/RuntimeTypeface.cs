using UnityEngine;

namespace Ashenfall.Core
{
    public static class RuntimeTypeface
    {
        static Font resolved;
        public static Font Get()
        {
            if (resolved) return resolved;
            resolved = Resources.Load<Font>("LiberationSans-Regular");
            if (!resolved)
                resolved = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return resolved;
        }
    }
}
