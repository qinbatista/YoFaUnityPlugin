using System;
using UnityEditor;

namespace YoFaUnityPlugin.YoFaGameServices.Build.Editor
{
    internal static class YoFaGameServicesBuildConfigurationLocator
    {
        public static IYoFaGameServicesBuildConfiguration Find()
        {
            IYoFaGameServicesBuildConfiguration configuration = null;
            foreach (Type type in TypeCache.GetTypesWithAttribute<YoFaGameServicesBuildConfigurationAttribute>())
            {
                if (type.IsAbstract || !typeof(IYoFaGameServicesBuildConfiguration).IsAssignableFrom(type)) continue;

                IYoFaGameServicesBuildConfiguration candidate = Activator.CreateInstance(type) as IYoFaGameServicesBuildConfiguration;
                if (candidate == null) continue;
                if (configuration != null) throw new InvalidOperationException("YoFaGameServices found more than one IYoFaGameServicesBuildConfiguration. Keep one game-owned configuration source.");
                configuration = candidate;
            }

            if (configuration == null) throw new InvalidOperationException("YoFaGameServices could not find a class marked with YoFaGameServicesBuildConfigurationAttribute.");
            return configuration;
        }
    }
}
