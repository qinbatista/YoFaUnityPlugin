using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;

namespace YoFaUnityPlugin.YoFaGameServices
{
    public enum GameServiceModule
    {
        Analytics,
        IAP,
        Ads,
        CloudSave,
        CrashReporting,
        Authentication,
        RemoteConfig
    }

    /// <summary>One optional feature assembly contributes only its own build definition and validation.</summary>
    public interface IYoFaGameServicesModuleContributor
    {
        GameServiceModule Module { get; }
        IReadOnlyList<ProviderBuildDefinition> GetProviderDefinitions();
        bool TryGetBuildSelection(ServicePlatform platform, out ProviderBuildSelection selection);
        ServiceResult ValidateForBuild(ServicePlatform platform);
    }

    /// <summary>Optional session participation discovered without a compile-time dependency on the feature assembly.</summary>
    public interface IYoFaGameServicesSessionParticipant
    {
        GameServiceModule Module { get; }
        bool SupportsInitialization { get; }
        int ShutdownOrder { get; }
        Task<ServiceResult> InitializeAsync();
        Task ShutdownAsync();
    }

    public static class YoFaGameServicesModuleRegistry
    {
        private static readonly object RegistryGate = new object();
        private static readonly Dictionary<GameServiceModule, IYoFaGameServicesModuleContributor> Contributors = new Dictionary<GameServiceModule, IYoFaGameServicesModuleContributor>();
        private static readonly Dictionary<GameServiceModule, IYoFaGameServicesSessionParticipant> SessionParticipants = new Dictionary<GameServiceModule, IYoFaGameServicesSessionParticipant>();
        private static bool _isLoaded;

        public static IReadOnlyList<IYoFaGameServicesModuleContributor> GetContributors()
        {
            EnsureLoaded();
            List<IYoFaGameServicesModuleContributor> contributors = new List<IYoFaGameServicesModuleContributor>(Contributors.Values);
            contributors.Sort((left, right) => left.Module.CompareTo(right.Module));
            return contributors.AsReadOnly();
        }

        public static bool TryGetContributor(GameServiceModule module, out IYoFaGameServicesModuleContributor contributor)
        {
            EnsureLoaded();
            return Contributors.TryGetValue(module, out contributor);
        }

        public static bool TryGetSessionParticipant(GameServiceModule module, out IYoFaGameServicesSessionParticipant participant)
        {
            EnsureLoaded();
            return SessionParticipants.TryGetValue(module, out participant);
        }

        public static IReadOnlyList<IYoFaGameServicesSessionParticipant> GetSessionParticipantsForShutdown()
        {
            EnsureLoaded();
            List<IYoFaGameServicesSessionParticipant> participants = new List<IYoFaGameServicesSessionParticipant>(SessionParticipants.Values);
            participants.Sort((left, right) => right.ShutdownOrder.CompareTo(left.ShutdownOrder));
            return participants.AsReadOnly();
        }

        private static void EnsureLoaded()
        {
            lock (RegistryGate)
            {
                if (_isLoaded) return;
#if UNITY_6000_6_OR_NEWER
                foreach (Assembly assembly in UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies())
#else
                foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
#endif
                {
                    foreach (Type type in GetLoadableTypes(assembly))
                    {
                        if (type == null || type.IsAbstract || !typeof(IYoFaGameServicesModuleContributor).IsAssignableFrom(type)) continue;
                        IYoFaGameServicesModuleContributor contributor = (IYoFaGameServicesModuleContributor)Activator.CreateInstance(type);
                        if (Contributors.ContainsKey(contributor.Module)) throw new InvalidOperationException("Duplicate YoFaGameServices module contributor for " + contributor.Module + ".");
                        Contributors.Add(contributor.Module, contributor);
                        IYoFaGameServicesSessionParticipant participant = contributor as IYoFaGameServicesSessionParticipant;
                        if (participant != null) SessionParticipants.Add(participant.Module, participant);
                    }
                }

                _isLoaded = true;
            }
        }

        private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                List<Type> types = new List<Type>();
                foreach (Type type in exception.Types)
                {
                    if (type != null) types.Add(type);
                }

                return types;
            }
        }
    }
}
